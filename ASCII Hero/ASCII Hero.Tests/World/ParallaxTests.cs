using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

/// <summary>
/// The optional parallax layer: a repeating strip on the world's top rows, drawn behind the
/// background layer over its own backdrop, scrolling horizontally at its own speed.
/// </summary>
[TestClass]
public sealed class ParallaxTests
{
    private const string ThrowablesFolder = "Assets/Worlds/Throwables";
    private const char Star = 'Ж';

    /// <summary>Serves the given files (null = missing) in place of the ones on disk.</summary>
    private sealed class OverlayProvider(Dictionary<string, string?> files) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public Task<string?> TryReadTextAsync(string relativePath) =>
            files.TryGetValue(relativePath, out var file) ? Task.FromResult(file) : _disk.TryReadTextAsync(relativePath);
    }

    /// <summary>Throwables with a one-row, four-column tile holding a single white star.</summary>
    private static Task<World2D> LoadThrowablesAsync(string parallaxSettings, string? chars = "Ж...") =>
        World2D.LoadAsync(new OverlayProvider(new()
        {
            [$"{ThrowablesFolder}/Throwables_settings.ini"] = $"[Layout]\nEmptyChar = '.'\n[Parallax]\n{parallaxSettings}\n",
            [$"{ThrowablesFolder}/Throwables_parallax_characters.txt"] = chars,
            [$"{ThrowablesFolder}/Throwables_parallax_foregroundcolors.txt"] = "3...",
            [$"{ThrowablesFolder}/Throwables_parallax_backgroundcolors.txt"] = null,
        }), "Throwables");

    private static List<Glyph> Render(World2D world, double viewportWidthCells, double targetCenterX, out Camera camera)
    {
        camera = new Camera();
        camera.SnapTo(new Vector2D(targetCenterX, 0), Vector2D.Zero, world.WidthCells, world.HeightCells, viewportWidthCells, 25);
        return new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 }
            .BuildFrame(world, camera, viewportWidthCells, 25);
    }

    [TestMethod]
    public async Task ParallaxWorld_HasStarryNightStrip()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");

        var layer = world.Parallax;
        Assert.IsNotNull(layer);
        Assert.AreEqual(20, layer.Width);
        Assert.AreEqual(10, layer.Height);
        Assert.AreEqual(world.Palette.TryGetColor('G'), layer.BackdropColor);
        Assert.AreEqual('☼', layer.Chars[2, 9]);
        Assert.AreEqual(world.Palette.TryGetColor('Z'), layer.ForeColors[2, 9]);
        Assert.IsNull(layer.BackColors[2, 9]);
    }

    [TestMethod]
    public async Task WorldWithoutParallaxFiles_HasNoLayer()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Atari");

        Assert.IsNull(world.Parallax);
    }

    [TestMethod]
    public async Task SubWorld_HasNoLayerEvenThoughItInheritsParallaxSettings()
    {
        var disk = new DiskAssetFileProvider();
        const string folder = "Assets/Worlds/AncientWorld";
        var settings = await disk.TryReadTextAsync($"{folder}/AncientWorld_settings.ini");
        var provider = new OverlayProvider(new()
        {
            [$"{folder}/AncientWorld_settings.ini"] = settings + "\n[Parallax]\nSpeed = 0.5\n",
            [$"{folder}/AncientWorld_parallax_characters.txt"] = "*",
        });

        var subWorld = await World2D.LoadAsync(provider, "AncientWorld", subWorld: 1);

        Assert.IsNull(subWorld.Parallax);
    }

    [TestMethod]
    [DataRow("0", new double[] { 0, 4, 8, 12, 16 })]
    [DataRow("0.5", new double[] { 3, 7, 11, 15, 19 })]
    [DataRow("1", new double[] { 2, 6, 10, 14, 18 })]
    public async Task Tile_RepeatsAndScrollsAtItsSpeed(string speed, double[] expectedScreenColumns)
    {
        var world = await LoadThrowablesAsync($"Speed = {speed}");

        var glyphs = Render(world, viewportWidthCells: 20, targetCenterX: 52, out var camera);

        Assert.AreEqual(42, camera.Position.X);
        var stars = glyphs.Where(glyph => glyph.Character == Star).ToList();
        CollectionAssert.AreEqual(expectedScreenColumns, stars.Select(glyph => glyph.PixelX).ToArray());
        Assert.IsTrue(stars.All(glyph => glyph.PixelY == 0 && glyph.ForeColor == world.Palette.TryGetColor('3')));
    }

    [TestMethod]
    public async Task Backdrop_FillsTheLayerRowsBehindTheTile()
    {
        var world = await LoadThrowablesAsync("Backdrop = G");
        var backdrop = world.Palette.TryGetColor('G');

        var glyphs = Render(world, viewportWidthCells: 20, targetCenterX: 52, out _);

        var fillIndices = Enumerable.Range(0, glyphs.Count).Where(index => glyphs[index].BackColor == backdrop).ToList();
        Assert.HasCount(20, fillIndices);
        Assert.IsTrue(fillIndices.All(index => glyphs[index].Character == ' ' && glyphs[index].PixelY == 0));
        Assert.IsLessThan(glyphs.FindIndex(glyph => glyph.Character == Star), fillIndices.Max());
    }

    [TestMethod]
    public async Task WorldNarrowerThanView_DrawsNothingPastItsEdges()
    {
        var world = await LoadThrowablesAsync("Speed = 0.25");

        var glyphs = Render(world, viewportWidthCells: 120, targetCenterX: 50, out var camera);

        Assert.IsLessThan(0, camera.Position.X);
        var worldColumns = glyphs.Where(glyph => glyph.Character == Star).Select(glyph => glyph.PixelX + camera.Position.X).ToList();
        Assert.IsTrue(worldColumns.All(x => x >= 0 && x + 1 <= world.WidthCells));
        // The tile still reaches both edges: the nearest star is less than one tile width away.
        Assert.IsLessThan(4, worldColumns.Min());
        Assert.IsGreaterThan(world.WidthCells - 4, worldColumns.Max() + 1);
    }

    [TestMethod]
    [DataRow("Speed = 1.5", "*", "Speed")]
    [DataRow("Speed = fast", "*", "Speed")]
    [DataRow("Backdrop = GG", "*", "Backdrop")]
    [DataRow("Sped = 0.5", "*", "Sped")]
    [DataRow("Speed = 0.5", null, "parallax_characters.txt")]
    public async Task InvalidParallax_FailsToLoad(string settings, string? chars, string expectedInMessage)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => LoadThrowablesAsync(settings, chars));

        Assert.Contains(expectedInMessage, error.Message);
    }

    [TestMethod]
    public async Task TileTallerThanTheWorld_FailsToLoad()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            LoadThrowablesAsync("Speed = 0.5", string.Join('\n', Enumerable.Repeat("*", 26))));

        Assert.Contains("taller", error.Message);
    }
}
