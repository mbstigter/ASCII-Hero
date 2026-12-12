using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class InterfaceBackdropTests
{
    [TestMethod]
    public void AddBackdrop_UsesScreenPixelsAndOmitsZeroStrength()
    {
        var backdrop = new LightingFrame();
        UIRenderer.AddBackdrop(backdrop, 2, 3, 5, 4, 0, 8, 16);
        Assert.IsEmpty(backdrop.Rectangles);
        UIRenderer.AddBackdrop(backdrop, 2, 3, 5, 4, 60, 8, 16);
        Assert.AreEqual(new LightingRectangle(16, 48, 40, 64, 60), Assert.ContainsSingle(backdrop.Rectangles));
    }

    [TestMethod]
    public void Message_BackdropOnlyAppearsWithSettledBox()
    {
        var renderer = new EndScreenRenderer();
        var backdrop = new LightingFrame();
        var glyphs = new List<Glyph>();
        renderer.AddMessage(glyphs, "Exit Game?", "dark", "normal", "light", null, 0,
            80, 25, 8, 16, backdrop, 60);
        Assert.IsEmpty(backdrop.Rectangles);

        glyphs.Clear();
        renderer.AddMessage(glyphs, "Exit Game?", "dark", "normal", "light", null, 1,
            80, 25, 8, 16, backdrop, 60);
        Assert.AreEqual(new LightingRectangle(264, 176, 112, 48, 60), Assert.ContainsSingle(backdrop.Rectangles));
        Assert.IsTrue(glyphs.All(glyph => glyph.BackColor is null));
        Assert.AreEqual(" Exit Game? ", new string([.. glyphs.TakeLast(12).Select(glyph => glyph.Character)]));
    }

    [TestMethod]
    [DataRow("gold", 0)]
    [DataRow("gold", 1)]
    [DataRow("gold", 2)]
    [DataRow("gold", 3)]
    [DataRow("silver", 0)]
    [DataRow("silver", 1)]
    [DataRow("silver", 2)]
    [DataRow("silver", 3)]
    [DataRow("bronze", 0)]
    [DataRow("bronze", 1)]
    [DataRow("bronze", 2)]
    [DataRow("bronze", 3)]
    public async Task Message_CompletionMedalHasSplitRibbonSpacingAndNearlyOpaqueBackdrop(string clipName, int frameIndex)
    {
        var provider = new DiskAssetFileProvider();
        var sprite = await new SpriteLoader(provider).LoadAsync(
            "CompletionMedal", ["bronze", "silver", "gold"], worldName: null);
        var clip = sprite.GetClip(clipName);
        Assert.HasCount(4, clip.Frames);

        var palette = await ColorPalette.LoadAsync(provider, worldName: null);
        var renderer = new EndScreenRenderer();
        var backdrop = new LightingFrame();
        var glyphs = new List<Glyph>();
        renderer.AddMessage(glyphs, ["World Complete!"], "dark", "normal", "light", null, 1,
            80, 25, 8, 16, backdrop, backdropDarkness: 25,
            medalSprite: sprite, medalFrame: clip.Frames[frameIndex], medalPalette: palette);

        // Box: 19x11 cells at (30, 7); text on row 8; 8x6 medal at (36, 10); row 16 blank; border on row 17.
        Glyph At(int col, int row) => glyphs.Single(glyph => glyph.PixelX == col * 8 && glyph.PixelY == row * 16);
        foreach (var row in new[] { 10, 11 })
        {
            Assert.AreEqual(row == 10 ? '▌' : '▐', At(39, row).Character);
            Assert.AreEqual(palette.TryGetColor('Q'), At(39, row).ForeColor);
            Assert.AreEqual(row == 10 ? '▐' : '▌', At(40, row).Character);
            Assert.AreEqual(palette.TryGetColor('P'), At(40, row).ForeColor);
        }
        foreach (var row in new[] { 12, 15 })
        {
            Assert.AreEqual('█', At(39, row).Character);
            Assert.AreEqual('█', At(40, row).Character);
        }
        foreach (var row in new[] { 13, 14 })
        {
            var face = glyphs.Where(glyph => glyph.PixelY == row * 16 && glyph.Character == '█').ToArray();
            Assert.HasCount(8 - 2 * frameIndex, face);
            Assert.AreEqual((36 + frameIndex) * 8, face.Min(glyph => glyph.PixelX));
            Assert.AreEqual((43 - frameIndex) * 8, face.Max(glyph => glyph.PixelX));
            Assert.IsTrue(face.All(glyph => glyph.ForeColor is not null));
        }
        Assert.IsFalse(glyphs.Any(glyph => char.IsDigit(glyph.Character)));
        Assert.AreEqual('─', At(38, 17).Character);
        Assert.IsTrue(glyphs.Where(glyph => glyph.PixelY == 16 * 16).All(glyph => glyph.Character == '│'));

        CollectionAssert.AreEqual(
            new[]
            {
                new LightingRectangle(30 * 8, 7 * 16, 19 * 8, 11 * 16, 25),
                new LightingRectangle(31 * 8, 8 * 16, 17 * 8, 9 * 16, 80),
            },
            backdrop.Rectangles.ToArray());
    }

    [TestMethod]
    [DataRow("gold")]
    [DataRow("silver")]
    [DataRow("bronze")]
    public async Task CompletionMedal_AnimatesFromFaceOnToEdgeOnAndBack(string clipName)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(
            "CompletionMedal", ["bronze", "silver", "gold"], worldName: null);
        var clip = sprite.GetClip(clipName);
        Assert.HasCount(4, clip.Frames);
        Assert.AreEqual(AnimationMode.PingPong, clip.AnimationMode);
        Assert.AreEqual(0.15, clip.FrameDurationSeconds);
        Assert.AreEqual(0, clip.DefaultFrame);
        Assert.IsFalse(clip.Reverse);
        foreach (var frame in clip.Frames)
        {
            Assert.AreEqual(8, frame.Width);
            Assert.AreEqual(6, frame.Height);
        }

        var frameDuration = clip.FrameDurationSeconds
            ?? throw new AssertFailedException("Medals must declare animation timing.");
        var animator = new FrameAnimator();
        animator.Start(clip.DefaultFrame, clip.Frames.Count, clip.AnimationMode, clip.Reverse);
        foreach (var expectedFrame in new[] { 1, 2, 3, 2, 1, 0, 1 })
        {
            animator.AddProgress(frameDuration);
            Assert.IsTrue(animator.TryStep(frameDuration, clip.Frames.Count, clip.AnimationMode));
            Assert.AreEqual(expectedFrame, animator.FrameIndex);
        }
    }
}
