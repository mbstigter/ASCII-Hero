using System.Reflection;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class WorldSelectRendererTests
{
    [TestMethod]
    [DataRow("0.5.0+123456789abcdef", "v0.5.0 build 1234567")]
    [DataRow("0.5.0+abc", "v0.5.0 build abc")]
    [DataRow("0.5.0", "v0.5.0")]
    public void FormatVersionLabel_UsesVersionAndAvailableShortRevision(string version, string expected)
    {
        Assert.AreEqual(expected, WorldSelectRenderer.FormatVersionLabel(version));
    }

    [TestMethod]
    public async Task BuildFrame_DrawsVersionInDarkTintAtBottomRightAfterIntro()
    {
        var colors = await InterfaceColors.LoadAsync(new TestColorsProvider());
        var screen = new WorldSelectScreen([], visibleSlotCount: 0);
        screen.Update(new InputState(), WorldSelectScreen.IntroDurationSeconds);

        var glyphs = WorldSelectRenderer.BuildFrame(screen, colors, viewportWidthCells: 100, viewportHeightCells: 40,
            cellWidthPixels: 8, cellHeightPixels: 16);
        var version = WorldSelectRenderer.VersionLabel;
        var versionGlyphs = glyphs.Where(glyph => glyph.PixelY == 39 * 16).OrderBy(glyph => glyph.PixelX).ToArray();

        Assert.AreEqual(version, string.Concat(versionGlyphs.Select(glyph => glyph.Character)));
        Assert.HasCount(version.Length, versionGlyphs);
        for (var index = 0; index < version.Length; index++)
        {
            Assert.AreEqual((100 - version.Length + index) * 8.0, versionGlyphs[index].PixelX);
            Assert.AreEqual("#123456", versionGlyphs[index].ForeColor);
            Assert.IsNull(versionGlyphs[index].BackColor);
        }
        var assemblyVersion = typeof(WorldSelectRenderer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        Assert.AreEqual(WorldSelectRenderer.FormatVersionLabel(assemblyVersion), version);
    }

    [TestMethod]
    public void BuildFrame_DoesNotDrawVersionDuringIntro()
    {
        var screen = new WorldSelectScreen([], visibleSlotCount: 0);
        var glyphs = WorldSelectRenderer.BuildFrame(screen, InterfaceColors.Fallback,
            viewportWidthCells: 100, viewportHeightCells: 40, cellWidthPixels: 8, cellHeightPixels: 16);

        Assert.IsFalse(glyphs.Any(glyph => glyph.PixelY == 39 * 16));
    }

    [TestMethod]
    public async Task BeginningThumbnail_TopRowMatchesDaySkyBackdrop()
    {
        var provider = new DiskAssetFileProvider();
        var world = await WorldCatalog.LoadAsync(provider, "TheBeginning1");
        var settings = IniDocument.Parse((await provider.TryReadTextAsync("Assets/Worlds/TheBeginning1/TheBeginning1_settings.ini"))!);
        var dayBackdrop = settings.TryGetValue("Parallax.Day", "Backdrop");
        Assert.IsNotNull(dayBackdrop);
        Assert.AreEqual(1, dayBackdrop.Length);
        var skyColor = world.Palette.TryGetColor(dayBackdrop[0]);
        Assert.IsNotNull(skyColor);
        var screen = new WorldSelectScreen([world], visibleSlotCount: 1);
        screen.Update(new InputState(), WorldSelectScreen.IntroDurationSeconds);
        var glyphs = WorldSelectRenderer.BuildFrame(screen, InterfaceColors.Fallback,
            viewportWidthCells: 100, viewportHeightCells: 40, cellWidthPixels: 1, cellHeightPixels: 1);
        var topRow = (40 - WorldSelectRenderer.BlockHeight) / 2.0 + 2;
        var firstColumn = (100 - WorldSelectRenderer.SlotPitch) / 2.0 + 1;
        for (var col = 0; col < WorldCatalog.ThumbnailWidth; col++)
        {
            var pixel = Assert.ContainsSingle(glyphs.Where(glyph => glyph.PixelX == firstColumn + col && glyph.PixelY == topRow));
            Assert.AreEqual(' ', pixel.Character);
            Assert.AreEqual(skyColor, pixel.BackColor);
        }
    }

    [TestMethod]
    public void Progress_KeepsBestScoreAndCompletionSeparatelyPerWorld()
    {
        var screen = new WorldSelectScreen([], 0);
        screen.RecordRun("World", 200, completed: false, medal: WorldCompletionRating.Gold);
        screen.RecordRun("World", 0, completed: true);
        screen.RecordRun("World", 50, completed: true, medal: WorldCompletionRating.Silver);
        screen.RecordRun("World", 20, completed: true, medal: WorldCompletionRating.Bronze);
        screen.RecordRun("Other", 0, completed: true);

        Assert.AreEqual((true, 200, WorldCompletionRating.Silver), screen.GetProgress("World"));
        Assert.AreEqual((true, 0, WorldCompletionRating.None), screen.GetProgress("Other"));
        Assert.AreEqual((false, 0, WorldCompletionRating.None), screen.GetProgress("Unknown"));
        Assert.AreEqual((false, 0, WorldCompletionRating.None), new WorldSelectScreen([], 0).GetProgress("World"));
        screen.RecordRun("World", 100, completed: true, medal: WorldCompletionRating.Gold);
        Assert.AreEqual((true, 200, WorldCompletionRating.Gold), screen.GetProgress("World"));
    }

    [TestMethod]
    public void RecordRun_ReportsOnlyStrictHighScoreImprovements()
    {
        var screen = new WorldSelectScreen([], 0);

        Assert.IsFalse(screen.RecordRun("World", 0, completed: true));
        Assert.IsTrue(screen.RecordRun("World", 10, completed: false));
        Assert.IsFalse(screen.RecordRun("World", 10, completed: true, medal: WorldCompletionRating.Bronze));
        Assert.IsFalse(screen.RecordRun("World", 5, completed: false));
        Assert.IsTrue(screen.RecordRun("World", 11, completed: true, medal: WorldCompletionRating.Silver));
        Assert.AreEqual((true, 11, WorldCompletionRating.Silver), screen.GetProgress("World"));
    }

    [TestMethod]
    public async Task BuildFrame_ShowsCompletionOverlaysAndSelectedHighScore()
    {
        var provider = new DiskAssetFileProvider();
        var worlds = new[]
        {
            await WorldCatalog.LoadAsync(provider, "TheForest"),
            await WorldCatalog.LoadAsync(provider, "Parallax"),
            await WorldCatalog.LoadAsync(provider, "ClassicalWorld"),
        };
        var colors = await InterfaceColors.LoadAsync(new TestColorsProvider());
        worlds[0].CurrentThumbnailFrame.Chars[0, WorldCatalog.ThumbnailWidth - 1] = 'X';
        var screen = new WorldSelectScreen(worlds, 3);
        screen.RecordRun(worlds[0].WorldName, 123, completed: true);
        screen.RecordRun(worlds[1].WorldName, 0, completed: true);
        screen.RecordRun(worlds[2].WorldName, 456, completed: false);
        var input = new InputState();
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        screen.Update(input, 0.21);

        var glyphs = WorldSelectRenderer.BuildFrame(screen, colors, 100, 40, 8, 16);
        var checks = glyphs.Where(glyph => glyph.Character == '✓').OrderBy(glyph => glyph.PixelX).ToArray();
        Assert.HasCount(2, checks);
        Assert.AreEqual(39 * 8.0, checks[0].PixelX);
        Assert.AreEqual(57 * 8.0, checks[1].PixelX);
        Assert.AreEqual(16.5 * 16, checks[0].PixelY);
        Assert.AreEqual(colors.Interface.Normal, checks[0].ForeColor);
        Assert.AreEqual(colors.Interface.Normal, checks[1].ForeColor);
        var overlayCell = glyphs.Where(g => g.PixelX == checks[0].PixelX && g.PixelY == checks[0].PixelY).ToArray();
        Assert.HasCount(2, overlayCell);
        Assert.AreEqual('X', overlayCell[0].Character);
        Assert.AreEqual('✓', overlayCell[1].Character);
        Assert.IsNull(overlayCell[1].BackColor);

        var score = glyphs.Where(glyph => glyph.PixelY == 25.5 * 16).OrderBy(glyph => glyph.PixelX).ToArray();
        Assert.AreEqual("High score: 123", string.Concat(score.Select(glyph => glyph.Character)));
        Assert.AreEqual(24 * 8.0, score[0].PixelX);
        Assert.IsTrue(score.Take(12).All(glyph => glyph.ForeColor == colors.Interface.Normal));
        Assert.IsTrue(score.Skip(12).All(glyph => glyph.ForeColor == colors.Interface.Dark));
        Assert.IsTrue(glyphs.Any(glyph => glyph.Character == 'M' && glyph.PixelY == 27.5 * 16));

        input.KeyDown("ArrowRight");
        screen.Update(input, 0.1);
        glyphs = WorldSelectRenderer.BuildFrame(screen, colors, 100, 40, 8, 16);
        Assert.IsFalse(glyphs.Any(glyph => glyph.PixelY == 25.5 * 16));
        var selectedCheck = glyphs.Single(glyph => glyph.Character == '✓' && glyph.PixelX == 57 * 8);
        Assert.AreEqual(colors.Interface.Normal, selectedCheck.ForeColor);

        input.KeyUp("ArrowRight");
        screen.Update(input, 0.1);
        input.KeyDown("ArrowRight");
        screen.Update(input, 0.1);
        glyphs = WorldSelectRenderer.BuildFrame(screen, colors, 100, 40, 8, 16);
        score = [.. glyphs.Where(glyph => glyph.PixelY == 25.5 * 16).OrderBy(glyph => glyph.PixelX)];
        Assert.AreEqual("High score: 456", string.Concat(score.Select(glyph => glyph.Character)));
        Assert.AreEqual(60 * 8.0, score[0].PixelX);
        Assert.HasCount(2, glyphs.Where(glyph => glyph.Character == '✓'));
    }

    [TestMethod]
    [DataRow(WorldCompletionRating.Bronze, 'A', 'B')]
    [DataRow(WorldCompletionRating.Silver, 'V', '3')]
    [DataRow(WorldCompletionRating.Gold, 'Y', 'Z')]
    public async Task BuildFrame_MedalSpinsInThumbnailCorner(WorldCompletionRating medal, char normal, char light)
    {
        var world = await WorldCatalog.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        world.CurrentThumbnailFrame.Chars[0, WorldCatalog.ThumbnailWidth - 1] = 'X';
        var screen = new WorldSelectScreen([world], 1);
        screen.RecordRun(world.WorldName, 100, completed: true, medal);
        var input = new InputState();
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);

        foreach (var (elapsed, medalCode, medalCharacter) in new[] { (0.0, light, '⊙'), (0.21, normal, '|'), (0.21, light, '⊙'), (0.21, normal, '|') })
        {
            screen.Update(input, elapsed);
            var glyphs = WorldSelectRenderer.BuildFrame(screen, InterfaceColors.Fallback, 100, 40, 8, 16);
            var cell = glyphs.Where(g => g.PixelX == 57 * 8 && g.PixelY == 16.5 * 16).ToArray();
            Assert.HasCount(2, cell);
            Assert.AreEqual('X', cell[0].Character);
            Assert.AreEqual(medalCharacter, cell[1].Character);
            Assert.AreEqual(world.Palette.TryGetColor(medalCode), cell[1].ForeColor);
            Assert.IsNull(cell[1].BackColor);
            var score = glyphs.Where(g => g.PixelY == 25.5 * 16).OrderBy(g => g.PixelX).ToArray();
            Assert.AreEqual("High score: 100", string.Concat(score.Select(g => g.Character)));
            Assert.AreEqual(42 * 8.0, score[0].PixelX);
            Assert.IsTrue(score.Take(12).All(g => g.ForeColor == InterfaceColors.Fallback.Interface.Normal));
            Assert.IsTrue(score.Skip(12).All(g => g.ForeColor == InterfaceColors.Fallback.Interface.Dark));
        }
    }

    [TestMethod]
    public async Task BuildFrame_ShowsMedalsForSelectedAndUnselectedWorlds()
    {
        var provider = new DiskAssetFileProvider();
        var worlds = new[] { await WorldCatalog.LoadAsync(provider, "TheForest"), await WorldCatalog.LoadAsync(provider, "Parallax") };
        var screen = new WorldSelectScreen(worlds, 3);
        screen.RecordRun(worlds[0].WorldName, 0, completed: true, medal: WorldCompletionRating.Bronze);
        screen.RecordRun(worlds[1].WorldName, 25, completed: true, medal: WorldCompletionRating.Silver);
        screen.RecordRun(worlds[1].WorldName, 50, completed: true, medal: WorldCompletionRating.Bronze);
        var input = new InputState();
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        var glyphs = WorldSelectRenderer.BuildFrame(screen, InterfaceColors.Fallback, 100, 40, 8, 16);
        Assert.AreEqual("High score: 0", string.Concat(glyphs.Where(g => g.PixelY == 25.5 * 16).OrderBy(g => g.PixelX).Select(g => g.Character)));
        var bronze = glyphs.Last(g => g.PixelX == 39 * 8 && g.PixelY == 16.5 * 16);
        var silver = glyphs.Last(g => g.PixelX == 57 * 8 && g.PixelY == 16.5 * 16);
        Assert.AreEqual('⊙', bronze.Character);
        Assert.AreEqual('⊙', silver.Character);
        Assert.AreEqual(worlds[0].Palette.TryGetColor('B'), bronze.ForeColor);
        Assert.AreEqual(worlds[1].Palette.TryGetColor('3'), silver.ForeColor);
        Assert.IsNull(bronze.BackColor);
        Assert.IsNull(silver.BackColor);
        Assert.IsFalse(glyphs.Any(g => g.Character == '✓'));

        input.KeyDown("ArrowRight");
        screen.Update(input, 0.21);
        glyphs = WorldSelectRenderer.BuildFrame(screen, InterfaceColors.Fallback, 100, 40, 8, 16);
        Assert.AreEqual("High score: 50", string.Concat(glyphs.Where(g => g.PixelY == 25.5 * 16).OrderBy(g => g.PixelX).Select(g => g.Character)));
        bronze = glyphs.Last(g => g.PixelX == 39 * 8 && g.PixelY == 16.5 * 16);
        silver = glyphs.Last(g => g.PixelX == 57 * 8 && g.PixelY == 16.5 * 16);
        Assert.AreEqual('|', bronze.Character);
        Assert.AreEqual('|', silver.Character);
        Assert.AreEqual(worlds[0].Palette.TryGetColor('A'), bronze.ForeColor);
        Assert.AreEqual(worlds[1].Palette.TryGetColor('V'), silver.ForeColor);
    }

    [TestMethod]
    public async Task BuildFrame_LongHighScoreStaysInsideViewportAtRightEdge()
    {
        var world = await WorldCatalog.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var screen = new WorldSelectScreen([world, world, world, world, world], 5);
        screen.RecordRun(world.WorldName, int.MaxValue, completed: true, medal: WorldCompletionRating.Gold);
        var input = new InputState();
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        for (var index = 0; index < 4; index++)
        {
            input.KeyDown("ArrowRight");
            screen.Update(input, 0.1);
            input.KeyUp("ArrowRight");
            screen.Update(input, 0.1);
        }

        var glyphs = WorldSelectRenderer.BuildFrame(screen, InterfaceColors.Fallback, 90, 40, 8, 16);
        var score = glyphs.Where(g => g.PixelY == 25.5 * 16).OrderBy(g => g.PixelX).ToArray();
        Assert.AreEqual("High score: 2147483647", string.Concat(score.Select(g => g.Character)));
        Assert.AreEqual((90 - score.Length) * 8.0, score[0].PixelX);
        Assert.AreEqual(89 * 8.0, score[^1].PixelX);
    }

    [TestMethod]
    public void BuildLoadingFrame_PlacesLabelAndBarBelowControls()
    {
        var screen = new WorldSelectScreen([], 0);
        screen.Update(new InputState(), WorldSelectScreen.IntroDurationSeconds);
        var bar = WorldLoadingRenderer.CreateLoadingBar(InterfaceColors.Fallback, 80, 25, 10);
        var glyphs = WorldLoadingRenderer.BuildLoadingFrame(screen, InterfaceColors.Fallback, bar, 80, 25, 8, 16);

        Assert.AreEqual(23.0, bar.Row);
        Assert.AreEqual("Loading...", string.Concat(glyphs.Where(g => g.PixelY == 22 * 16).OrderBy(g => g.PixelX).Select(g => g.Character)));
        Assert.HasCount(30, glyphs.Where(g => g.PixelY == 23 * 16 && g.Character is '█' or '░'));
        Assert.IsTrue(glyphs.Any(g => g.PixelY == 20 * 16 && g.Character == 'M'));
    }

    [TestMethod]
    public async Task InterfaceColors_CyclesConfiguredSectionsAndPreservesMessageColors()
    {
        var colors = await InterfaceColors.LoadAsync(new DiskAssetFileProvider());
        Assert.AreEqual("Green", colors.ForegroundName);
        var previous = colors.CycleForeground(-1);
        Assert.AreEqual("White", previous.ForegroundName);
        Assert.AreEqual(colors.White, previous.Interface);
        var next = colors.CycleForeground(1);
        Assert.AreEqual("Amber", next.ForegroundName);
        Assert.AreEqual(colors.Amber, next.Interface);
        Assert.AreEqual(colors.Red, next.Red);
        Assert.AreEqual(colors.Background, next.Background);
        Assert.AreEqual("Green", next.CycleForeground(-1).ForegroundName);
        Assert.AreEqual("Green", InterfaceColors.Fallback.CycleForeground(1).ForegroundName);
        Assert.AreEqual("Amber", colors.FindForeground("amber")!.ForegroundName);
        Assert.IsNull(colors.FindForeground("removed"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => colors.CycleForeground(0));
    }

    [TestMethod]
    public async Task InterfaceColors_CyclesCustomSectionsAndRetainsMissingDefault()
    {
        var colors = await InterfaceColors.LoadAsync(new CustomColorsProvider());
        Assert.AreEqual("Missing", colors.ForegroundName);
        var first = colors.CycleForeground(1);
        Assert.AreEqual("Custom", first.ForegroundName);
        Assert.AreEqual("#123456", first.Interface.Normal);
        var second = first.CycleForeground(1);
        Assert.AreEqual("Blue", second.ForegroundName);
        Assert.AreEqual("Missing", second.CycleForeground(1).ForegroundName);
        Assert.AreEqual("Missing", first.CycleForeground(-1).ForegroundName);
    }

    private sealed class TestColorsProvider : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) => Task.FromResult<string?>(
            "[Defaults]\nForeground = Green\n[Green]\nGreenDark = #123456\nGreenNormal = #abcdef\nGreenLight = #ffffff");
    }

    private sealed class CustomColorsProvider : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) => Task.FromResult<string?>(
            "[Defaults]\nForeground = Missing\n[Custom]\nCustomNormal = #123456\n[Blue]\nBlueNormal = #abcdef");
    }
}
