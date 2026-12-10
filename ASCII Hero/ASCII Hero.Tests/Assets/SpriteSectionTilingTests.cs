using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class SpriteSectionTilingTests
{
    private static SpriteFrame Frame(string characters, string foreground, string background, byte[,]? light = null)
    {
        static char[,] Grid(string text)
        {
            var grid = new char[1, text.Length];
            for (var i = 0; i < text.Length; i++) grid[0, i] = text[i];
            return grid;
        }
        return new SpriteFrame { Chars = Grid(characters), Fore = Grid(foreground), Back = Grid(background), Light = light };
    }

    private static string Row(char[,] grid) => new(Enumerable.Range(0, grid.GetLength(1)).Select(x => grid[0, x]).ToArray());

    [TestMethod]
    public void HorizontalSections_RepeatMiddleAndPreserveBothEndsAndColors()
    {
        var frame = Frame("[abc]", "12345", "ABCDE");
        var result = SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 9, new(1, 1));
        Assert.AreEqual("[abcabca]", Row(result.Chars));
        Assert.AreEqual("123423425", Row(result.Fore));
        Assert.AreEqual("ABCDBCDBE", Row(result.Back));
    }

    [TestMethod]
    public void VerticalSections_PreserveEndsAndRepeatPartialMiddle()
    {
        var frame = new SpriteFrame
        {
            Chars = new char[,] { { 'T' }, { 'a' }, { 'b' }, { 'B' } },
            Fore = new char[,] { { '1' }, { '2' }, { '3' }, { '4' } },
            Back = new char[,] { { 'A' }, { 'B' }, { 'C' }, { 'D' } },
        };
        var result = SpriteFrameTiler.Tile(frame, TileAxis.Vertical, 7, new(1, 1));
        Assert.AreEqual("TababaB", new string(Enumerable.Range(0, 7).Select(y => result.Chars[y, 0]).ToArray()));
        Assert.AreEqual("1232324", new string(Enumerable.Range(0, 7).Select(y => result.Fore[y, 0]).ToArray()));
    }

    [TestMethod]
    public void SingleEndAndNoSpan_KeepNaturalLengthAndAllowShortMiddle()
    {
        var frame = Frame("[abc", "1234", "ABCD");
        Assert.AreSame(frame, SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 0, new(1, 0)));
        Assert.AreEqual("[a", Row(SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 2, new(1, 0)).Chars));
        Assert.AreEqual("ab]", Row(SpriteFrameTiler.Tile(Frame("abc]", "1234", "ABCD"), TileAxis.Horizontal, 3, new(0, 1)).Chars));
    }

    [TestMethod]
    public void SectionedMask_UsesOwnFixedLengthsAndPreservesOverhang()
    {
        var frame = Frame("[abc]", "12345", "ABCDE", new byte[,] { { 1, 2, 3, 4, 5, 6, 7, 8, 9 } });
        var tiled = SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 8, new(1, 1, 3, 3), lightOffsetX: -2);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5, 6, 4, 5, 6, 7, 8, 9 },
            Enumerable.Range(0, 12).Select(x => tiled.Light![0, x]).ToArray());
        var derived = SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 8, new(1, 1), lightOffsetX: -2);
        CollectionAssert.AreEqual(Enumerable.Range(0, 12).Select(x => tiled.Light![0, x]).ToArray(),
            Enumerable.Range(0, 12).Select(x => derived.Light![0, x]).ToArray());
    }

    [TestMethod]
    public void VerticalMask_UsesOffsetAndPreservesBothEnds()
    {
        var frame = new SpriteFrame
        {
            Chars = new char[,] { { 'T' }, { 'm' }, { 'B' } },
            Fore = new char[,] { { '1' }, { '2' }, { '3' } },
            Back = new char[,] { { 'A' }, { 'B' }, { 'C' } },
            Light = new byte[,] { { 1 }, { 2 }, { 3 }, { 4 }, { 5 } },
        };
        var result = SpriteFrameTiler.Tile(frame, TileAxis.Vertical, 5, new(1, 1), lightOffsetY: -1);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 3, 3, 4, 5 },
            Enumerable.Range(0, 7).Select(y => result.Light![y, 0]).ToArray());
    }

    [TestMethod]
    public void OrdinaryTiling_LeavesLightUnchanged()
    {
        var light = new byte[,] { { 1, 2, 3 } };
        var result = SpriteFrameTiler.Tile(Frame("ab", "12", "AB", light), TileAxis.Horizontal, 5);
        Assert.AreEqual("ababa", Row(result.Chars));
        Assert.AreSame(light, result.Light);
    }

    [TestMethod]
    public void InvalidArtOrMaskSections_AreRejected()
    {
        var frame = Frame("[abc]", "12345", "ABCDE", new byte[,] { { 1, 2, 3, 4, 5, 6, 7, 8, 9 } });
        Assert.ThrowsExactly<FormatException>(() => SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 2, new(1, 1), lightOffsetX: -2));
        Assert.ThrowsExactly<FormatException>(() => SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 0, new(3, 2)));
        Assert.ThrowsExactly<FormatException>(() => SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 0, new(1, 1, 4, 5)));
        Assert.ThrowsExactly<FormatException>(() => SpriteFrameTiler.Tile(frame, TileAxis.Horizontal, 2, new(1, 0, 4, 4)));
    }

    [TestMethod]
    public void AnimationAndClipSwitch_PreserveSpanAndUpdateCollisionShape()
    {
        var first = new SpriteClip
        {
            Name = "first", TileAxis = TileAxis.Horizontal, SectionLayout = new(1, 1),
            Frames = [Frame("[a]", "123", "ABC"), Frame("{b}", "456", "DEF")], FrameDurationSeconds = 0.1,
        };
        var second = new SpriteClip
        {
            Name = "second", TileAxis = TileAxis.Horizontal, SectionLayout = new(1, 1),
            Frames = [Frame("< >", "7 9", "G I")],
        };
        var sprite = new SpriteAsset
        {
            Name = "Thing", EmptyChar = ' ', Clips = new Dictionary<string, SpriteClip> { ["first"] = first, ["second"] = second },
        };
        var body = new StaticObject2D();
        body.Spawn(sprite, "first", 0, new Vector2D(0, 0), span: 5);
        Assert.AreEqual("[aaa]", Row(body.Frame.Chars));
        Assert.AreEqual(new Vector2D(5, 1), body.Size);
        Assert.HasCount(1, body.LocalCollisionRects);
        Assert.IsTrue(body.AdvanceAnimation(0.1));
        Assert.AreEqual("{bbb}", Row(body.Frame.Chars));
        body.SetClip("second");
        Assert.AreEqual("<   >", Row(body.Frame.Chars));
        Assert.AreEqual(new Vector2D(5, 1), body.Size);
        Assert.HasCount(2, body.LocalCollisionRects);
    }

    private sealed class MemoryProvider(Dictionary<string, string> files) : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) => Task.FromResult(files.GetValueOrDefault(relativePath));
    }

    [TestMethod]
    public async Task Loader_ResolvesPerClipSectionsAndValidatesEachFrame()
    {
        var files = new Dictionary<string, string>
        {
            ["Assets/Global/Sprites/Thing/Thing_settings.ini"] = "[Layout]\nTileAxis = Horizontal\nStartLength = 1\nEndLength = 1\n[Layout.other]\nStartLength = 2\n",
            ["Assets/Global/Sprites/Thing/Thing_other_characters.txt"] = "[abc]",
        };
        var loader = new SpriteLoader(new MemoryProvider(files));
        var sprite = await loader.LoadAsync("Thing", ["other"], null);
        Assert.AreEqual(new SpriteSectionLayout(2, 1), sprite.GetClip("other").SectionLayout);
        files["Assets/Global/Sprites/Thing/Thing_other_characters.txt"] = "[abc]\n//end\n[]";
        await Assert.ThrowsExactlyAsync<FormatException>(() => loader.LoadAsync("Thing", ["other"], null));
    }

    [TestMethod]
    [DataRow("[Layout]\nTileAxis = Horizontal\nStartLength = -1")]
    [DataRow("[Layout]\nTileAxis = Horizontal\nEndLength = banana")]
    [DataRow("[Layout]\nStartLength = 1")]
    [DataRow("[Layout]\nTileAxis = 9\nStartLength = 1")]
    [DataRow("[Layout]\nTileAxis = Horizontal\n[Light]\nStartLength = 1")]
    public async Task Loader_RejectsInvalidSectionSettings(string settings)
    {
        var files = new Dictionary<string, string>
        {
            ["Assets/Global/Sprites/Thing/Thing_settings.ini"] = settings,
            ["Assets/Global/Sprites/Thing/Thing_default_characters.txt"] = "[abc]",
        };
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            new SpriteLoader(new MemoryProvider(files)).LoadAsync("Thing", ["default"], null));
        Assert.Contains("Thing", error.Message);
    }
}
