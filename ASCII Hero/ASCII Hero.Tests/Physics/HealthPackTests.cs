using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

/// <summary>Health packs preserve unused healing and can be dropped or recovered when empty.</summary>
[TestClass]
public sealed class HealthPackTests
{
    private static async Task<(World2D World, Collectable2D Pack, Gear2D Gear)> LoadWithHealthPackAsync()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheMountains");
        var pack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        world.DrainPendingSounds();
        var gear = world.Player.Gear.Single(slot => slot.Name == "HealthPack");
        return (world, pack, gear);
    }

    [TestMethod]
    public async Task Pickup_StoresPackWithoutUsingItEvenAtFullHealth()
    {
        var (world, pack, gear) = await LoadWithHealthPackAsync();

        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();

        Assert.AreEqual("HealthUse", pack.UseSoundName);
        Assert.AreEqual(GameDefaults.PlayerFullHealth, world.Player.Health);
        Assert.AreEqual(1, gear.Count);
        Assert.IsTrue(gear.TryPeek(out var storedPack));
        Assert.AreSame(pack, storedPack);
        Assert.DoesNotContain(pack, world.Objects);
        Assert.Contains("HealthPickup", world.DrainPendingSounds());
    }

    [TestMethod]
    public async Task UseAtFullHealth_DoesNotConsumePack()
    {
        var (world, pack, gear) = await LoadWithHealthPackAsync();
        gear.Add(pack);
        world.Player.SelectedGear = gear;

        Assert.IsFalse(InteractionHandler.TryUseHealing(world));

        Assert.AreEqual(1, gear.Count);
        Assert.AreEqual(GameDefaults.PlayerFullHealth, world.Player.Health);
    }

    private static readonly string[] ExpectedUseSounds = ["HealthUse"];

    [TestMethod]
    public async Task Throwables_UsingHealthPackShowsHealingEffectOnPlayer()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var pack = world.Objects.OfType<Collectable2D>()
            .Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.Player.SelectedGear = world.Player.FindGear("HealthPack")!;
        world.Player.Health = 0.5;

        Assert.IsTrue(InteractionHandler.TryUseHealing(world));

        var effect = world.Objects.OfType<EffectInstance2D>().Single(item => item.Clip.Name == "healed");
        Assert.AreSame(world.Player, effect.FollowTarget);
        Assert.AreEqual('F', effect.CurrentTintColor);
    }

    [TestMethod]
    public async Task Use_HealsOnlyMissingHealthAndDropsOnlyWhenEmpty()
    {
        var (world, pack, gear) = await LoadWithHealthPackAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.DrainPendingSounds();
        world.Player.SelectedGear = gear;
        world.Player.Health = 0.5;
        Assert.AreEqual(ResourceDisplay.Percent, pack.Sprite.Resource!.Display);
        Assert.AreEqual(1, pack.Sprite.Healing!.HealthPerResource, 1e-9);

        Assert.IsTrue(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(1, world.Player.Health, 1e-9);
        Assert.AreEqual(0.5, pack.Resource!.Remaining, 1e-9);
        Assert.AreEqual(1, gear.Count);
        Assert.DoesNotContain(pack, world.Objects);
        CollectionAssert.AreEqual(ExpectedUseSounds, world.DrainPendingSounds().ToArray());
        Assert.IsFalse(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(0.5, pack.Resource.Remaining, 1e-9);
        Assert.IsEmpty(world.DrainPendingSounds());

        world.Player.Health = 0.25;
        Assert.IsTrue(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(0.75, world.Player.Health, 1e-9);
        Assert.AreEqual(0, pack.Resource.Remaining, 1e-9);
        Assert.AreEqual(0, gear.Count);
        Assert.Contains(pack, world.Objects);
        Assert.AreEqual("empty", pack.Clip.Name);
        Assert.IsTrue(pack.IsCollectable);
        Assert.IsTrue(pack.IsAwaitingSeparation);
        CollectionAssert.AreEqual(ExpectedUseSounds, world.DrainPendingSounds().ToArray());

        InteractionHandler.OnCollected(world, world.Player, pack);
        Assert.AreEqual(0, gear.Count);
        world.Objects.RemoveAll(body => body != world.Player && body != pack);
        var collision = new CollisionSystem();
        world.Player.Position = pack.Position;
        collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        Assert.IsTrue(pack.IsAwaitingSeparation);
        Assert.AreEqual(0, gear.Count);
        world.Player.Position = new Vector2D(0, 0);
        collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        Assert.IsFalse(pack.IsAwaitingSeparation);
        world.Player.Position = pack.Position;
        collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        world.ApplyPendingRemovals();
        Assert.AreEqual(1, gear.Count);
        Assert.IsFalse(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(0.75, world.Player.Health, 1e-9);
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(0.5)]
    [DataRow(1.0)]
    public async Task Action2_DropsHealthPackWithItsRemainingContents(double used)
    {
        var (world, pack, gear) = await LoadWithHealthPackAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.Objects.RemoveAll(body => body != world.Player);
        world.Player.SelectedGear = gear;
        pack.Resource!.Consume(used);

        Assert.IsTrue(world.TryDropContainer());
        Assert.AreEqual(0, gear.Count);
        Assert.AreEqual(1 - used, pack.Resource.Remaining, 1e-9);
        Assert.Contains(pack, world.Objects);
        Assert.IsTrue(pack.IsCollectable);
        Assert.IsTrue(pack.IsAwaitingSeparation);
        Assert.AreEqual(used == 1 ? "empty" : "default", pack.Clip.Name);
    }

    [TestMethod]
    public async Task Pickup_OnePackOnly_EmptySwapsForUsablePackAtItsPosition()
    {
        var (world, pack, gear) = await LoadWithHealthPackAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        var replacement = new Collectable2D();
        var replacementPosition = new Vector2D(12, 8);
        replacement.Spawn(pack.Sprite, "default", 0, replacementPosition, CollectableType.Container);
        replacement.ContainerGearName = "HealthPack";
        world.Objects.Add(replacement);
        world.DrainPendingSounds();

        InteractionHandler.OnCollected(world, world.Player, replacement);
        Assert.AreEqual(1, gear.Count);
        Assert.IsFalse(world.IsQueuedForRemoval(replacement));
        Assert.IsEmpty(world.DrainPendingSounds());

        pack.Resource!.Consume(0.5);
        InteractionHandler.OnCollected(world, world.Player, replacement);
        Assert.IsFalse(world.IsQueuedForRemoval(replacement));
        Assert.AreEqual(0.5, pack.Resource.Remaining, 1e-9);
        Assert.IsEmpty(world.DrainPendingSounds());
        pack.Resource.Consume(pack.Resource.Remaining);
        var empty = new Collectable2D();
        empty.Spawn(pack.Sprite, "default", 0, replacementPosition, CollectableType.Container);
        empty.ContainerGearName = "HealthPack";
        empty.Resource!.Consume(empty.Resource.Remaining);
        InteractionHandler.OnCollected(world, world.Player, empty);
        Assert.AreEqual(1, gear.Count);
        Assert.IsFalse(world.IsQueuedForRemoval(empty));

        InteractionHandler.OnCollected(world, world.Player, replacement);
        world.ApplyPendingRemovals();
        Assert.IsTrue(gear.TryPeek(out var stored));
        Assert.AreSame(replacement, stored);
        Assert.AreEqual(1, gear.Count);
        Assert.Contains(pack, world.Objects);
        Assert.AreEqual(replacementPosition, pack.Position);
        Assert.AreEqual("empty", pack.Clip.Name);
        Assert.IsTrue(pack.IsAwaitingSeparation);
        Assert.IsTrue(pack.IsCollectable);
        Assert.DoesNotContain(replacement, world.Objects);
    }

    [TestMethod]
    public async Task Pickup_EmptyNonContainerInSlotIsNotSwapped()
    {
        var (world, pack, gear) = await LoadWithHealthPackAsync();
        var other = new Collectable2D();
        other.Spawn(pack.Sprite, "default", 0, pack.Position, CollectableType.Diamond);
        other.Resource!.Consume(other.Resource.Remaining);
        gear.Add(other);

        InteractionHandler.OnCollected(world, world.Player, pack);

        Assert.IsTrue(gear.TryPeek(out var held));
        Assert.AreSame(other, held);
        Assert.IsFalse(world.IsQueuedForRemoval(pack));
        Assert.DoesNotContain(other, world.Objects);
    }
}
