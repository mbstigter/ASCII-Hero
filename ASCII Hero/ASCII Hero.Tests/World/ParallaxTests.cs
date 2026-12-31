using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

/// <summary>
/// The optional parallax layer: a repeating strip on the world's top rows, drawn behind the
/// background layer over its optional backdrop color, scrolling horizontally at its own speed.
/// </summary>
[TestClass]
public sealed class ParallaxTests
{
    private const string ThrowablesFolder = "Assets/Worlds/Throwables";
    private const char Star = 'Ж';
    private static readonly string[] AllPeriods = ["Dawn", "Day", "Dusk", "Night"];
    private static readonly string[] CycleFromDay = ["Day", "Dusk", "Night", "Dawn", "Day"];
    private static readonly string[] DayAndNight = ["Day", "Night"];

    /// <summary>Serves the given files (null = missing) in place of the ones on disk.</summary>
    private sealed class OverlayProvider(Dictionary<string, string?> files) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public Task<string?> TryReadTextAsync(string relativePath) =>
            files.TryGetValue(relativePath, out var file) ? Task.FromResult(file) : _disk.TryReadTextAsync(relativePath);
    }

    /// <summary>A clock stopped at half past the given local hour.</summary>
    private sealed class FixedClock(int hour) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2025, 6, 1, hour, 30, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    /// <summary>
    /// Throwables with a plain one-row, four-column tile holding a single white star (none when
    /// <paramref name="chars"/> is null; <paramref name="backColors"/> gives its fill colors), plus
    /// any time-of-day <paramref name="variantChars"/> (e.g. <c>["night"] = "Д..."</c>), at the given local hour.
    /// </summary>
    private static Task<World2D> LoadThrowablesAsync(
        string parallaxSettings,
        string? chars = "Ж...",
        Dictionary<string, string?>? variantChars = null,
        int hour = 12,
        string? backColors = null)
    {
        var files = new Dictionary<string, string?>
        {
            [$"{ThrowablesFolder}/Throwables_settings.ini"] = $"[Layout]\nEmptyChar = '.'\n[Parallax]\n{parallaxSettings}\n",
            [$"{ThrowablesFolder}/Throwables_parallax_characters.txt"] = chars,
            [$"{ThrowablesFolder}/Throwables_parallax_foregroundcolors.txt"] = chars is null ? null : "3...",
            [$"{ThrowablesFolder}/Throwables_parallax_backgroundcolors.txt"] = backColors,
        };
        foreach (var (variant, content) in variantChars ?? [])
        {
            files[$"{ThrowablesFolder}/Throwables_parallax_{variant}_characters.txt"] = content;
        }

        return World2D.LoadAsync(new OverlayProvider(files), "Throwables", clock: new FixedClock(hour));
    }

    private static List<Glyph> Render(World2D world, double viewportWidthCells, double targetCenterX, out Camera camera)
    {
        camera = new Camera();
        camera.SnapTo(new Vector2D(targetCenterX, 0), Vector2D.Zero, world.WidthCells, world.HeightCells, viewportWidthCells, 25);
        return new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 }
            .BuildFrame(world, camera, viewportWidthCells, 25);
    }

    private static IEnumerable<double> StarColumns(List<Glyph> glyphs) =>
        glyphs.Where(glyph => glyph.Character == Star).Select(glyph => glyph.PixelX);

    private static Dictionary<string, string?> FourVariants() =>
        new() { ["dawn"] = "Д...", ["day"] = "Ж...", ["dusk"] = "Д...", ["night"] = "Д..." };

    [TestMethod]
    public async Task SharedSky_PreservesEveryBeginningVariantAndFrame()
    {
        const string beginningFolder = "Assets/Worlds/TheBeginning1";
        const string forestFolder = "Assets/Worlds/TheForest";
        var disk = new DiskAssetFileProvider();
        var settings = await disk.TryReadTextAsync($"{beginningFolder}/TheBeginning1_settings.ini");
        Assert.IsNotNull(settings);
        var files = new Dictionary<string, string?>
        {
            [$"{beginningFolder}/TheBeginning1_settings.ini"] = settings.Replace("Source = Sky6", ""),
        };
        foreach (var clip in new[] { "dawn", "day", "dusk", "night" })
        {
            foreach (var layer in new[] { "characters", "foregroundcolors", "backgroundcolors" })
            {
                files[$"{beginningFolder}/TheBeginning1_parallax_{clip}_{layer}.txt"] =
                    await disk.TryReadTextAsync($"{forestFolder}/TheForest_parallax_{clip}_{layer}.txt");
            }
        }

        var original = await World2D.LoadAsync(new OverlayProvider(files), "TheBeginning1", clock: new FixedClock(12));
        var sharedProvider = new OverlayProvider(new()
        {
            [$"{beginningFolder}/TheBeginning1_settings.ini"] = settings.Replace("Source = Sky6", "Source = Sky10"),
        });
        var shared = await World2D.LoadAsync(sharedProvider, "TheBeginning1", clock: new FixedClock(12));
        Assert.AreEqual(original.Parallax!.Clip, shared.Parallax!.Clip);
        Assert.HasCount(4, shared.ParallaxVariants);
        foreach (var expected in original.ParallaxVariants)
        {
            var actual = shared.ParallaxVariants.Single(variant => variant.Clip == expected.Clip);
            Assert.AreEqual(10, actual.Height);
            Assert.AreEqual(expected.Width, actual.Width);
            Assert.AreEqual(expected.Height, actual.Height);
            Assert.AreEqual(expected.Speed, actual.Speed);
            Assert.AreEqual(expected.Drift, actual.Drift);
            Assert.AreEqual(expected.BackdropColor, actual.BackdropColor);
            Assert.AreEqual(expected.FrameDurationSeconds, actual.FrameDurationSeconds);
            Assert.AreEqual(expected.AnimationMode, actual.AnimationMode);
            Assert.AreEqual(expected.DefaultFrame, actual.DefaultFrame);
            Assert.AreEqual(expected.Reverse, actual.Reverse);
            Assert.HasCount(expected.Frames.Count, actual.Frames);
            for (var frame = 0; frame < expected.Frames.Count; frame++)
            {
                for (var y = 0; y < expected.Height; y++)
                {
                    for (var x = 0; x < expected.Width; x++)
                    {
                        Assert.AreEqual(expected.Frames[frame].Chars[y, x], actual.Frames[frame].Chars[y, x]);
                        Assert.AreEqual(expected.Frames[frame].ForeColors[y, x], actual.Frames[frame].ForeColors[y, x]);
                        Assert.AreEqual(expected.Frames[frame].BackColors[y, x], actual.Frames[frame].BackColors[y, x]);
                    }
                }
            }
        }
    }

    [TestMethod]
    public async Task Beginning_UsesSixRowSkyWithCompleteArtworkAndAnimatedNight()
    {
        var disk = new DiskAssetFileProvider();
        var settings = await disk.TryReadTextAsync("Assets/Worlds/TheBeginning1/TheBeginning1_settings.ini");
        Assert.IsNotNull(settings);
        Assert.AreEqual("Sky6", IniDocument.Parse(settings).TryGetValue("Parallax", "Source"));

        var world = await World2D.LoadAsync(disk, "TheBeginning1", clock: new FixedClock(12));
        CollectionAssert.AreEqual(AllPeriods, world.ParallaxVariants.Select(layer => layer.Clip).ToArray());
        Assert.AreEqual("Day", world.Parallax!.Clip);
        foreach (var layer in world.ParallaxVariants)
        {
            Assert.AreEqual(6, layer.Height, layer.Clip);
            Assert.AreEqual(layer.Clip == "Night" ? 20 : 40, layer.Width, layer.Clip);
            Assert.HasCount(layer.Clip == "Night" ? 2 : 1, layer.Frames, layer.Clip);
            var backgroundCodes = layer.Clip switch
            {
                "Dawn" => "GHIJ7Z",
                "Dusk" => "GHHPMN",
                "Night" => "GGGGGH",
                _ => null,
            };
            foreach (var frame in layer.Frames)
            {
                Assert.AreEqual(layer.Height, frame.Chars.GetLength(0));
                Assert.AreEqual(layer.Width, frame.Chars.GetLength(1));
                for (var y = 0; y < layer.Height; y++)
                {
                    for (var x = 0; x < layer.Width; x++)
                    {
                        Assert.AreNotEqual('\t', frame.Chars[y, x], layer.Clip);
                        if (backgroundCodes is not null)
                        {
                            Assert.AreNotEqual(world.EmptyChar, frame.Chars[y, x], layer.Clip);
                            Assert.AreEqual(world.Palette.TryGetColor(backgroundCodes[y]), frame.BackColors[y, x], layer.Clip);
                        }
                    }
                }
            }
        }

        var night = world.ParallaxVariants.Single(layer => layer.Clip == "Night");
        Assert.AreEqual(0.8, night.FrameDurationSeconds);
        Assert.AreEqual('☼', night.Frames[0].Chars[2, 9]);
        Assert.AreNotEqual(night.Frames[0].Chars[0, 4], night.Frames[1].Chars[0, 4]);
        night.Advance(0.8);
        Assert.AreSame(night.Frames[1], night.CurrentFrame);
    }

    [TestMethod]
    public async Task SixRowSky_AllAuthoredLayersMatchTheirFrameDimensions()
    {
        var disk = new DiskAssetFileProvider();
        foreach (var clip in new[] { "dawn", "day", "dusk", "night" })
        {
            var width = clip == "night" ? 20 : 40;
            var frameCount = clip == "night" ? 2 : 1;
            foreach (var layer in new[] { "characters", "foregroundcolors", "backgroundcolors" })
            {
                if (clip == "day" && layer == "backgroundcolors")
                {
                    continue;
                }
                var path = $"Assets/Global/Parallax/Sky6/Sky6_parallax_{clip}_{layer}.txt";
                var content = await disk.TryReadTextAsync(path);
                Assert.IsNotNull(content, path);
                var rows = content.Replace("\r\n", "\n").Split('\n');
                Assert.HasCount(frameCount * 7 + 1, rows, path);
                for (var frame = 0; frame < frameCount; frame++)
                {
                    for (var row = 0; row < 6; row++)
                    {
                        Assert.AreEqual(width, rows[frame * 7 + row].Length, $"{path}, frame {frame}, row {row}");
                    }
                    Assert.AreEqual(frame == frameCount - 1 ? "//end" : "//end frame", rows[frame * 7 + 6], path);
                }
            }
        }
    }

    [TestMethod]
    public async Task SharedSky_CanBeUsedByAnotherWorldAndIgnoresLocalArt()
    {
        var world = await LoadThrowablesAsync("Source = Sky10\nClip = Day", chars: "Ж...");

        Assert.HasCount(4, world.ParallaxVariants);
        Assert.AreEqual("Day", world.Parallax!.Clip);
        Assert.AreEqual(10, world.Parallax.Height);
        Assert.AreEqual(40, world.Parallax.Width);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("../Sky10")]
    [DataRow("Sky10/other")]
    [DataRow("Sky10\\other")]
    [DataRow("Sky 10")]
    public async Task InvalidSharedSource_FailsToLoad(string source)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => LoadThrowablesAsync($"Source = {source}"));

        Assert.Contains("Source", error.Message);
    }

    [TestMethod]
    public async Task MissingSharedSource_DoesNotFallBackToLocalArt()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => LoadThrowablesAsync("Source = MissingSky"));

        Assert.Contains("Assets/Global/Parallax/MissingSky", error.Message);
    }

    [TestMethod]
    public async Task IncompleteSharedSource_DoesNotFallBackToLocalArt()
    {
        var provider = new OverlayProvider(new()
        {
            [$"{ThrowablesFolder}/Throwables_settings.ini"] = "[Layout]\nEmptyChar = '.'\n[Parallax]\nSource = Sky10\n",
            [$"{ThrowablesFolder}/Throwables_parallax_night_characters.txt"] = "*",
            ["Assets/Global/Parallax/Sky10/Sky10_parallax_night_characters.txt"] = null,
        });

        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(provider, "Throwables"));

        Assert.Contains("Sky10_parallax_night", error.Message);
    }

    [TestMethod]
    public async Task Source_IsNotAllowedOnIndividualVariants()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            LoadThrowablesAsync("[Parallax.Day]\nSource = Sky10", chars: null, variantChars: FourVariants()));

        Assert.Contains("Source", error.Message);
    }

    [TestMethod]
    [DataRow("", 12, "Day")]
    [DataRow("Clip = Auto", 0, "Night")]
    [DataRow("Clip = Dusk", 12, "Dusk")]
    [DataRow("Clip = dawn", 0, "Dawn")]
    public async Task Clip_PicksOneOfFourVariants(string clipSetting, int hour, string expectedClip)
    {
        var world = await LoadThrowablesAsync(clipSetting, chars: null, variantChars: FourVariants(), hour: hour);

        Assert.AreEqual(expectedClip, world.Parallax?.Clip);
    }

    [TestMethod]
    public async Task CycleParallax_ShowsEveryLoadedVariantInTurn()
    {
        var world = await LoadThrowablesAsync("", chars: null, variantChars: FourVariants(), hour: 12);

        var shown = new List<string?> { world.Parallax?.Clip };
        for (var press = 0; press < 4; press++)
        {
            world.CycleParallax();
            shown.Add(world.Parallax?.Clip);
        }

        CollectionAssert.AreEqual(CycleFromDay, shown);
    }

    [TestMethod]
    public async Task WorldWithoutParallaxFiles_HasNoLayer()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "_EasterEggs/Atari");

        Assert.IsNull(world.Parallax);
    }

    [TestMethod]
    public async Task NestedWorld_MissingParallaxCharacters_ReportsFilenameStems()
    {
        const string folder = "Assets/Worlds/_EasterEggs/Atari";
        var disk = new DiskAssetFileProvider();
        var settings = await disk.TryReadTextAsync($"{folder}/Atari_settings.ini");
        var provider = new OverlayProvider(new()
        {
            [$"{folder}/Atari_settings.ini"] = settings + "\n[Parallax]\nSpeed = 0.5\n",
        });

        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(provider, "_EasterEggs/Atari"));

        Assert.Contains("add Atari_parallax_characters.txt", error.Message);
        Assert.Contains("such as Atari_parallax_night_characters.txt", error.Message);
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
        var world = await LoadThrowablesAsync("Backdrop = G", chars: "Ж...\n....");
        var backdrop = world.Palette.TryGetColor('G');

        var glyphs = Render(world, viewportWidthCells: 20, targetCenterX: 52, out _);

        var fillIndices = Enumerable.Range(0, glyphs.Count).Where(index => glyphs[index].BackColor == backdrop).ToList();
        Assert.HasCount(40, fillIndices);
        Assert.IsTrue(fillIndices.All(index => glyphs[index].Character == ' ' && glyphs[index].PixelY is 0 or 1));
        Assert.IsLessThan(glyphs.FindIndex(glyph => glyph.Character == Star), fillIndices.Max());
    }

    [TestMethod]
    public async Task BackdropWithAnEmptyOneColumnTile_ColorsJustTheTopRows()
    {
        var world = await LoadThrowablesAsync("Backdrop = G", chars: ".\n.\n.");
        var backdrop = world.Palette.TryGetColor('G');

        var glyphs = Render(world, viewportWidthCells: 20, targetCenterX: 52, out _);

        var filled = glyphs.Where(glyph => glyph.BackColor == backdrop).ToList();
        Assert.HasCount(60, filled);
        CollectionAssert.AreEquivalent(new double[] { 0, 1, 2 }, filled.Select(glyph => glyph.PixelY).Distinct().ToArray());
    }

    [TestMethod]
    public async Task BackgroundColors_FillTheTileCellsThatDrawACharacter()
    {
        // The star and the space are filled; the empty cells stay transparent.
        var world = await LoadThrowablesAsync("Speed = 0", chars: "Ж ..", backColors: "GGGG");

        var glyphs = Render(world, viewportWidthCells: 20, targetCenterX: 52, out _);

        var filled = glyphs.Where(glyph => glyph.BackColor == world.Palette.TryGetColor('G')).ToList();
        CollectionAssert.AreEqual(
            new double[] { 0, 1, 4, 5, 8, 9, 12, 13, 16, 17 },
            filled.Select(glyph => glyph.PixelX).Order().ToArray());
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
    [DataRow("Backdrop = G, H", "*", "Backdrop")]
    [DataRow("Sped = 0.5", "*", "Sped")]
    [DataRow("Speed = 0.5", null, "parallax_characters.txt")]
    [DataRow("Drift = fast", "*", "Drift")]
    [DataRow("FrameDurationSeconds = 0", "*", "FrameDurationSeconds")]
    [DataRow("Mode = Sometimes", "*", "Mode")]
    [DataRow("Mode = 1", "*", "Mode")]
    [DataRow("DefaultFrame = 1", "*", "DefaultFrame")]
    [DataRow("Reverse = maybe", "*", "Reverse")]
    [DataRow("Clip = Noon", "*", "Clip")]
    [DataRow("Clip = Dusk", "*", "Clip")]
    [DataRow("[Parallax.Noon]", "*", "Parallax.Noon")]
    [DataRow("[Parallax.Dusk]\nSpeed = 0.5", "*", "parallax_dusk_characters.txt")]
    [DataRow("Speed = 0.5", "*\n//end\n**", "same size")]
    public async Task InvalidParallax_FailsToLoad(string settings, string? chars, string expectedInMessage)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => LoadThrowablesAsync(settings, chars));

        Assert.Contains(expectedInMessage, error.Message);
    }

    [TestMethod]
    [DataRow("Clip = Default", "Clip")]
    [DataRow("Clip = Dusk", "Clip")]
    [DataRow("[Parallax.Dusk]\nSpeed = 0.5", "parallax_dusk_characters.txt")]
    [DataRow("[Parallax.Day]\nClip = Day", "Clip")]
    public async Task InvalidDayAndNightParallax_FailsToLoad(string settings, string expectedInMessage)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            LoadThrowablesAsync(settings, chars: null, variantChars: new() { ["day"] = "Ж...", ["night"] = "Д..." }));

        Assert.Contains(expectedInMessage, error.Message);
    }

    [TestMethod]
    [DataRow("day")]
    [DataRow("night")]
    [DataRow("dawn", "dusk")]
    [DataRow("day", "dusk")]
    [DataRow("day", "dusk", "night")]
    public async Task OtherSetsOfTimeOfDayVariants_FailToLoad(params string[] periods)
    {
        // Even next to a plain tile, which would otherwise be shown.
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            LoadThrowablesAsync("Speed = 0.5", variantChars: periods.ToDictionary(period => period, string? (_) => "Д...")));

        Assert.Contains("Day and Night", error.Message);
    }

    [TestMethod]
    public async Task PlainTile_IsIgnoredNextToDayAndNightVariants()
    {
        var world = await LoadThrowablesAsync("Clip = Auto", variantChars: new() { ["day"] = "Д...", ["night"] = "Д..." }, hour: 12);

        Assert.AreEqual("Day", world.Parallax?.Clip);
        CollectionAssert.AreEqual(DayAndNight, world.ParallaxVariants.Select(variant => variant.Clip).ToArray());
    }

    [TestMethod]
    public async Task InvalidVariant_FailsToLoadAtAnyTimeOfDay()
    {
        // Midday shows the day variant, yet the broken night variant is still reported.
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            LoadThrowablesAsync(
                "[Parallax.Night]\nMode = Sometimes", chars: null, variantChars: new() { ["day"] = "Ж...", ["night"] = "Д..." }, hour: 12));

        Assert.Contains("Night", error.Message);
    }

    [TestMethod]
    public async Task TileTallerThanTheWorld_FailsToLoad()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            LoadThrowablesAsync("Speed = 0.5", string.Join('\n', Enumerable.Repeat("*", 26))));

        Assert.Contains("taller", error.Message);
    }

    [TestMethod]
    [DataRow("2", new double[] { 1, 5, 9, 13, 17 })]
    [DataRow("-2", new double[] { 3, 7, 11, 15, 19 })]
    public async Task Drift_MovesTheTileSidewaysOverTime(string drift, double[] expectedScreenColumns)
    {
        var world = await LoadThrowablesAsync($"Speed = 0\nDrift = {drift}");

        world.Parallax!.Advance(0.5);
        var glyphs = Render(world, viewportWidthCells: 20, targetCenterX: 52, out _);

        CollectionAssert.AreEqual(expectedScreenColumns, StarColumns(glyphs).ToArray());
    }

    [TestMethod]
    public async Task AnimatedTile_ShowsEachFrameInTurn()
    {
        var world = await LoadThrowablesAsync("Speed = 0\nFrameDurationSeconds = 1", chars: "Ж...\n//end\n.Ж..");
        var layer = world.Parallax!;

        var firstFrame = StarColumns(Render(world, viewportWidthCells: 20, targetCenterX: 52, out _)).First();
        layer.Advance(0.6);
        var stillFirstFrame = StarColumns(Render(world, viewportWidthCells: 20, targetCenterX: 52, out _)).First();
        layer.Advance(0.6);
        var secondFrame = StarColumns(Render(world, viewportWidthCells: 20, targetCenterX: 52, out _)).First();
        layer.Advance(1);
        var backToFirstFrame = StarColumns(Render(world, viewportWidthCells: 20, targetCenterX: 52, out _)).First();

        Assert.AreEqual(0, firstFrame);
        Assert.AreEqual(0, stillFirstFrame);
        Assert.AreEqual(1, secondFrame);
        Assert.AreEqual(0, backToFirstFrame);
    }

    [TestMethod]
    public async Task AnimatedTile_StartsOnItsDefaultFrame()
    {
        var world = await LoadThrowablesAsync("Speed = 0\nDefaultFrame = 1", chars: "Ж...\n//end\n.Ж..");

        Assert.AreSame(world.Parallax!.Frames[1], world.Parallax.CurrentFrame);
    }

    [TestMethod]
    [DataRow("", 12, "Day")]
    [DataRow("Clip = Auto", 0, "Night")]
    [DataRow("Clip = Night", 12, "Night")]
    [DataRow("Clip = day", 0, "Day")]
    public async Task Clip_PicksTheDayOrNightVariant(string clipSetting, int hour, string expectedClip)
    {
        var world = await LoadThrowablesAsync(
            clipSetting, chars: null, variantChars: new() { ["day"] = "Ж...", ["night"] = "Д..." }, hour: hour);

        Assert.AreEqual(expectedClip, world.Parallax?.Clip);
    }

    [TestMethod]
    [DataRow("", 6)]
    [DataRow("", 22)]
    [DataRow("Clip = default", 19)]
    public async Task PlainTile_ShowsAtAnyTimeOfDay(string clipSetting, int hour)
    {
        var world = await LoadThrowablesAsync(clipSetting, hour: hour);

        Assert.AreEqual("Default", world.Parallax?.Clip);
        Assert.HasCount(1, world.ParallaxVariants);
    }

    [TestMethod]
    public async Task VariantSection_OverridesTheBaseSettingsKeyByKey()
    {
        var world = await LoadThrowablesAsync(
            "Speed = 0.5\nDrift = 1\nBackdrop = G\n[Parallax.Night]\nDrift = 2",
            chars: null,
            variantChars: new() { ["day"] = "Ж...", ["night"] = "Д..." },
            hour: 0);

        var night = world.Parallax!;
        var day = world.ParallaxVariants.Single(variant => variant.Clip == "Day");
        Assert.AreEqual("Night", night.Clip);
        Assert.AreEqual(0.5, night.Speed);
        Assert.AreEqual(2, night.Drift);
        Assert.AreEqual(1, day.Drift);
        Assert.AreEqual(world.Palette.TryGetColor('G'), night.BackdropColor);
        Assert.AreEqual('Д', night.CurrentFrame.Chars[0, 0]);
    }
}
