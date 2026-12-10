using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class SpriteComponentComposerTests
{
    private static char[,] Grid(params string[] rows)
    {
        var grid = new char[rows.Length, rows[0].Length];
        for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < rows[y].Length; x++)
                grid[y, x] = rows[y][x];
        return grid;
    }

    private static SpriteFrame Frame(string[] chars, string[]? fore = null, string[]? back = null, byte[,]? light = null)
    {
        var blank = chars.Select(row => new string(' ', row.Length)).ToArray();
        return new SpriteFrame { Chars = Grid(chars), Fore = Grid(fore ?? blank), Back = Grid(back ?? blank), Light = light };
    }

    private static SpriteAsset Asset(string name, SpriteFrame frame, TileAxis axis = TileAxis.None,
        char empty = ' ', char? material = null, string? defaultMaterial = null, string? clipMaterial = null,
        char? foreground = null, char? background = null, SpriteFrame[]? frames = null,
        double? duration = null, double? cells = null, AnimationMode mode = AnimationMode.Loop, int defaultFrame = 0,
        SpriteSectionLayout? sections = null)
    {
        var clip = new SpriteClip { Name = "default", Frames = frames ?? [frame], TileAxis = axis,
            DefaultMaterial = clipMaterial, FrameDurationSeconds = duration, CellsPerFrame = cells,
            AnimationMode = mode, DefaultFrame = defaultFrame, SectionLayout = sections };
        return new SpriteAsset { Name = name, EmptyChar = empty, MaterialChar = material,
            DefaultMaterial = defaultMaterial, DefaultForeColor = foreground, DefaultBackColor = background,
            Clips = new Dictionary<string, SpriteClip>(StringComparer.OrdinalIgnoreCase) { ["default"] = clip } };
    }

    private static string Row(char[,] grid, int row = 0) => new(Enumerable.Range(0, grid.GetLength(1)).Select(x => grid[row, x]).ToArray());
    private static string Column(char[,] grid, int col = 0) => new(Enumerable.Range(0, grid.GetLength(0)).Select(y => grid[y, col]).ToArray());
    private static SpriteFrame Tile(SpriteAsset asset, int span)
    {
        var clip = asset.GetClip("default");
        return SpriteFrameTiler.Tile(clip.Frames[0], clip.TileAxis, span, clip.SectionLayout);
    }

    [TestMethod]
    public void Horizontal_BothEndsAndSingleEnd_RepeatOnlyMiddle()
    {
        var middle = Asset("Middle", Frame(["ab"]), TileAxis.Horizontal);
        var start = Asset("Start", Frame(["<"]));
        var end = Asset("End", Frame([">"]));
        var both = SpriteComponentComposer.Compose(middle, "default", (start, "default"), (end, "default"));
        Assert.AreEqual("<ab>", Row(both.GetClip("default").Frames[0].Chars));
        Assert.AreEqual("<ababa>", Row(Tile(both, 7).Chars));
        Assert.AreEqual(new SpriteSectionLayout(1, 1), both.GetClip("default").SectionLayout);
        var one = SpriteComponentComposer.Compose(middle, "default", end: (end, "default"));
        Assert.AreEqual("abab>", Row(Tile(one, 5).Chars));
        Assert.AreEqual(new SpriteSectionLayout(0, 1), one.GetClip("default").SectionLayout);
    }

    [TestMethod]
    public void Vertical_BothEndsAndSingleStart_RepeatOnlyMiddle()
    {
        var middle = Asset("Middle", Frame(["a", "b"]), TileAxis.Vertical);
        var start = Asset("Start", Frame(["T"]));
        var end = Asset("End", Frame(["B"]));
        var both = SpriteComponentComposer.Compose(middle, "default", (start, "default"), (end, "default"));
        Assert.AreEqual("TabB", Column(both.GetClip("default").Frames[0].Chars));
        Assert.AreEqual("TababaB", Column(Tile(both, 7).Chars));
        var one = SpriteComponentComposer.Compose(middle, "default", start: (start, "default"));
        Assert.AreEqual("Tabab", Column(Tile(one, 5).Chars));
    }

    [TestMethod]
    public void Components_NormalizeMarkersAndColorsWithoutLosingLiteralsOrFallthrough()
    {
        var middle = Asset("Middle", Frame(["^x"], ["1 "], [" A"]), TileAxis.Horizontal,
            material: '^', defaultMaterial: "Wood", clipMaterial: "Steel", foreground: '4', background: '5');
        var start = Asset("Start", Frame([".x"], [".2"], ["3."]), empty: '.', material: 'x');
        var end = Asset("End", Frame([" ^"], ["4 "], [" B"]), material: '$');
        var result = SpriteComponentComposer.Compose(middle, "default", (start, "default"), (end, "default"));
        var frame = result.GetClip("default").Frames[0];
        Assert.AreEqual(result.EmptyChar, frame.Chars[0, 0]);
        Assert.AreEqual(result.MaterialChar, frame.Chars[0, 1]);
        Assert.AreEqual(result.MaterialChar, frame.Chars[0, 2]);
        Assert.AreEqual('x', frame.Chars[0, 3]);
        Assert.AreEqual('^', frame.Chars[0, 5]);
        Assert.AreEqual(result.EmptyChar, frame.Fore[0, 0]);
        Assert.AreEqual('2', frame.Fore[0, 1]);
        Assert.AreEqual(result.EmptyChar, frame.Fore[0, 3]);
        Assert.AreEqual('3', frame.Back[0, 0]);
        Assert.AreEqual(result.EmptyChar, frame.Back[0, 1]);
        Assert.AreEqual('A', frame.Back[0, 3]);
        Assert.AreEqual('4', result.DefaultForeColor);
        Assert.AreEqual('5', result.DefaultBackColor);
        Assert.AreEqual("Wood", result.DefaultMaterial);
        Assert.AreEqual("Steel", result.GetClip("default").DefaultMaterial);
        var tiled = Tile(result, 8);
        Assert.AreEqual('x', tiled.Chars[0, 5]);
        Assert.AreEqual('^', tiled.Chars[0, 7]);
    }

    [TestMethod]
    public void StaticMultiFrame_SelectsDefault_ButAnimatedAndLightAreRejected()
    {
        var first = Frame(["a"]);
        var second = Frame(["b"]);
        var start = Asset("Start", first);
        var untimed = Asset("Middle", first, TileAxis.Horizontal, frames: [first, second], defaultFrame: 1);
        Assert.AreEqual("Tb", Row(SpriteComponentComposer.Compose(untimed, "default", (Asset("T", Frame(["T"])), "default")).GetClip("default").Frames[0].Chars));
        var off = Asset("Middle", first, TileAxis.Horizontal, frames: [first, second], duration: 0.1, mode: AnimationMode.Off, defaultFrame: 1);
        Assert.AreEqual("Tb", Row(SpriteComponentComposer.Compose(off, "default", (Asset("T", Frame(["T"])), "default")).GetClip("default").Frames[0].Chars));
        var animated = Asset("Middle", first, TileAxis.Horizontal, frames: [first, second], duration: 0.1);
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(animated, "default", (start, "default")));
        var travel = Asset("Middle", first, TileAxis.Horizontal, frames: [first, second], cells: 1);
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(travel, "default", (start, "default")));
        var lit = Asset("Lit", Frame(["L"], light: new byte[,] { { 1 } }));
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(untimed, "default", (lit, "default")));
        var laterLit = Asset("LaterLit", first, frames: [first, Frame(["L"], light: new byte[,] { { 1 } })]);
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(untimed, "default", (laterLit, "default")));
    }

    [TestMethod]
    public void InvalidComponents_RejectMismatchedSizeSectionLayoutAndInvalidFrame()
    {
        var middle = Asset("Middle", Frame(["a"]), TileAxis.Horizontal);
        var tall = Asset("Tall", Frame(["x", "x"]));
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(middle, "default", (tall, "default")));
        var nested = Asset("Nested", Frame(["xx"]), sections: new SpriteSectionLayout(1, 0));
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(middle, "default", (nested, "default")));
        var invalid = Asset("Invalid", Frame(["x"]), defaultFrame: 1);
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(middle, "default", (invalid, "default")));
        var zero = new SpriteFrame { Chars = new char[1, 0], Fore = new char[1, 0], Back = new char[1, 0] };
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(middle, "default", (Asset("Empty", zero), "default")));
        Assert.ThrowsExactly<FormatException>(() => SpriteComponentComposer.Compose(middle, "missing", (tall, "default")));
    }

    private sealed class OverlayProvider(string section, IReadOnlyDictionary<string, string>? overrides = null) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider disk = new();
        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            if (overrides is not null && overrides.TryGetValue(relativePath, out var replacement)) return replacement;
            var content = await disk.TryReadTextAsync(relativePath);
            if (relativePath == "Assets/Worlds/Throwables/Throwables_objects.ini")
            {
                var original = content ?? throw new InvalidOperationException("Missing Throwables objects file.");
                return original.Replace("C = CeilingLight", "C = CeilingLight\nM = IndustrialColumn", StringComparison.Ordinal)
                    + "\n[IndustrialColumn]\n" + section;
            }
            if (relativePath == "Assets/Worlds/Throwables/Throwables_objects.txt")
            {
                var rows = (content ?? throw new InvalidOperationException("Missing Throwables objects grid.")).Split('\n');
                rows[12] = rows[12].Remove(52, 1).Insert(52, "M");
                return string.Join('\n', rows);
            }
            return content;
        }
    }

    private const string ColumnSection = "Asset = Column\nClip = industrial\nStartAsset = ColumnCapital\nStartClip = industrial\nEndAsset = ColumnBase\nEndClip = industrial\nSpan = 12\nKind = StaticObject\n";

    [TestMethod]
    [DataRow("industrial", "industrial")]
    [DataRow("ancient", "classical")]
    public async Task WorldComposition_Column_IsOneBodyWithAuthoredSilhouettes(string capitalStyle, string baseStyle)
    {
        var provider = new DiskAssetFileProvider();
        var section = ColumnSection.Replace("StartClip = industrial", $"StartClip = {capitalStyle}", StringComparison.Ordinal)
            .Replace("EndClip = industrial", $"EndClip = {baseStyle}", StringComparison.Ordinal);
        var world = await World2D.LoadAsync(new OverlayProvider(section), "Throwables");
        var body = Assert.ContainsSingle(world.Objects.Where(item => item.Position.Equals(new Vector2D(52, 12))));
        Assert.IsInstanceOfType<StaticObject2D>(body);
        Assert.AreEqual("Column", body.Sprite.Name);
        Assert.AreEqual("IndustrialStone", body.MaterialName);
        Assert.AreEqual(new Vector2D(3, 12), body.Size);
        var loader = new SpriteLoader(provider);
        var capitalAsset = await loader.LoadAsync("ColumnCapital", [capitalStyle], "Throwables");
        var shaftAsset = await loader.LoadAsync("Column", ["industrial"], "Throwables");
        var pedestalAsset = await loader.LoadAsync("ColumnBase", [baseStyle], "Throwables");
        var capital = capitalAsset.GetClip(capitalStyle).Frames[0];
        var shaft = shaftAsset.GetClip("industrial").Frames[0];
        var pedestal = pedestalAsset.GetClip(baseStyle).Frames[0];
        for (var y = 0; y < body.Frame.Height; y++)
        {
            var sourceAsset = y < capital.Height ? capitalAsset : y >= body.Frame.Height - pedestal.Height ? pedestalAsset : shaftAsset;
            var source = y < capital.Height ? capital : y >= body.Frame.Height - pedestal.Height ? pedestal : shaft;
            var sourceY = y < capital.Height ? y : y >= body.Frame.Height - pedestal.Height ? y - (body.Frame.Height - pedestal.Height) : (y - capital.Height) % shaft.Height;
            for (var x = 0; x < body.Frame.Width; x++)
            {
                var expected = source.Chars[sourceY, x];
                var actual = body.Frame.Chars[y, x];
                if (expected == sourceAsset.EmptyChar) Assert.AreEqual(body.Sprite.EmptyChar, actual);
                else if (expected == sourceAsset.MaterialChar) Assert.AreEqual(body.Sprite.MaterialChar, actual);
                else Assert.AreEqual(expected, actual);
            }
        }
    }

    [TestMethod]
    public async Task WorldComposition_PlacementMaterialOverridesMiddleClipMaterial()
    {
        var world = await World2D.LoadAsync(new OverlayProvider(ColumnSection + "Material = Wood\n"), "Throwables");
        var column = Assert.ContainsSingle(world.Objects.Where(item => item.Position.Equals(new Vector2D(52, 12))));
        Assert.AreEqual("IndustrialStone", column.Clip.DefaultMaterial);
        Assert.AreEqual("Wood", column.MaterialName);
    }

    [TestMethod]
    public async Task WorldComposition_UsesIndependentDefaultClipsAndWorldAssetOverride()
    {
        var files = new Dictionary<string, string>
        {
            ["Assets/Global/Sprites/ComponentMid/ComponentMid_settings.ini"] = "[Layout]\nTileAxis = Vertical\n[Physics]\nDefaultMaterial = Wood\n",
            ["Assets/Global/Sprites/ComponentMid/ComponentMid_default_characters.txt"] = "m",
            ["Assets/Global/Sprites/ComponentEnd/ComponentEnd_settings.ini"] = "[Layout]\nEmptyChar = .\n",
            ["Assets/Global/Sprites/ComponentEnd/ComponentEnd_default_characters.txt"] = "G",
            ["Assets/Worlds/Throwables/Sprites/ComponentEnd/ComponentEnd_settings.ini"] = "[Layout]\nEmptyChar = .\n",
            ["Assets/Worlds/Throwables/Sprites/ComponentEnd/ComponentEnd_default_characters.txt"] = "W",
        };
        var section = "Asset = ComponentMid\nStartAsset = ComponentEnd\nEndAsset = ComponentEnd\nSpan = 5\nKind = StaticObject\n";
        var world = await World2D.LoadAsync(new OverlayProvider(section, files), "Throwables");
        var body = Assert.ContainsSingle(world.Objects.Where(item => item.Position.Equals(new Vector2D(52, 12))));
        Assert.AreEqual("default", body.Clip.Name);
        Assert.AreEqual("WmmmW", Column(body.Frame.Chars));
        Assert.AreEqual("Wood", body.MaterialName);
    }

    [TestMethod]
    public async Task WorldSectionedAnimation_InvalidLaterFrameFailsAtLoad()
    {
        var files = new Dictionary<string, string>
        {
            ["Assets/Global/Sprites/SectionTest/SectionTest_settings.ini"] = "[Layout]\nTileAxis = Vertical\nStartLength = 1\nEndLength = 1\n[Light]\nStartLength = 1\nEndLength = 1\n[Animation]\nFrameDurationSeconds = 0.1\n[Physics]\nDefaultMaterial = Wood\n",
            ["Assets/Global/Sprites/SectionTest/SectionTest_default_characters.txt"] = "A\nx\nZ\n//end\nB\ny\ny\ny\nC",
            ["Assets/Global/Sprites/SectionTest/SectionTest_default_light.txt"] = "1\n2\n3\n//end\n1\n2\n3",
        };
        var section = "Asset = SectionTest\nSpan = 3\nKind = StaticObject\n";
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new OverlayProvider(section, files), "Throwables"));
        Assert.Contains("IndustrialColumn", error.Message);
        Assert.Contains("default", error.Message);
    }

    [TestMethod]
    [DataRow("Asset = Column\nClip = industrial\nStartClip = industrial\nKind = StaticObject\n", "StartAsset")]
    [DataRow("Material = Wood\nStartAsset = ColumnCapital\nKind = StaticObject\n", "Asset")]
    [DataRow("Asset = Column\nStartAsset = \nKind = StaticObject\n", "StartAsset")]
    [DataRow("Asset = Column\nStartAsset = ColumnCapital\nKind = Gate\n", "StaticObject")]
    [DataRow("Asset = Column\nStartAsset = ColumnCapital\nClipWhenOn = on\nKind = StaticObject\n", "ClipWhenOn")]
    [DataRow("Asset = Column\nStartAsset = ColumnCapital\nEffectClip = effect\nKind = StaticObject\n", "EffectClip")]
    public async Task WorldComposition_InvalidKeysAreRejected(string section, string expected)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new OverlayProvider(section), "Throwables"));
        Assert.Contains("IndustrialColumn", error.Message);
        Assert.Contains(expected, error.Message);
    }

    [TestMethod]
    public async Task WorldComposition_TooShortSpanFailsBeforeSpawnWithClipAndSection()
    {
        var section = ColumnSection.Replace("Span = 12", "Span = 4");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new OverlayProvider(section), "Throwables"));
        Assert.Contains("IndustrialColumn", error.Message);
        Assert.Contains("industrial", error.Message);
        Assert.Contains("span", error.Message.ToLowerInvariant());
    }
}
