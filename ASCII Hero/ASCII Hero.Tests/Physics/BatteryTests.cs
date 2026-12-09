using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class BatteryTests
{
    [TestMethod]
    [DataRow(100)]
    [DataRow(240)]
    public async Task IndustrialBattery_RefillsOnlyWhenFlashlightNeedsCharge(int chargeUsed)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        var battery = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(item => item.Sprite.Name == "Battery"));
        var flashlight = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(item => item.ContainerGearName == "Flashlight"));
        var platform = world.Objects.Single(body => body.Position.Equals(new Vector2D(86, 7)));
        var ancient = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var oil = Assert.ContainsSingle(ancient.Objects.OfType<Collectable2D>().Where(item => item.Sprite.Name == "LampOil"));
        Assert.AreEqual(new Vector2D(92, 6), battery.Position);
        Assert.AreEqual(oil.Position.X, battery.Position.X);
        Assert.AreEqual(oil.Bottom, battery.Bottom);
        Assert.AreEqual(platform.Top, battery.Bottom);
        Assert.AreEqual(CollectableType.Resource, battery.Type);
        Assert.AreEqual(MotionMode.Dynamic, battery.MotionMode);
        Assert.AreEqual("Battery", battery.SupplyType);
        Assert.AreEqual(240, battery.SupplyAmount);
        Assert.AreEqual('‼', battery.Frame.Chars[0, 0]);
        Assert.AreEqual('M', battery.Sprite.DefaultForeColor);
        Assert.AreEqual('Z', battery.Sprite.DefaultBackColor);
        var glyph = Assert.ContainsSingle(new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 }
            .BuildFrame(world, new Camera(), 124, 25).Where(g => g.Character == '‼' && g.PixelX == 92 && g.PixelY == 6));
        Assert.AreEqual(world.Palette.TryGetColor('M'), glyph.ForeColor);
        Assert.AreEqual(world.Palette.TryGetColor('Z'), glyph.BackColor);

        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, battery);
        Assert.IsFalse(world.IsQueuedForRemoval(battery));
        Assert.IsEmpty(world.DrainPendingSounds());
        InteractionHandler.OnCollected(world, world.Player, flashlight);
        world.ApplyPendingRemovals();
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, battery);
        Assert.IsFalse(world.IsQueuedForRemoval(battery));
        Assert.IsEmpty(world.DrainPendingSounds());

        flashlight.Resource!.Consume(chargeUsed);
        InteractionHandler.OnCollected(world, world.Player, battery);
        Assert.AreEqual(240, flashlight.Resource.Remaining);
        Assert.IsTrue(world.IsQueuedForRemoval(battery));
        Assert.AreEqual("Pickup", Assert.ContainsSingle(world.DrainPendingSounds()));
        world.ApplyPendingRemovals();
        Assert.DoesNotContain(battery, world.Objects);
    }
}
