using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class PowerUpSpriteTests
{
    [TestMethod]
    public async Task Invincibility_AlternatesBlueGlyphsOnTransparentBackground()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("PowerUp/Invincibility", ["default"], worldName: null);
        var clip = sprite.GetClip("default");

        Assert.HasCount(4, clip.Frames);
        Assert.AreEqual(AnimationMode.Loop, clip.AnimationMode);
        Assert.AreEqual(0.25, clip.FrameDurationSeconds);
        Assert.AreEqual(-5, sprite.LightOffsetX);
        Assert.AreEqual(-3, sprite.LightOffsetY);
        Assert.AreEqual(IniValueParser.NoFillColorCode, sprite.DefaultBackColor);
        var glyphs = new[] { '♦', '■', '♦', '■' };
        var colors = new[] { 'I', 'I', 'J', 'J' };
        for (var i = 0; i < glyphs.Length; i++)
        {
            var frame = clip.Frames[i];
            Assert.AreEqual(1, frame.Width);
            Assert.AreEqual(1, frame.Height);
            Assert.AreEqual(glyphs[i], frame.Chars[0, 0]);
            Assert.AreEqual(colors[i], frame.Fore[0, 0]);
            Assert.IsNotNull(frame.Light);
            Assert.AreEqual(7, frame.Light.GetLength(0));
            Assert.AreEqual(11, frame.Light.GetLength(1));
            Assert.AreEqual((byte)(i < 2 ? 9 : 10), frame.Light[3, 5]);
            for (var row = 0; row < 7; row++)
            {
                for (var col = 0; col < 11; col++)
                {
                    Assert.AreEqual(frame.Light[row, col], frame.Light[6 - row, col]);
                    Assert.AreEqual(frame.Light[row, col], frame.Light[row, 10 - col]);
                    Assert.AreEqual(clip.Frames[i < 2 ? 0 : 2].Light![row, col], frame.Light[row, col]);
                }
            }
        }
        Assert.AreNotEqual(clip.Frames[0].Light![1, 3], clip.Frames[2].Light![1, 3]);
    }

    [TestMethod]
    public async Task HighJump_CyclesCrimsonHighlightUpward()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("PowerUp/HighJump", ["default"], worldName: null);
        var clip = sprite.GetClip("default");
        Assert.HasCount(3, clip.Frames);
        Assert.AreEqual(AnimationMode.Loop, clip.AnimationMode);
        Assert.AreEqual(0.15, clip.FrameDurationSeconds);
        Assert.AreEqual(IniValueParser.NoFillColorCode, sprite.DefaultBackColor);
        for (var i = 0; i < clip.Frames.Count; i++)
        {
            var frame = clip.Frames[i];
            Assert.AreEqual(1, frame.Width);
            Assert.AreEqual(3, frame.Height);
            for (var row = 0; row < 3; row++)
            {
                Assert.AreEqual('^', frame.Chars[row, 0]);
                Assert.AreEqual(row == 2 - i ? 'L' : 'K', frame.Fore[row, 0]);
            }
        }
    }

    [TestMethod]
    public async Task SpeedBoost_CyclesCrimsonHighlightToTheRight()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("PowerUp/SpeedBoost", ["default"], worldName: null);
        var clip = sprite.GetClip("default");

        Assert.HasCount(3, clip.Frames);
        Assert.AreEqual(AnimationMode.Loop, clip.AnimationMode);
        Assert.AreEqual(0.15, clip.FrameDurationSeconds);
        Assert.AreEqual(IniValueParser.NoFillColorCode, sprite.DefaultBackColor);
        for (var i = 0; i < clip.Frames.Count; i++)
        {
            var frame = clip.Frames[i];
            Assert.AreEqual(3, frame.Width);
            Assert.AreEqual(1, frame.Height);
            for (var col = 0; col < 3; col++)
            {
                Assert.AreEqual('›', frame.Chars[0, col]);
                Assert.AreEqual(col == i ? 'L' : 'K', frame.Fore[0, col]);
            }
        }

        var pickup = new Collectable2D();
        pickup.Spawn(sprite, "default", 0, new Vector2D(0, 0));
        foreach (var index in new[] { 1, 2, 0 })
        {
            Assert.IsTrue(pickup.AdvanceAnimation(0.15));
            Assert.AreSame(clip.Frames[index], pickup.Frame);
        }
    }
}
