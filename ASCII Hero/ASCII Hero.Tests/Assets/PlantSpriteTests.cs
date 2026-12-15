using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class PlantSpriteTests
{
    [TestMethod]
    [DataRow("small")]
    [DataRow("medium")]
    public async Task Plants_RegularClipsAreStaticAndToxicClipsAnimate(string size)
    {
        var toxicName = size + "_toxic";
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Plant", [size, toxicName, "crumble"], worldName: null);
        var normal = sprite.GetClip(size);
        var toxic = sprite.GetClip(toxicName);
        Assert.IsNull(normal.FrameDurationSeconds);
        Assert.IsGreaterThan(1, toxic.Frames.Count);
        Assert.IsNotNull(toxic.FrameDurationSeconds);
        Assert.AreEqual(AnimationMode.PingPong, toxic.AnimationMode);
    }

    [TestMethod]
    public async Task Mountains_ToxicPlantsAnimateAndKeepTheirHazardAndSquashBehavior()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheMountains");
        var plants = world.Objects.OfType<StaticHazard2D>().Where(body => body.Sprite.Name == "Plant").ToArray();
        Assert.IsNotEmpty(plants);
        foreach (var plant in plants)
        {
            Assert.AreEqual("medium_toxic", plant.Clip.Name);
            Assert.AreEqual(0.2, plant.Damage);
            Assert.IsTrue(plant.IsKillable);
            Assert.AreEqual("crumble", plant.EffectClipName);
            Assert.IsTrue(plant.EffectPersists);
            Assert.IsNotNull(plant.Clip.FrameDurationSeconds);
            Assert.IsTrue(plant.AdvanceAnimation(plant.Clip.FrameDurationSeconds.Value));
            var crumble = plant.Sprite.GetClip("crumble");
            Assert.AreEqual(AnimationMode.Once, crumble.AnimationMode);
        }
    }
}
