using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

/// <summary>
/// Loads every shipped world exactly as the game does, so any change that makes a real world
/// fail to load (e.g. stricter asset validation) is caught here.
/// </summary>
[TestClass]
public sealed class ShippedWorldsTests
{
    public static IEnumerable<object[]> WorldNames()
    {
        var lines = File.ReadAllLines(Path.Combine(DiskAssetFileProvider.WwwRoot, "Assets", "Global", "Worlds.ini"));
        var order = lines
            .Select(line => line.Split(';')[0].Trim())
            .First(line => line.StartsWith("Order", StringComparison.OrdinalIgnoreCase));
        return order[(order.IndexOf('=') + 1)..]
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => new object[] { name });
    }

    private static readonly string[] expected = ["Key", "Rock", "HealthPack", "Lantern", "JetPack"];
    private static readonly string[] expectedArray = ["icon", "icon", "icon", "icon", "icon"];
    private static readonly char[] expectedArray0 = ['^', ' ', '^'];
    private static readonly char[] expectedArray1 = [' ', '^', ' '];

    [TestMethod]
    [DynamicData(nameof(WorldNames))]
    public async Task ShippedWorld_Loads(string worldName)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);

        Assert.IsNotNull(world);
        foreach (var item in world.Objects.OfType<Collectable2D>())
        {
            var pickupSound = item.Type switch
            {
                CollectableType.Diamond => "DiamondPickup",
                CollectableType.Ring => "RingPickup",
                CollectableType.Resource => "Pickup",
                _ => null
            };
            if (pickupSound is not null)
            {
                Assert.AreEqual(pickupSound, item.CollectSoundName);
                Assert.IsTrue(world.Sounds.Definitions.Any(sound => sound.Name == pickupSound));
            }
        }

    }

    [TestMethod]
    public async Task AncientVerticalAnchors_BothDirectionsHaveMatchingArtworkAndWorldUsesDown()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(
            "AnchorVertical", ["ancient_down", "ancient_up"], worldName: null);
        var down = sprite.GetClip("ancient_down").Frames[0];
        var up = sprite.GetClip("ancient_up").Frames[0];
        Assert.AreEqual(3, down.Width);
        Assert.AreEqual(3, down.Height);
        Assert.AreEqual(down.Width, up.Width);
        Assert.AreEqual(down.Height, up.Height);
        for (var y = 0; y < down.Height; y++)
        {
            for (var x = 0; x < down.Width; x++)
            {
                Assert.AreEqual(down.Chars[y, x], up.Chars[y, x]);
                Assert.AreEqual(down.Fore[y, x], up.Fore[y, x]);
                Assert.AreEqual(down.Back[y, x], up.Back[y, x]);
            }
        }
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var anchors = world.Objects.Where(body => body.Sprite.Name == "AnchorVertical").ToList();
        Assert.IsNotEmpty(anchors);
        Assert.IsTrue(anchors.All(body => body.Clip.Name == "ancient_down"));
    }

    [TestMethod]
    public async Task Throwables_WallLightBulbsAlignWithSecondRockAndHealthPackAtStandingHeadHeight()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var lights = world.Objects.OfType<StaticObject2D>()
            .Where(body => body.Sprite.Name == "Lantern" && body.Clip.Name == "default_on")
            .OrderBy(body => body.Position.X).ToList();
        Assert.HasCount(2, lights);
        var secondRock = world.Objects.OfType<ThrowableObject2D>().OrderBy(body => body.Position.X).ElementAt(1);
        var healthPack = world.Objects.OfType<Collectable2D>().Single(body => body.ContainerGearName == "HealthPack");
        Assert.AreEqual(secondRock.Position.X, lights[0].Position.X);
        Assert.AreEqual(healthPack.Position.X + (healthPack.Size.X - 1) / 2, lights[1].Position.X);
        var floor = world.Objects.Single(body => body.MaterialName == "Concrete" && body.Size.X == world.WidthCells);
        foreach (var light in lights)
        {
            Assert.IsTrue(light.IsPassable);
            Assert.AreEqual(MotionMode.Static, light.MotionMode);
            Assert.AreEqual(floor.Position.Y - world.Player.Size.Y, light.Position.Y + 1);
            Assert.AreEqual('⊙', light.Frame.Chars[1, 0]);
            Assert.IsNotNull(light.Frame.Light);
        }
    }

    [TestMethod]
    public async Task ShippedPlayer_UsesExpectedGearIconsAndCoreSounds()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");

        CollectionAssert.AreEqual(expected, world.Player.Gear.Select(gear => gear.Name).ToArray());
        CollectionAssert.AreEqual(expectedArray, world.Player.Gear.Select(gear => gear.IconClipName).ToArray());
        Assert.IsTrue(world.Player.Gear.All(gear => gear.IconFrame is not null));
        var healthPackIcon = world.Player.Gear.Single(gear => gear.Name == "HealthPack").IconFrame!;
        Assert.AreEqual(2, healthPackIcon.Height);
        Assert.AreEqual('⁔', healthPackIcon.Chars[0, 1]);
        Assert.AreEqual('^', healthPackIcon.Fore[0, 1]);
        CollectionAssert.AreEqual(expectedArray0, Enumerable.Range(0, healthPackIcon.Width).Select(col => healthPackIcon.Fore[1, col]).ToArray());
        CollectionAssert.AreEqual(expectedArray1, Enumerable.Range(0, healthPackIcon.Width).Select(col => healthPackIcon.Back[1, col]).ToArray());
        Assert.AreEqual("PlayerHurt", world.Player.HurtSoundName);
        Assert.AreEqual("PlayerKill", world.Player.KillSoundName);
        var hurt = world.Sounds.Definitions.Single(sound => sound.Name == "PlayerHurt");
        var kill = world.Sounds.Definitions.Single(sound => sound.Name == "PlayerKill");
        Assert.AreNotEqual(hurt.DurationSeconds, kill.DurationSeconds);
    }
}
