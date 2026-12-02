using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class ItemResourceTests
{
    private sealed class SettingsOverrideProvider(string asset, string settings, bool removeHealthUseSound = false, string? healthGearName = null) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var original = await _disk.TryReadTextAsync(relativePath);
            if (original is null)
                return null;
            if (relativePath.EndsWith($"{asset}_settings.ini", StringComparison.Ordinal))
                return settings;
            if (healthGearName is not null && relativePath.EndsWith("Global/Settings.ini", StringComparison.Ordinal))
                return original.Replace("HealthPack = HealthPack", $"{healthGearName} = HealthPack");
            if (relativePath.EndsWith("TheMountains_objects.ini", StringComparison.Ordinal))
            {
                if (removeHealthUseSound)
                    original = original.Replace("UseSound = HealthUse", "");
                if (healthGearName is not null)
                    original = original.Replace("Gear = HealthPack", $"Gear = {healthGearName}");
            }
            return original;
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
        Assert.ThrowsExactly<FormatException>(() => ThrustDefinition.Parse(IniDocument.Parse($"[Capability.Thrust]\nAcceleration = {value}\nConsumptionPerSecond = 1"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ThrustDefinition.Parse(IniDocument.Parse($"[Capability.Thrust]\nAcceleration = 1\nConsumptionPerSecond = {value}"), "Test"));
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("-1")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("invalid")]
    public void Healing_RejectsInvalidRates(string value)
    {
        Assert.ThrowsExactly<FormatException>(() => HealingDefinition.Parse(
            IniDocument.Parse($"[Capability.Healing]\nHealthPerResource = {value}"), "Test"));
    }

    [TestMethod]
    public void Healing_RequiresRateAndIsAbsentWithoutSection()
    {
        Assert.IsNull(HealingDefinition.Parse(IniDocument.Parse(""), "Test"));
        Assert.ThrowsExactly<FormatException>(() => HealingDefinition.Parse(IniDocument.Parse("[Capability.Healing]"), "Test"));
        Assert.AreEqual(2.5, HealingDefinition.Parse(IniDocument.Parse("[Capability.Healing]\nHealthPerResource = 2.5"), "Test")!.HealthPerResource, 1e-9);
    }

    [TestMethod]
    public void Capabilities_UseNamedSectionsAndIgnoreUnusedSections()
    {
        var unused = IniDocument.Parse("[Healing]\nHealthPerResource = 1\n[Thrust]\nAcceleration = 50\nConsumptionPerSecond = 5");
        Assert.IsNull(HealingDefinition.Parse(unused, "Test"));
        Assert.IsNull(ThrustDefinition.Parse(unused, "Test"));
        var healing = IniDocument.Parse("[capability.healing]\nHealthPerResource = 2");
        var thrust = IniDocument.Parse("[capability.thrust]\nAcceleration = 50\nConsumptionPerSecond = 5");
        Assert.AreEqual(2, HealingDefinition.Parse(healing, "Test")!.HealthPerResource, 1e-9);
        Assert.AreEqual(50, ThrustDefinition.Parse(thrust, "Test")!.Acceleration, 1e-9);
    }

    [TestMethod]
    public void ResourceDisplay_RequiresRecognizedMode()
    {
        var settings = IniDocument.Parse("[Resource]\nCapacity = 8\nDisplay = Amount");
        Assert.AreEqual(ResourceDisplay.Amount, ResourceDefinition.Parse(settings, "Test")!.Display);
        Assert.ThrowsExactly<FormatException>(() => ResourceDefinition.Parse(IniDocument.Parse("[Resource]\nCapacity = 1\nDisplay = unknown"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ResourceDefinition.Parse(IniDocument.Parse("[Resource]\nCapacity = 1\nDisplay = 1"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ResourceDefinition.Parse(IniDocument.Parse("[Resource]"), "Test"));
        Assert.ThrowsExactly<FormatException>(() => ThrustDefinition.Parse(IniDocument.Parse("[Capability.Thrust]"), "Test"));
    }

    [TestMethod]
    public void ResourceType_UsesOnlyTheExplicitResourceTypeKey()
    {
        var settings = IniDocument.Parse("[Resource]\nCapacity = 1\nType = Other\nResourceType = Fuel\nEmptyClip = empty");
        Assert.AreEqual("Fuel", ResourceDefinition.Parse(settings, "Test")!.ResourceType);
        var oldKeyOnly = IniDocument.Parse("[Resource]\nCapacity = 1\nType = Fuel\nEmptyClip = empty");
        Assert.IsNull(ResourceDefinition.Parse(oldKeyOnly, "Test")!.ResourceType);
        Assert.ThrowsExactly<FormatException>(() => ResourceDefinition.Parse(
            IniDocument.Parse("[Resource]\nCapacity = 1\nResourceType = Fuel"), "Test"));
    }

    [TestMethod]
    public async Task RefillableHealthPack_RemainsCarriedWhenEmptyAndAcceptsMatchingSupply()
    {
        var provider = new SettingsOverrideProvider("HealthPack", "[Layout]\nEmptyChar = ' '\n[Resource]\nCapacity = 1\nResourceType = Fuel\nEmptyClip = empty\n[Capability.Healing]\nHealthPerResource = 1");
        var world = await World2D.LoadAsync(provider, "Throwables");
        var pack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        var supply = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Resource);
        var gear = world.Player.FindGear("HealthPack")!;
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.Player.SelectedGear = gear;
        world.Player.Health = 0;
        Assert.IsTrue(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(0, pack.Resource!.Remaining, 1e-9);
        Assert.AreEqual(1, gear.Count);
        Assert.DoesNotContain(pack, world.Objects);
        InteractionHandler.OnCollected(world, world.Player, supply);
        Assert.AreEqual(1, pack.Resource.Remaining, 1e-9);
        Assert.IsTrue(world.IsQueuedForRemoval(supply));
    }

    [TestMethod]
    public async Task SpawnedItems_OwnIndependentResourceState()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheMountains");
        var first = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        var second = new Collectable2D();
        second.Spawn(first.Sprite, first.Clip.Name, 0, first.Position, CollectableType.Container);
        second.ContainerGearName = "HealthPack";

        first.Resource!.Consume(0.25);
        Assert.AreEqual(0.75, first.Resource.Remaining, 1e-9);
        Assert.AreEqual(1, second.Resource!.Remaining, 1e-9);
    }

    [TestMethod]
    public async Task ThrustWithoutEquipmentAndResource_IsRejected()
    {
        var provider = new SettingsOverrideProvider("HealthPack", "[Capability.Thrust]\nAcceleration = 55\nConsumptionPerSecond = 0.5");
        await Assert.ThrowsExactlyAsync<FormatException>(() => new SpriteLoader(provider).LoadAsync("HealthPack", ["default"], null));
    }

    [TestMethod]
    public async Task HealingWithoutResource_IsRejected()
    {
        var provider = new SettingsOverrideProvider("HealthPack", "[Capability.Healing]\nHealthPerResource = 1");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => new SpriteLoader(provider).LoadAsync("HealthPack", ["default"], null));
        Assert.Contains("Healing", error.Message);
        Assert.Contains("Resource", error.Message);
    }

    [TestMethod]
    public async Task EmptyCarriedOverrideWithoutResource_IsRejected()
    {
        const string settings = "[Equipment]\nAllowedMovement = Walk\nInactiveClip = inactive\nEmptyCarriedClip = depleted";
        var provider = new SettingsOverrideProvider("JetPack", settings);
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => new SpriteLoader(provider).LoadAsync("JetPack", ["default"], null));
        Assert.Contains("EmptyCarriedClip", error.Message);
        Assert.Contains("Resource", error.Message);
    }

    [TestMethod]
    public async Task HealingAndThrustTogether_AreRejected()
    {
        const string settings = "[Equipment]\nAllowedMovement = Walk\nInactiveClip = inactive\n[Resource]\nCapacity = 1\n[Capability.Thrust]\nAcceleration = 55\nConsumptionPerSecond = 0.5\n[Capability.Healing]\nHealthPerResource = 1";
        var provider = new SettingsOverrideProvider("JetPack", settings);
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => new SpriteLoader(provider).LoadAsync("JetPack", ["default"], null));
        Assert.Contains("Healing", error.Message);
        Assert.Contains("Thrust", error.Message);
    }

    [TestMethod]
    public async Task CustomSlotHealing_UsesConfiguredRateAndCapsConsumptionAtRemainingResource()
    {
        var provider = new SettingsOverrideProvider("HealthPack", "[Layout]\nEmptyChar = ' '\n[Resource]\nCapacity = 0.5\nEmptyClip = empty\n[Capability.Healing]\nHealthPerResource = 2", healthGearName: "Medkit");
        var world = await World2D.LoadAsync(provider, "TheMountains");
        var pack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "Medkit");
        var gear = world.Player.FindGear("Medkit");
        Assert.IsNotNull(gear);
        Assert.IsNull(world.Player.FindGear("HealthPack"));
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.AreEqual(1, gear.Count);
        Assert.IsTrue(gear.TryPeek(out var stored));
        Assert.AreSame(pack, stored);
        Assert.DoesNotContain(pack, world.Objects);
        world.Player.SelectedGear = gear;
        world.Player.Health = 0.5;
        Assert.AreEqual(2, pack.Sprite.Healing!.HealthPerResource, 1e-9);

        Assert.IsTrue(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(1, world.Player.Health, 1e-9);
        Assert.AreEqual(0.25, pack.Resource!.Remaining, 1e-9);
        Assert.AreEqual(1, gear.Count);

        world.Player.Health = 0.1;
        Assert.IsTrue(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(0.6, world.Player.Health, 1e-9);
        Assert.AreEqual(0, pack.Resource.Remaining, 1e-9);
        Assert.AreEqual(0, gear.Count);
        Assert.Contains(pack, world.Objects);
    }

    [TestMethod]
    public async Task ContainerWithoutHealing_DoesNotHealOrConsumeResource()
    {
        var provider = new SettingsOverrideProvider("HealthPack", "[Layout]\nEmptyChar = ' '\n[Resource]\nCapacity = 1\nEmptyClip = empty", removeHealthUseSound: true);
        var world = await World2D.LoadAsync(provider, "TheMountains");
        var pack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        var gear = world.Player.FindGear("HealthPack")!;
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.Player.SelectedGear = gear;
        world.Player.Health = 0.5;
        world.DrainPendingSounds();
        Assert.IsNull(pack.Sprite.Healing);

        Assert.IsFalse(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(0.5, world.Player.Health, 1e-9);
        Assert.AreEqual(1, pack.Resource!.Remaining, 1e-9);
        Assert.AreEqual(1, gear.Count);
        Assert.DoesNotContain(pack, world.Objects);
        Assert.IsEmpty(world.DrainPendingSounds());
    }

    [TestMethod]
    public async Task HealthPack_WithSmallerResource_HealsThatAmountAndIsConsumedWhole()
    {
        var provider = new SettingsOverrideProvider("HealthPack", "[Layout]\nEmptyChar = ' '\n[Resource]\nCapacity = 0.25\nEmptyClip = empty\n[Capability.Healing]\nHealthPerResource = 1");
        var world = await World2D.LoadAsync(provider, "TheMountains");
        var pack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        var gear = world.Player.FindGear("HealthPack")!;
        gear.Add(pack);
        world.Player.SelectedGear = gear;
        world.Player.Health = 0.3;

        Assert.IsTrue(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(0.55, world.Player.Health, 1e-9);
        Assert.AreEqual(0, pack.Resource!.Remaining, 1e-9);
        Assert.AreEqual(0, gear.Count);
    }
}
