using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class JetPackTests
{
    private static async Task<(World2D World, Collectable2D Pack, Gear2D Gear)> LoadAsync()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var pack = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.JetPack);
        var gear = world.Player.FindGear("JetPack")!;
        return (world, pack, gear);
    }

    [TestMethod]
    public async Task Pickup_StoresPackAndSelectionEquipsWithoutBurningFuel()
    {
        var (world, pack, gear) = await LoadAsync();
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        CollectionAssert.AreEqual(new[] { "JetPackPickup" }, world.DrainPendingSounds().ToArray());
        Assert.IsTrue(world.Sounds.Definitions.Any(sound => sound.Name == "JetPackPickup"));
        Assert.IsTrue(world.Sounds.Definitions.Any(sound => sound.Name == "JetPackBurn"));
        Assert.DoesNotContain(pack, world.Objects);
        Assert.AreEqual(1, gear.Count);
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        Assert.AreSame(pack, world.Player.EquippedItem);
        Assert.AreEqual(10.0, pack.Resource!.Remaining, 1e-9);
        Assert.AreEqual(20.0, pack.Resource.Capacity / pack.Sprite.Thrust!.ConsumptionPerSecond, 1e-9);
        Assert.AreEqual(55.0, pack.Sprite.Thrust.Acceleration, 1e-9);
        Assert.AreEqual("worn", world.Player.UpdateAttachedEquipment()!.Clip.Name);
    }

    [TestMethod]
    public async Task HeldAction_AppliesThrustConsumesFuelAndAnimatesFlame()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Player.Position = new Vector2D(15, 8);
        world.Player.Velocity = Vector2D.Zero;
        var input = new InputState();
        input.KeyDown(input.Preset.Action1.Code);
        var physics = new PhysicsSystem();
        physics.Step(world, input, 0.1);
        Assert.IsTrue(world.Player.IsEquipmentActive);
        Assert.AreEqual(9.95, pack.Resource!.Remaining, 1e-9);
        Assert.IsLessThan(0, world.Player.Velocity.Y);
        Assert.AreEqual("JetPack", world.Player.ResolvedPose);
        Assert.AreEqual(Facing.Idle, world.Player.ResolvedFacing);
        Assert.AreEqual("JetPack_idle", world.Player.Clip!.Name);
        var visual = world.Player.UpdateAttachedEquipment()!;
        Assert.AreEqual("firing", visual.Clip.Name);
        Assert.AreEqual('N', visual.Frame.Fore[2, 0]);
        visual.AdvanceAnimation(0.1);
        Assert.AreEqual('M', visual.Frame.Fore[2, 0]);
        input.KeyUp(input.Preset.Action1.Code);
        physics.Step(world, input, 0.1);
        Assert.AreEqual(9.95, pack.Resource.Remaining, 1e-9);
        Assert.AreEqual("worn", world.Player.UpdateAttachedEquipment()!.Clip.Name);
    }

    [TestMethod]
    public async Task BurnSound_PlaysOncePerActivationAndNotWhenSuppressed()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.DrainPendingSounds();
        var input = new InputState();
        var physics = new PhysicsSystem();
        input.KeyDown(input.Preset.Action1.Code);
        physics.Step(world, input, 0.01, allowEquipmentAction: false);
        Assert.IsEmpty(world.DrainPendingSounds());
        physics.Step(world, input, 0.01);
        CollectionAssert.AreEqual(new[] { "JetPackBurn" }, world.DrainPendingSounds().ToArray());
        physics.Step(world, input, 0.01);
        Assert.IsEmpty(world.DrainPendingSounds());
        input.KeyUp(input.Preset.Action1.Code);
        physics.Step(world, input, 0.01);
        Assert.IsEmpty(world.DrainPendingSounds());
        input.KeyDown(input.Preset.Action1.Code);
        physics.Step(world, input, 0.01);
        CollectionAssert.AreEqual(new[] { "JetPackBurn" }, world.DrainPendingSounds().ToArray());
        pack.Resource!.Consume(pack.Resource.Remaining);
        physics.Step(world, input, 0.01);
        physics.Step(world, input, 0.01);
        Assert.IsEmpty(world.DrainPendingSounds());
        Assert.AreEqual(1, gear.Count);
    }

    [TestMethod]
    public async Task Exhaustion_UsesOnlyRemainingFuelAndKeepsPack()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Player.Position = new Vector2D(15, 8);
        pack.Resource!.Consume(9.975);
        var control = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        control.Player.Position = world.Player.Position;
        new PhysicsSystem().Step(control, new InputState(), 0.1);
        var input = new InputState();
        input.KeyDown(input.Preset.Action1.Code);
        new PhysicsSystem().Step(world, input, 0.1);
        Assert.AreEqual(control.Player.Velocity.Y - 2.75, world.Player.Velocity.Y, 1e-9);
        Assert.AreEqual(0, pack.Resource.Remaining, 1e-9);
        Assert.AreEqual(1, gear.Count);
        Assert.AreSame(pack, world.Player.EquippedItem);
        Assert.AreEqual("empty", world.Player.UpdateAttachedEquipment()!.Clip.Name);
        Assert.IsFalse(world.Player.IsEquipmentActive);
    }

    [TestMethod]
    public async Task IncompatibleSelectionIsRefusedAndRestrictionsBlockCrawlAndJump()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.Player.IsHanging = true;
        Assert.IsFalse(world.Player.TrySelectGear(gear));
        Assert.AreNotSame(gear, world.Player.SelectedGear);
        world.Player.IsHanging = false;
        var floor = world.Objects.Single(body => body.MaterialName == "Concrete");
        world.Player.Position = new Vector2D(15, 21);
        world.Player.AddContact(ContactType.SurfaceBottom, floor);
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        var input = new InputState();
        input.KeyDown(input.Preset.MoveDown.Code);
        input.KeyDown(input.Preset.Jump.Code);
        new PhysicsSystem().Step(world, input, 0.01);
        Assert.AreEqual("Walk", world.Player.Stance);
        Assert.IsGreaterThanOrEqualTo(0, world.Player.Velocity.Y);
        Assert.IsFalse(world.Player.AllowsMovement("Swim"));
        Assert.IsFalse(world.Player.AllowsMovement("Hang"));
        Assert.IsTrue(world.Player.AllowsMovement("Climb"));
    }

    [TestMethod]
    public async Task CollisionPickup_AndGroundTakeoff_WorkThroughPhysicsLoop()
    {
        var (world, pack, gear) = await LoadAsync();
        var floor = world.Objects.Single(body => body.MaterialName == "Concrete");
        world.Player.Position = pack.Position;
        var collision = new CollisionSystem();
        collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        world.ApplyPendingRemovals();
        Assert.AreEqual(1, gear.Count);
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Objects.RemoveAll(body => body != floor && body != world.Player);
        world.Player.Position = new Vector2D(15, 21);
        world.Player.Velocity = Vector2D.Zero;
        var input = new InputState();
        var physics = new PhysicsSystem();
        for (var i = 0; i < 10; i++)
        {
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        }
        Assert.IsTrue(world.Player.IsGrounded);
        input.KeyDown(input.Preset.Action1.Code);
        for (var i = 0; i < 30; i++)
        {
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        }
        Assert.IsLessThan(21, world.Player.Position.Y);
        Assert.AreEqual("JetPack", world.Player.ResolvedPose);
        Assert.IsLessThan(10, pack.Resource!.Remaining);
    }

    [TestMethod]
    public async Task SelectedJetPack_UsesFacingOffsetAndDrawsBehindPlayer()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Player.Position = new Vector2D(15, 8);
        world.Player.MoveIntentX = -1;
        world.Player.UpdatePose();
        var visual = world.Player.UpdateAttachedEquipment()!;
        Assert.AreEqual(17, visual.Position.X, 1e-9);
        Assert.AreEqual(8, visual.Position.Y, 1e-9);
        Assert.IsTrue(visual.IsPassable);
        var renderer = new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 };
        var frame = renderer.BuildFrame(world, new Camera(), 100, 25);
        Assert.IsTrue(frame.Any(g => g.Character == '⁔' && g.PixelX == 17 && g.PixelY == 8 && g.ForeColor.Equals("#17437A", StringComparison.OrdinalIgnoreCase)));
        world.Player.MoveIntentX = 1;
        world.Player.UpdatePose();
        Assert.AreEqual(15, world.Player.UpdateAttachedEquipment()!.Position.X, 1e-9);
    }

    [TestMethod]
    public async Task IdlePlayer_WearsJetPackCenteredBehind_AndClimbingWearsItInFront()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        var floor = world.Objects.Single(body => body.MaterialName == "Concrete");
        world.Player.Position = new Vector2D(15, 8);
        world.Player.AddContact(ContactType.SurfaceBottom, floor);
        world.Player.MoveIntentX = -1;
        world.Player.UpdatePose();
        world.Player.MoveIntentX = 0;
        world.Player.UpdatePose();

        var item = world.Player.UpdateAttachedEquipment()!;
        Assert.AreSame(pack, item);
        Assert.AreEqual(Facing.Idle, world.Player.ResolvedFacing);
        Assert.AreEqual(16, item.Position.X, 1e-9);
        Assert.IsFalse(world.Player.IsEquipmentInFront);

        world.Player.IsEquipmentActive = true;
        item = world.Player.UpdateAttachedEquipment()!;
        Assert.AreEqual("firing", item.Clip.Name);
        Assert.AreEqual(16, item.Position.X, 1e-9);
        Assert.AreEqual('¡', item.Frame.Chars[2, 0]);
        world.Player.IsEquipmentActive = false;
        world.Player.RemoveContact(ContactType.SurfaceBottom);
        world.Player.IsClimbing = true;
        world.Player.UpdatePose();
        Assert.AreEqual("Climb", world.Player.ResolvedPose);
        Assert.AreEqual(Facing.Idle, world.Player.ResolvedFacing);
        Assert.AreEqual(16, world.Player.UpdateAttachedEquipment()!.Position.X, 1e-9);
        Assert.IsTrue(world.Player.IsEquipmentInFront);
    }

    [TestMethod]
    public async Task GearPickupAttachesItem_AndDropMakesItDynamicAgain()
    {
        var (world, pack, gear) = await LoadAsync();
        Assert.AreEqual(MotionMode.Dynamic, pack.MotionMode);
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.AreEqual(MotionMode.Attached, pack.MotionMode);
        Assert.AreEqual(Vector2D.Zero, pack.Velocity);

        pack.Drop(new Vector2D(15, 8), Vector2D.Zero);
        Assert.AreEqual(MotionMode.Dynamic, pack.MotionMode);
    }

    [TestMethod]
    [DataRow(-1, 17, '>')]
    [DataRow(1, 15, '<')]
    public async Task WalkingJetPack_StaysBesideBodyAndBehindOverlappingArm(int facing, int expectedX, char arm)
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        var floor = world.Objects.Single(body => body.MaterialName == "Concrete");
        world.Player.Position = new Vector2D(15, 8);
        world.Player.AddContact(ContactType.SurfaceBottom, floor);
        world.Player.MoveIntentX = facing;
        world.Player.UpdatePose();

        Assert.AreEqual("Walk", world.Player.ResolvedPose);
        var visual = world.Player.UpdateAttachedEquipment()!;
        Assert.AreEqual(expectedX, visual.Position.X, 1e-9);
        Assert.AreEqual(8, visual.Position.Y, 1e-9);
        Assert.AreEqual("worn", visual.Clip.Name);
        var frame = new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 }
            .BuildFrame(world, new Camera(), 100, 25);
        var packIndex = frame.FindIndex(g => g.Character == '=' && g.PixelX == expectedX && g.PixelY == 9);
        var armIndex = frame.FindIndex(g => g.Character == arm && g.PixelX == expectedX && g.PixelY == 9);
        Assert.IsGreaterThanOrEqualTo(0, packIndex);
        Assert.IsGreaterThan(packIndex, armIndex);

        world.Player.RemoveContact(ContactType.SurfaceBottom);
        world.Player.UpdatePose();
        Assert.AreEqual("JetPack", world.Player.ResolvedPose);
        Assert.AreEqual(expectedX, world.Player.UpdateAttachedEquipment()!.Position.X, 1e-9);

        world.Player.MoveIntentX = 0;
        world.Player.UpdatePose();
        Assert.AreEqual(Facing.Idle, world.Player.ResolvedFacing);
        Assert.AreEqual("JetPack_idle", world.Player.Clip!.Name);
        Assert.AreEqual(world.Player.Position.X + 1, world.Player.UpdateAttachedEquipment()!.Position.X, 1e-9);
    }

    [TestMethod]
    public async Task ThrustingWithoutDirectionKey_BrakesSidewaysDriftAndFacesForwardAgain()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Player.Position = new Vector2D(15, 8);
        var input = new InputState();
        var physics = new PhysicsSystem();
        input.KeyDown(input.Preset.Action1.Code);
        input.KeyDown(input.Preset.MoveRight.Code);
        for (var i = 0; i < 30; i++)
        {
            physics.Step(world, input, 1.0 / 60);
        }
        Assert.IsGreaterThan(5.0, world.Player.Velocity.X);
        Assert.AreEqual(Facing.Right, world.Player.ResolvedFacing);

        input.KeyUp(input.Preset.MoveRight.Code);
        for (var i = 0; i < 60; i++)
        {
            physics.Step(world, input, 1.0 / 60);
        }
        Assert.IsLessThan(GameDefaults.HorizontalFacingVelocityDeadzone, Math.Abs(world.Player.Velocity.X));
        Assert.AreEqual(Facing.Idle, world.Player.ResolvedFacing);
    }

    [TestMethod]
    public async Task FlyingJetPack_KeepsFacingTheDriftAfterKeyReleaseAndFacesForwardWhenSlow()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Player.Position = new Vector2D(15, 8);

        world.Player.MoveIntentX = 0;
        world.Player.Velocity = new Vector2D(4, -2);
        world.Player.UpdatePose();
        Assert.AreEqual("JetPack", world.Player.ResolvedPose);
        Assert.AreEqual(Facing.Right, world.Player.ResolvedFacing);

        world.Player.Velocity = new Vector2D(-4, -2);
        world.Player.UpdatePose();
        Assert.AreEqual(Facing.Left, world.Player.ResolvedFacing);

        world.Player.MoveIntentX = 1;
        world.Player.UpdatePose();
        Assert.AreEqual(Facing.Right, world.Player.ResolvedFacing);

        world.Player.MoveIntentX = 0;
        world.Player.Velocity = new Vector2D(0.1, -2);
        world.Player.UpdatePose();
        Assert.AreEqual(Facing.Idle, world.Player.ResolvedFacing);
    }

    [TestMethod]
    public async Task SuppressedAction_DoesNotBurnFuel_AndCarryOverRetainsIt()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        pack.Resource!.Consume(7);
        var input = new InputState();
        input.KeyDown(input.Preset.Action1.Code);
        new PhysicsSystem().Step(world, input, 0.1, allowEquipmentAction: false);
        Assert.AreEqual(3, pack.Resource.Remaining, 1e-9);
        Assert.IsFalse(world.Player.IsEquipmentActive);
        var destination = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        destination.Player.CarryOverFrom(world.Player);
        Assert.AreSame(pack, destination.Player.EquippedItem);
        Assert.AreEqual(3, ((Collectable2D)destination.Player.EquippedItem!).Resource!.Remaining, 1e-9);
    }

    [TestMethod]
    public async Task EquippedJetPack_RejectsHangAndSwimButAllowsClimb()
    {
        var (world, pack, gear) = await LoadAsync();
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        world.Player.Position = new Vector2D(15, 8);
        world.Player.IsTouchingHangable = true;
        world.Player.CurrentMedium = world.Materials.Get("Water");
        var input = new InputState();
        input.KeyDown(input.Preset.MoveUp.Code);
        var physics = new PhysicsSystem();
        physics.Step(world, input, 0.01);
        Assert.IsFalse(world.Player.IsHanging);
        Assert.IsFalse(world.Player.IsSwimming);
        world.Player.IsTouchingClimbable = true;
        physics.Step(world, input, 0.01);
        Assert.IsTrue(world.Player.IsClimbing);
    }

    [TestMethod]
    public void EquipmentSettings_RejectUnknownMovementsAndInvalidOffsets()
    {
        var badMovement = IniDocument.Parse("[Equipment]\nAllowedMovement = Walk, Flyy\nWornClip = worn\n[Equipment.Offsets]\nWalk_left = 0, 0");
        Assert.ThrowsExactly<FormatException>(() => EquipmentDefinition.Parse(badMovement, "Test"));
        var badOffset = IniDocument.Parse("[Equipment]\nAllowedMovement = Walk\nWornClip = worn\n[Equipment.Offsets]\nWalk_left = nope, 0");
        Assert.ThrowsExactly<FormatException>(() => EquipmentDefinition.Parse(badOffset, "Test"));
    }
}
