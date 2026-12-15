using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class RingSpriteTests
{
    [TestMethod]
    public async Task Ring_SpinsAndHasOneShotPickupEffect()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Ring", ["default", "fade"], worldName: null);
        var clip = sprite.GetClip("default");
        var fade = sprite.GetClip("fade");
        Assert.HasCount(8, clip.Frames);
        Assert.AreEqual(0.15, clip.FrameDurationSeconds);
        Assert.AreEqual(AnimationMode.Loop, clip.AnimationMode);
        Assert.HasCount(3, fade.Frames);
        Assert.AreEqual(AnimationMode.Once, fade.AnimationMode);
        var ring = new Collectable2D();
        ring.Spawn(sprite, "default", 0, new Vector2D(0, 0));
        foreach (var index in new[] { 1, 2, 3, 4, 5, 6, 7, 0 })
        {
            Assert.IsTrue(ring.AdvanceAnimation(0.15));
            Assert.AreSame(clip.Frames[index], ring.Frame);
        }
    }

    [TestMethod]
    public async Task Mountains_RingsRemainCenteredAndUseThePickupEffect()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheMountains");
        var rings = world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Ring).ToArray();
        Assert.HasCount(10, rings);
        var centers = rings.Select(ring => (ring.Position.X + ring.Size.X / 2, ring.Position.Y)).ToHashSet();
        var expected = new HashSet<(double, double)>
        {
            (35.5, 4), (83.5, 4), (7.5, 10), (55.5, 10), (103.5, 10),
            (35.5, 20), (83.5, 20), (7.5, 30), (55.5, 30), (103.5, 30),
        };
        CollectionAssert.AreEquivalent(expected.ToArray(), centers.ToArray());
        foreach (var ring in rings)
        {
            Assert.AreEqual("fade", ring.EffectClipName);
            Assert.AreEqual("RingPickup", ring.CollectSoundName);
        }
    }
}
