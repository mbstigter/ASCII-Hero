using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class ScorpionSpriteTests
{
    [TestMethod]
    public async Task Scorpion_WalksAndCollapses()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(
            "Scorpion", ["move_idle", "move_left", "move_right", "died"], worldName: null);
        var idle = sprite.GetClip("move_idle");
        Assert.HasCount(2, idle.Frames);
        Assert.AreEqual(1.0, idle.FrameDurationSeconds);

        foreach (var name in new[] { "move_left", "move_right" })
        {
            var walking = sprite.GetClip(name);
            Assert.HasCount(4, walking.Frames);
            Assert.AreEqual(AnimationMode.Loop, walking.AnimationMode);
            Assert.AreEqual(0.5, walking.CellsPerFrame);
            for (var index = 0; index < walking.Frames.Count; index++)
            {
                var current = walking.Frames[index];
                var next = walking.Frames[(index + 1) % walking.Frames.Count];
                Assert.IsTrue(current.Chars[1, 1] != next.Chars[1, 1]
                    || current.Chars[1, 2] != next.Chars[1, 2], $"{name} feet should move at each step.");
            }
        }

        var died = sprite.GetClip("died");
        Assert.HasCount(3, died.Frames);
        Assert.AreEqual(AnimationMode.Once, died.AnimationMode);
        Assert.AreEqual(0.2, died.FrameDurationSeconds);
        Assert.AreEqual(0, died.DefaultFrame);
        Assert.AreEqual('¸', died.Frames[^1].Chars[1, 1]);
    }
}
