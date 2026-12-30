using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class TheForestWorldTests
{
    [TestMethod]
    public async Task Forest_HasEarthFloorAndGroundedGrovesOfEveryGreenTree()
    {
        var provider = new DiskAssetFileProvider();
        Assert.Contains("TheForest", await WorldCatalog.LoadWorldNamesAsync(provider));
        var summary = await WorldCatalog.LoadAsync(provider, "TheForest");
        Assert.AreEqual("The Forest", summary.Title);
        Assert.HasCount(1, summary.ThumbnailFrames);

        var world = await World2D.LoadAsync(provider, "TheForest");
        Assert.AreEqual(240, world.WidthCells);
        Assert.AreEqual(25, world.HeightCells);
        var floor = Assert.ContainsSingle(world.Objects.OfType<StaticObject2D>().Where(body => body.MaterialName == "Earth"));
        Assert.AreEqual("Earth", floor.MaterialName);
        Assert.AreEqual(new Vector2D(0, 21), floor.Position);
        Assert.AreEqual(new Vector2D(240, 4), floor.Size);
        Assert.IsFalse(floor.IsPassable);
        Assert.AreEqual(floor.Position.Y, world.Player.Bottom);
        var collectables = world.Objects.OfType<Collectable2D>().ToArray();
        var finish = Assert.ContainsSingle(collectables.Where(item => item.Type == CollectableType.WorldEnd));
        Assert.AreEqual(floor.Position.Y, finish.Bottom);
        var speed = Assert.ContainsSingle(collectables.Where(item => item.Type == CollectableType.SpeedBoost));
        var invincibility = Assert.ContainsSingle(collectables.Where(item => item.Type == CollectableType.Invincibility));
        var highJump = Assert.ContainsSingle(collectables.Where(item => item.Type == CollectableType.HighJump));
        var pipe = Assert.ContainsSingle(world.Objects.Where(body => body.Sprite?.Name == "Pipe"));
        Assert.AreEqual(pipe.Right + 2, highJump.Position.X);
        Assert.AreEqual(floor.Position.Y, highJump.Bottom);
        Assert.AreEqual(2, world.Player.PhysicalBounds.Left);
        Assert.AreEqual(12, speed.Position.X);
        Assert.IsGreaterThanOrEqualTo(4, speed.Position.X - world.Player.PhysicalBounds.Right);
        Assert.AreEqual(floor.Position.Y - 1, speed.Bottom);
        Assert.AreEqual(floor.Position.Y - 1, invincibility.Bottom);
        Assert.AreEqual(122, invincibility.Position.X);
        Assert.AreEqual(new LightColor(46, 139, 192), invincibility.LightColor);

        var trees = world.Decorations.OrderBy(tree => tree.Position.X).ToArray();
        Assert.HasCount(24, trees);
        Assert.IsTrue(trees.All(tree => tree is BackgroundDecoration2D && tree.Sprite.Name == "Tree"));
        var expectedCanopies = new Dictionary<string, int>
        {
            ["small_green"] = 4, ["medium_green"] = 5, ["large_green"] = 6, ["round_green"] = 7,
        };
        var combinations = new HashSet<(string Clip, int TrunkHeight)>();
        var groups = new List<int>();
        var groupSize = 0;
        for (var index = 0; index < trees.Length; index++)
        {
            var tree = trees[index];
            Assert.AreEqual(floor.Position.Y, tree.Bottom);
            Assert.IsGreaterThanOrEqualTo(0, tree.Position.X);
            Assert.IsLessThanOrEqualTo(240, tree.Right);
            Assert.IsTrue(expectedCanopies.TryGetValue(tree.Clip.Name, out var canopyHeight));
            var trunkHeight = tree.Frame.Height - canopyHeight;
            Assert.IsTrue(trunkHeight is 2 or 3);
            combinations.Add((tree.Clip.Name, trunkHeight));
            if (index > 0 && tree.Position.X - trees[index - 1].Right >= 10)
            {
                groups.Add(groupSize);
                groupSize = 0;
            }
            groupSize++;
        }
        groups.Add(groupSize);
        Assert.HasCount(4, groups);
        Assert.IsTrue(groups.All(count => count is >= 5 and <= 9));
        foreach (var clip in expectedCanopies.Keys)
        {
            Assert.Contains((clip, 2), combinations);
            Assert.Contains((clip, 3), combinations);
        }
    }

    [TestMethod]
    public async Task InvincibilityPickup_EmitsBlueLightUntilRemoved()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var pickup = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>()
            .Where(item => item.Type == CollectableType.Invincibility));
        world.Objects.Clear();
        world.Objects.Add(pickup);
        pickup.Position = new Vector2D(10, 10);

        for (var index = 0; index < 4; index++)
        {
            var lights = LightingRenderer.BuildFrame(world, new Camera(), 30, 20, 1, 1).Lights;
            Assert.IsNotEmpty(lights);
            Assert.IsTrue(lights.All(light => light.Color == new LightColor(46, 139, 192)));
            pickup.AdvanceAnimation(0.25);
        }

        world.Objects.Remove(pickup);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, new Camera(), 30, 20, 1, 1).Lights);
    }

    [TestMethod]
    public async Task Forest_UsesTheSameTimeOfDayParallaxAsParallaxWorld()
    {
        var provider = new DiskAssetFileProvider();
        var forest = await World2D.LoadAsync(provider, "TheForest");
        var original = await World2D.LoadAsync(provider, "Parallax");
        Assert.HasCount(4, forest.ParallaxVariants);
        foreach (var expected in original.ParallaxVariants)
        {
            var actual = forest.ParallaxVariants.Single(layer => layer.Clip == expected.Clip);
            Assert.AreEqual(expected.Width, actual.Width);
            Assert.AreEqual(expected.Height, actual.Height);
            Assert.AreEqual(expected.Speed, actual.Speed);
            Assert.AreEqual(expected.Drift, actual.Drift);
            Assert.AreEqual(expected.FrameDurationSeconds, actual.FrameDurationSeconds);
            Assert.HasCount(expected.Frames.Count, actual.Frames);
        }
    }
}
