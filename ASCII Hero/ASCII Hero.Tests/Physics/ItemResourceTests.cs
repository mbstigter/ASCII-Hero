using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class ItemResourceTests
{
    private sealed class SettingsOverrideProvider(string asset, string settings) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var original = await _disk.TryReadTextAsync(relativePath);
            return original is not null && relativePath.EndsWith($"{asset}_settings.ini", StringComparison.Ordinal)
                ? settings
                : original;
        }
    }

    [TestMethod]
    public void Resources_ConsumeDiscreteAndFractionalAmountsIndependently()
    {
        var first = new ItemResource(3);
        var second = new ItemResource(3);
        Assert.AreEqual(1, first.Consume(1), 1e-9);
        Assert.AreEqual(0.25, first.Consume(0.25), 1e-9);
        Assert.AreEqual(1.75, first.Remaining, 1e-9);
        Assert.AreEqual(3, second.Remaining, 1e-9);
        Assert.AreEqual(1.75, first.Consume(5), 1e-9);
        Assert.AreEqual(0, first.Remaining, 1e-9);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => first.Consume(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => first.Consume(double.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ItemResource(0));
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("-1")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("invalid")]
    public void ResourceAndThrust_RejectInvalidNumbers(string value)
    {
        Assert.ThrowsExactly<FormatException>(() => ResourceDefinition.Parse(IniDocument.Parse($"[Resource]\nCapacity = {value}"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ThrustDefinition.Parse(IniDocument.Parse($"[Thrust]\nAcceleration = {value}\nConsumptionPerSecond = 1"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ThrustDefinition.Parse(IniDocument.Parse($"[Thrust]\nAcceleration = 1\nConsumptionPerSecond = {value}"), "Test"));
    }

    [TestMethod]
    public void ResourceDisplay_RequiresRecognizedMode()
    {
        var settings = IniDocument.Parse("[Resource]\nCapacity = 8\nDisplay = Amount");
        Assert.AreEqual(ResourceDisplay.Amount, ResourceDefinition.Parse(settings, "Test")!.Display);
        Assert.ThrowsExactly<FormatException>(() => ResourceDefinition.Parse(IniDocument.Parse("[Resource]\nCapacity = 1\nDisplay = unknown"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ResourceDefinition.Parse(IniDocument.Parse("[Resource]\nCapacity = 1\nDisplay = 1"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ResourceDefinition.Parse(IniDocument.Parse("[Resource]"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ThrustDefinition.Parse(IniDocument.Parse("[Thrust]"), "Test"));
    }

    [TestMethod]
    public async Task SpawnedItems_OwnIndependentResourceState()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheMountains");
        var first = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.HealthPack);
        var second = new Collectable2D();
        second.Spawn(first.Sprite, first.Clip.Name, 0, first.Position, CollectableType.HealthPack);

        first.Resource!.Consume(0.25);
        Assert.AreEqual(0.75, first.Resource.Remaining, 1e-9);
        Assert.AreEqual(1, second.Resource!.Remaining, 1e-9);
    }

    [TestMethod]
    public async Task ThrustWithoutEquipmentAndResource_IsRejected()
    {
        var provider = new SettingsOverrideProvider("HealthPack", "[Thrust]\nAcceleration = 55\nConsumptionPerSecond = 0.5");
        await Assert.ThrowsExactlyAsync<FormatException>(() => new SpriteLoader(provider).LoadAsync("HealthPack", ["default"], null));
    }

    [TestMethod]
    public async Task HealthPack_WithSmallerResource_HealsThatAmountAndIsConsumedWhole()
    {
        var provider = new SettingsOverrideProvider("HealthPack", "[Layout]\nEmptyChar = ' '\n[Resource]\nCapacity = 0.25\nEmptyClip = empty");
        var world = await World2D.LoadAsync(provider, "TheMountains");
        var pack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.HealthPack);
        var gear = world.Player.FindGear("HealthPack")!;
        gear.Add(pack);
        world.Player.SelectedGear = gear;
        world.Player.Health = 0.3;

        Assert.IsTrue(InteractionHandler.TryUseHealthPack(world));
        Assert.AreEqual(0.55, world.Player.Health, 1e-9);
        Assert.AreEqual(0, pack.Resource!.Remaining, 1e-9);
        Assert.AreEqual(0, gear.Count);
    }
}
