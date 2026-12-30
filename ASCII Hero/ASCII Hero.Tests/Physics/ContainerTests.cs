using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class ContainerTests
{
    private static readonly string[] JetPackPickupSound = ["JetPackPickup"];
    private static readonly string[] JetPackBurnSound = ["JetPackBurn"];

    private sealed class AmmoFixtureProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            if (text is null) return null;
            if (relativePath.EndsWith("JetPack_settings.ini", StringComparison.Ordinal))
                return text.Replace("ResourceType = Fuel", "ResourceType = Ammo");
            if (relativePath.EndsWith("Throwables_objects.ini", StringComparison.Ordinal))
                return text.Replace("ResourceType = Fuel", "ResourceType = Ammo");
            return text;
        }
    }

    private sealed class NonRefillableJetPackProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            return text is not null && relativePath.EndsWith("JetPack_settings.ini", StringComparison.Ordinal)
                ? text.Replace("ResourceType = Fuel", "") : text;
        }
    }

    private sealed class DefaultMotionProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            if (text is null || !relativePath.EndsWith("Throwables_objects.ini", StringComparison.Ordinal))
                return text;
            return text.Replace("Motion = Dynamic", "");
        }
    }

    private sealed class InvalidDropSoundProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            return text is not null && relativePath.EndsWith("Throwables_objects.ini", StringComparison.Ordinal)
                ? text.Replace("Type = Resource\n", "Type = Resource\nDropSound = InvalidDrop\n")
                    .Replace("Type = Resource\r\n", "Type = Resource\r\nDropSound = InvalidDrop\r\n")
                : text;
        }
    }

    private static async Task<(World2D World, Collectable2D Pack, Collectable2D Fuel, Gear2D Gear)> LoadAsync()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var pack = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Container && item.ContainerGearName == "JetPack");
        var fuel = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Resource);
        return (world, pack, fuel, world.Player.FindGear("JetPack")!);
    }

    [TestMethod]
    public async Task PhysicsTestBalls_ExplicitlyOptOutOfGravity()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "PhysicsTest1");
        var balls = world.Objects.OfType<DynamicObject2D>()
            .Where(body => body.Sprite.Name == "Ball")
            .ToList();
        Assert.HasCount(2, balls);
        Assert.IsTrue(balls.All(ball => !ball.GravityAffected));

        var ball = balls[0];
        ball.Position = new Vector2D(40, 10);
        ball.MediumAffected = false;
        var initialVelocity = ball.Velocity;
        world.Objects.Clear();
        world.Objects.Add(ball);

        new PhysicsSystem().Step(world, new InputState(), 1.0 / 60);

        Assert.AreEqual(initialVelocity, ball.Velocity);
    }

    [TestMethod]
    public async Task Refill_RequiresMatchingContainerAndSpace_ConsumesPickupOnce()
    {
        var (world, pack, fuel, gear) = await LoadAsync();
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, fuel);
        Assert.IsFalse(world.IsQueuedForRemoval(fuel));
        Assert.IsEmpty(world.DrainPendingSounds());

        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, fuel);
        Assert.IsFalse(world.IsQueuedForRemoval(fuel));
        Assert.IsEmpty(world.DrainPendingSounds());

        pack.Resource!.Consume(30);
        fuel.SupplyType = "Ammo";
        InteractionHandler.OnCollected(world, world.Player, fuel);
        Assert.AreEqual(70, pack.Resource.Remaining, 1e-9);
        Assert.IsFalse(world.IsQueuedForRemoval(fuel));
        fuel.SupplyType = "Fuel";
        InteractionHandler.OnCollected(world, world.Player, fuel);
        Assert.AreEqual(100, pack.Resource.Remaining, 1e-9);
        Assert.IsTrue(world.IsQueuedForRemoval(fuel));
        Assert.AreEqual("Pickup", Assert.ContainsSingle(world.DrainPendingSounds()));
        pack.Resource.Consume(20);
        InteractionHandler.OnCollected(world, world.Player, fuel);
        Assert.AreEqual(80, pack.Resource.Remaining, 1e-9);
        Assert.AreEqual(1, gear.Count);
        Assert.IsEmpty(world.DrainPendingSounds());
    }

    [TestMethod]
    public async Task GenericAmmoContainer_RefillsWhileAnotherGearIsSelected()
    {
        var world = await World2D.LoadAsync(new AmmoFixtureProvider(), "Throwables");
        var container = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Container && item.ContainerGearName == "JetPack");
        var supply = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Resource);
        InteractionHandler.OnCollected(world, world.Player, container);
        world.ApplyPendingRemovals();
        container.Resource!.Consume(40);
        Assert.AreNotSame(world.Player.FindGear("JetPack"), world.Player.SelectedGear);
        InteractionHandler.OnCollected(world, world.Player, supply);
        Assert.AreEqual(100, container.Resource.Remaining, 1e-9);
        Assert.IsTrue(world.IsQueuedForRemoval(supply));
    }

    [TestMethod]
    public async Task MultipleContainers_SecondStaysInWorldUntilFirstIsDropped()
    {
        var (world, pack, _, gear) = await LoadAsync();
        var second = world.Objects.OfType<Collectable2D>().Last(item => item.Type == CollectableType.Container && item.ContainerGearName == "JetPack");
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, second);
        Assert.AreEqual(1, gear.Count);
        Assert.IsFalse(world.IsQueuedForRemoval(second));
        Assert.IsEmpty(world.DrainPendingSounds());
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        Assert.IsTrue(world.TryDropContainer());
        InteractionHandler.OnCollected(world, world.Player, second);
        Assert.AreEqual(1, gear.Count);
        Assert.IsTrue(world.IsQueuedForRemoval(second));
    }

    [TestMethod]
    public async Task EmptyJetPack_IsSwappedForUsableJetPackAtPickupPosition()
    {
        var (world, pack, _, gear) = await LoadAsync();
        var replacement = world.Objects.OfType<Collectable2D>().Last(item => item.Type == CollectableType.Container && item.ContainerGearName == "JetPack");
        var pickupPosition = replacement.Position;
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        pack.Resource!.Consume(pack.Resource.Remaining);
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, replacement);
        world.ApplyPendingRemovals();
        CollectionAssert.AreEqual(JetPackPickupSound, world.DrainPendingSounds().ToArray());
        Assert.AreSame(replacement, world.Player.EquippedItem);
        Assert.AreEqual(1, gear.Count);
        Assert.AreEqual(pickupPosition, pack.Position);
        Assert.AreEqual("empty", pack.Clip.Name);
        Assert.IsTrue(pack.IsCollectable);
        Assert.IsTrue(pack.IsAwaitingSeparation);
        Assert.Contains(pack, world.Objects);
        Assert.DoesNotContain(replacement, world.Objects);
    }

    [TestMethod]
    public async Task NonRefillableThrust_DiscardsOnlyAfterDepletion()
    {
        var world = await World2D.LoadAsync(new NonRefillableJetPackProvider(), "Throwables");
        var pack = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Container && item.ContainerGearName == "JetPack");
        var gear = world.Player.FindGear("JetPack")!;
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Player.Position = new Vector2D(15, 8);
        pack.Resource!.Consume(99.75);
        var input = new InputState();
        input.KeyDown(input.Preset.Action1.Code);
        world.DrainPendingSounds();
        new PhysicsSystem().Step(world, input, 0.1);
        CollectionAssert.AreEqual(JetPackBurnSound, world.DrainPendingSounds().ToArray());
        Assert.AreEqual(0, pack.Resource.Remaining, 1e-9);
        Assert.AreEqual(0, gear.Count);
        Assert.Contains(pack, world.Objects);
        Assert.AreEqual("empty", pack.Clip.Name);
        Assert.IsTrue(pack.IsCollectable);
        Assert.IsTrue(pack.IsAwaitingSeparation);
        Assert.IsNull(world.Player.EquippedItem);
    }

    [TestMethod]
    public async Task Collectables_DefaultToStaticRegardlessOfType()
    {
        var world = await World2D.LoadAsync(new DefaultMotionProvider(), "Throwables");
        var items = world.Objects.OfType<Collectable2D>().ToList();
        Assert.IsTrue(items.Any(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack"));
        Assert.IsTrue(items.Any(item => item.Type == CollectableType.Resource));
        Assert.IsTrue(items.Any(item => item.Type == CollectableType.Container && item.ContainerGearName == "JetPack"));
        Assert.IsTrue(items.All(item => item.MotionMode == MotionMode.Static));
    }

    [TestMethod]
    public async Task PlacedPacks_AreDynamicAndUsePackMaterial()
    {
        var (world, jetPack, jetFuel, _) = await LoadAsync();
        var healthPack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        Assert.AreEqual(MotionMode.Dynamic, jetPack.MotionMode);
        Assert.AreEqual(MotionMode.Dynamic, jetFuel.MotionMode);
        Assert.AreEqual(MotionMode.Dynamic, healthPack.MotionMode);
        Assert.AreEqual(1.0, jetPack.Density, 1e-9);
        Assert.AreEqual(0.8, healthPack.Friction, 1e-9);
    }

    [TestMethod]
    [DataRow("MovingClimbables")]
    [DataRow("RopesAndVines")]
    [DataRow("TheMountains")]
    public async Task PlacedHealthPacks_AreDynamicInOtherWorlds(string worldName)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        var packs = world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack").ToList();
        Assert.IsNotEmpty(packs);
        Assert.IsTrue(packs.All(item => item.MotionMode == MotionMode.Dynamic));
    }

    [TestMethod]
    [DataRow("MovingClimbables", "HealthPack", "HealthDrop")]
    [DataRow("RopesAndVines", "HealthPack", "HealthDrop")]
    [DataRow("TheMountains", "HealthPack", "HealthDrop")]
    [DataRow("Throwables", "HealthPack", "HealthDrop")]
    [DataRow("Throwables", "JetPack", "JetPackDrop")]
    public async Task ContainerPlacements_HaveDefinedDropSounds(string worldName, string gearName, string soundName)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        var packs = world.Objects.OfType<Collectable2D>()
            .Where(item => item.Type == CollectableType.Container && item.ContainerGearName == gearName).ToList();
        Assert.IsNotEmpty(packs);
        Assert.IsTrue(packs.All(item => item.DropSoundName == soundName));
        Assert.IsTrue(world.Sounds.Definitions.Any(sound => sound.Name == soundName));
    }

    [TestMethod]
    public async Task DropSound_OnResourceSupply_IsRejected()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(
            () => World2D.LoadAsync(new InvalidDropSoundProvider(), "Throwables"));
        Assert.Contains("DropSound", error.Message);
    }

    [TestMethod]
    [DataRow("HealthPack", "HealthDrop", false)]
    [DataRow("HealthPack", "HealthDrop", true)]
    [DataRow("JetPack", "JetPackDrop", false)]
    [DataRow("JetPack", "JetPackDrop", true)]
    public async Task ManualDrop_PlaysConfiguredSoundOnce(string gearName, string soundName, bool empty)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var pack = world.Objects.OfType<Collectable2D>()
            .First(item => item.Type == CollectableType.Container && item.ContainerGearName == gearName);
        var gear = world.Player.FindGear(gearName)!;
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        if (empty) pack.Resource!.Consume(pack.Resource.Remaining);
        world.Objects.RemoveAll(body => body != world.Player);
        world.DrainPendingSounds();

        Assert.IsTrue(world.TryDropContainer());
        CollectionAssert.AreEqual(new[] { soundName }, world.DrainPendingSounds().ToArray());
        Assert.IsFalse(world.TryDropContainer());
        Assert.IsEmpty(world.DrainPendingSounds());
    }

    [TestMethod]
    public async Task ManualDrop_WithoutSoundIsSilent()
    {
        var (world, pack, _, gear) = await LoadAsync();
        pack.DropSoundName = null;
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Objects.RemoveAll(body => body != world.Player);
        world.DrainPendingSounds();

        Assert.IsTrue(world.TryDropContainer());
        Assert.IsEmpty(world.DrainPendingSounds());
    }

    [TestMethod]
    public async Task DroppedContainer_FallsAndCanBeRecollectedAfterSeparationWithContentsIntact()
    {
        var (world, pack, _, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        pack.Resource!.Consume(40);
        var floor = world.Objects.Single(body => body.MaterialName == "Concrete");
        world.Objects.RemoveAll(body => body != world.Player && body != floor);
        world.Player.Position = new Vector2D(15, 15);
        Assert.IsTrue(world.TryDropContainer());
        var dropped = pack;
        Assert.Contains(dropped, world.Objects);
        Assert.IsTrue(dropped.IsDynamic);
        Assert.AreEqual(0, gear.Count);
        InteractionHandler.OnCollected(world, world.Player, dropped);
        Assert.AreEqual(0, gear.Count);
        world.Player.Position = new Vector2D(3, 5);
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        for (var i = 0; i < 180; i++)
        {
            physics.Step(world, new InputState(), 1.0 / 60);
            collision.Resolve(world, 1.0 / 60);
            world.ApplyPendingRemovals();
        }
        Assert.IsFalse(dropped.IsAwaitingSeparation);
        Assert.IsGreaterThan(15, dropped.Position.Y);
        Assert.IsTrue(dropped.IsGrounded || dropped.IsSleeping);
        world.Player.Position = new Vector2D(dropped.Position.X - 1, dropped.Position.Y);
        collision.Resolve(world, 1.0 / 60);
        world.ApplyPendingRemovals();
        Assert.AreEqual(1, gear.Count);
        Assert.AreSame(pack, world.Player.EquippedItem);
        Assert.AreEqual(60, pack.Resource.Remaining, 1e-9);
        Assert.DoesNotContain(dropped, world.Objects);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task GroundedPlayer_CanDropContainer(bool empty)
    {
        var (world, pack, _, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        if (empty) pack.Resource!.Consume(pack.Resource.Remaining);
        world.Player.Position = new Vector2D(15, 20);
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        for (var i = 0; i < 180; i++)
        {
            physics.Step(world, new InputState(), 1.0 / 60);
            collision.Resolve(world, 1.0 / 60);
            world.ApplyPendingRemovals();
        }
        Assert.IsTrue(world.Player.IsGrounded);
        var floor = world.Objects.Single(body => body.MaterialName == "Concrete");
        Assert.IsTrue(world.TryDropContainer(), $"Player Y={world.Player.Position.Y:R}, height={world.Player.Size.Y:R}, floor Y={floor.Position.Y:R}");
        Assert.AreEqual(0, gear.Count);
        Assert.Contains(pack, world.Objects);
        if (empty)
        {
            Assert.AreEqual("empty", pack.Clip.Name);
        }
        Assert.IsTrue(pack.IsCollectable);
        for (var i = 0; i < 15; i++)
        {
            physics.Step(world, new InputState(), 1.0 / 60);
            collision.Resolve(world, 1.0 / 60);
            world.ApplyPendingRemovals();
        }
        Assert.AreEqual(0, gear.Count, "The dropped pack must not be picked up while the player stands still.");
        Assert.Contains(pack, world.Objects);
    }

    [TestMethod]
    public async Task BlockedDrop_RetainsContainerAndContents()
    {
        var (world, pack, _, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        pack.Resource!.Consume(40);
        world.Player.Position = world.Objects.Single(body => body.MaterialName == "Concrete").Position;
        world.DrainPendingSounds();
        Assert.IsFalse(world.TryDropContainer());
        Assert.IsEmpty(world.DrainPendingSounds());
        Assert.AreEqual(1, gear.Count);
        Assert.AreSame(pack, world.Player.EquippedItem);
        Assert.AreEqual(60, pack.Resource.Remaining, 1e-9);
        Assert.DoesNotContain(pack, world.Objects);
    }

    [TestMethod]
    public async Task EmptyContainer_CanBeRefilledOrDroppedAndPickedUpAgainToRefill()
    {
        var (world, pack, fuel, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        pack.Resource!.Consume(pack.Resource.Remaining);
        Assert.AreEqual("empty_carried_idle", world.Player.UpdateAttachedEquipment()!.Clip.Name);
        InteractionHandler.OnCollected(world, world.Player, fuel);
        world.ApplyPendingRemovals();
        Assert.AreEqual(100, pack.Resource.Remaining, 1e-9);
        Assert.AreEqual("inactive_carried_idle", world.Player.UpdateAttachedEquipment()!.Clip.Name);
        pack.Resource.Consume(pack.Resource.Remaining);
        Assert.IsTrue(world.TryDropContainer());
        Assert.AreEqual(0, gear.Count);
        var dropped = pack;
        Assert.Contains(dropped, world.Objects);
        Assert.AreEqual("empty", dropped.Clip.Name);
        Assert.IsTrue(dropped.IsCollectable);
        Assert.IsTrue(dropped.IsDynamic);

        dropped.IsAwaitingSeparation = false;
        InteractionHandler.OnCollected(world, world.Player, dropped);
        world.ApplyPendingRemovals();
        Assert.AreEqual(1, gear.Count);
        Assert.DoesNotContain(dropped, world.Objects);
        InteractionHandler.OnCollected(world, world.Player, fuel);
        Assert.AreEqual(100, pack.Resource.Remaining, 1e-9);
    }

    [TestMethod]
    public async Task UsedHealthPack_ShellDrawsBehindPlayerEvenThoughAddedLater()
    {
        var (world, _, _, _) = await LoadAsync();
        var pack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.Player.SelectedGear = world.Player.FindGear("HealthPack");
        world.Player.Health = 0.4;
        pack.Resource!.Consume(0.4);
        world.Player.Position = new Vector2D(15, 10);
        Assert.IsTrue(InteractionHandler.TryUseHealing(world));
        var shell = pack;
        Assert.IsTrue(shell.IsCollectable);
        world.Player.Position = new Vector2D(shell.Position.X - 1, shell.Position.Y);
        var glyphs = new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 }
            .BuildFrame(world, new Camera(), 100, 25);
        var shellIndex = glyphs.FindIndex(g => g.Character == '+' && g.PixelX == shell.Position.X + 1 && g.PixelY == shell.Position.Y + 1);
        var playerIndex = glyphs.FindIndex(g => g.Character == '|' && g.PixelX == shell.Position.X + 1 && g.PixelY == shell.Position.Y + 1);
        Assert.IsGreaterThanOrEqualTo(0, shellIndex);
        Assert.IsGreaterThan(shellIndex, playerIndex);
    }

    [TestMethod]
    public async Task DroppedContainer_ShowsItsWorldClipAgainNotTheCarriedOne()
    {
        var (world, pack, _, gear) = await LoadAsync();
        var worldClip = pack.Clip.Name;
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Player.IsEquipmentActive = true;
        Assert.AreNotEqual(worldClip, world.Player.UpdateAttachedEquipment()!.Clip.Name);
        Assert.IsTrue(world.TryDropContainer());
        Assert.AreEqual(worldClip, pack.Clip.Name);
        Assert.IsTrue(pack.IsCollectable);
    }

    [TestMethod]
    public async Task UsedHealthPack_IsDroppedWhenEmptyButNotAtFullHealth()
    {
        var (world, _, _, _) = await LoadAsync();
        var pack = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Container && item.ContainerGearName == "HealthPack");
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.Player.SelectedGear = world.Player.FindGear("HealthPack");
        Assert.IsFalse(InteractionHandler.TryUseHealing(world));
        Assert.IsTrue(pack.IsCollectable);
        Assert.DoesNotContain(pack, world.Objects);
        world.Player.Health = 0.4;
        pack.Resource!.Consume(0.4);
        Assert.IsTrue(InteractionHandler.TryUseHealing(world));
        Assert.AreEqual(1, world.Player.Health, 1e-9);
        Assert.Contains(pack, world.Objects);
        Assert.AreEqual("empty", pack.Clip.Name);
        Assert.IsTrue(pack.IsCollectable);
        Assert.IsTrue(pack.IsAwaitingSeparation);
    }
}
