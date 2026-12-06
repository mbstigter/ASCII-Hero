using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class TorchTests
{
    private static async Task<(World2D World, Collectable2D Torch, Gear2D Gear)> LoadAsync(bool pickUp = true)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var torch = world.Objects.OfType<Collectable2D>().Single(item => item.ContainerGearName == "Torch");
        var gear = world.Player.FindGear("Torch")!;
        world.Objects.RemoveAll(body => body != world.Player && body != torch);
        world.Player.Position = new Vector2D(30, 10);
        if (pickUp)
        {
            InteractionHandler.OnCollected(world, world.Player, torch);
            world.ApplyPendingRemovals();
            Assert.IsTrue(world.Player.TrySelectGear(gear));
        }
        return (world, torch, gear);
    }

    [TestMethod]
    public async Task PickupAndDrop_PlaySubtleOppositeChimes()
    {
        var (world, torch, gear) = await LoadAsync(pickUp: false);
        var pickup = world.Sounds.Definitions.Single(sound => sound.Name == "TorchPickup");
        var drop = world.Sounds.Definitions.Single(sound => sound.Name == "TorchDrop");
        Assert.AreEqual("Triangle", pickup.Wave);
        Assert.AreEqual(pickup.Wave, drop.Wave);
        Assert.AreEqual(520, pickup.StartFrequency);
        Assert.AreEqual(780, pickup.EndFrequency);
        Assert.AreEqual(pickup.StartFrequency, drop.EndFrequency);
        Assert.AreEqual(pickup.EndFrequency, drop.StartFrequency);
        Assert.AreEqual(0.14, pickup.DurationSeconds);
        Assert.AreEqual(pickup.DurationSeconds, drop.DurationSeconds);
        Assert.AreEqual(0.07, pickup.Volume);
        Assert.AreEqual(pickup.Volume, drop.Volume);
        Assert.AreEqual(pickup.AttackSeconds, drop.AttackSeconds);
        Assert.AreEqual(pickup.VibratoHz, drop.VibratoHz);
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, torch);
        world.ApplyPendingRemovals();
        Assert.AreEqual("TorchPickup", Assert.ContainsSingle(world.DrainPendingSounds()));
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        Assert.IsTrue(world.TryDropContainer());
        Assert.AreEqual("TorchDrop", Assert.ContainsSingle(world.DrainPendingSounds()));
    }

    [TestMethod]
    public async Task Placement_StartsOffWithTwoMinutesOfOilAndFixtureOnlyIcon()
    {
        var (world, torch, gear) = await LoadAsync(pickUp: false);
        Assert.AreEqual(new Vector2D(60, 5), torch.Position);
        Assert.AreEqual(MotionMode.Static, torch.MotionMode);
        Assert.AreEqual("off", torch.Clip.Name);
        Assert.IsFalse(torch.IsLightOn);
        Assert.IsNull(torch.Frame.Light);
        Assert.AreEqual("Oil", torch.Sprite.Resource!.ResourceType);
        Assert.AreEqual(ResourceDisplay.Percent, torch.Sprite.Resource.Display);
        Assert.AreEqual(120, torch.Resource!.Remaining / torch.Sprite.LightSource!.ConsumptionPerSecond);
        Assert.AreEqual(3, gear.IconFrame!.Width);
        Assert.AreEqual(1, gear.IconFrame.Height);
        Assert.AreEqual('Ī', gear.IconFrame.Chars[0, 1]);
        Assert.AreEqual('^', gear.IconFrame.Fore[0, 1]);
        var names = world.Player.Gear.Select(slot => slot.Name).ToList();
        Assert.AreEqual(names.IndexOf("Torch") + 1, names.IndexOf("Flashlight"));
        Assert.AreEqual(names.IndexOf("Flashlight") + 1, names.IndexOf("JetPack"));
    }

    [TestMethod]
    public async Task ShippedLampOil_RestsOnRightRoofAndRefillsUnselectedTorchOnlyWhenNeeded()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var oil = world.Objects.OfType<Collectable2D>().Single(item => item.Sprite.Name == "LampOil");
        var torch = world.Objects.OfType<Collectable2D>().Single(item => item.ContainerGearName == "Torch");
        var roof = world.Objects.Single(body => body.Sprite.Name == "Floor"
            && body.Left <= oil.Left && body.Right >= oil.Right && body.Top == oil.Bottom);
        Assert.AreEqual(CollectableType.Resource, oil.Type);
        Assert.AreEqual("Oil", oil.SupplyType);
        Assert.AreEqual(120, oil.SupplyAmount);
        Assert.AreEqual(MotionMode.Dynamic, oil.MotionMode);
        Assert.IsGreaterThan(world.WidthCells / 2.0, roof.Left);
        Assert.AreEqual(roof.Top, oil.Bottom);
        Assert.IsGreaterThanOrEqualTo(roof.Left, oil.Left);
        Assert.IsLessThanOrEqualTo(roof.Right, oil.Right);
        Assert.AreEqual('⁔', oil.Frame.Chars[0, 0]);
        Assert.AreEqual('♠', oil.Frame.Chars[1, 0]);
        Assert.AreEqual('U', oil.Frame.Back[1, 0]);

        Assert.AreEqual("Pickup", oil.CollectSoundName);
        var pickupSound = world.Sounds.Definitions.Single(sound => sound.Name == "Pickup");
        Assert.AreEqual("Sine", pickupSound.Wave);
        Assert.AreEqual(0.04, pickupSound.Volume);
        Assert.AreEqual(0.08, pickupSound.DurationSeconds);
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, oil);
        Assert.IsFalse(world.IsQueuedForRemoval(oil));
        Assert.IsEmpty(world.DrainPendingSounds());
        InteractionHandler.OnCollected(world, world.Player, torch);
        world.ApplyPendingRemovals();
        world.DrainPendingSounds();
        InteractionHandler.OnCollected(world, world.Player, oil);
        Assert.IsFalse(world.IsQueuedForRemoval(oil));
        Assert.IsEmpty(world.DrainPendingSounds());
        Assert.AreNotSame(world.Player.FindGear("Torch"), world.Player.SelectedGear);

        torch.Resource!.Consume(75);
        InteractionHandler.OnCollected(world, world.Player, oil);
        Assert.AreEqual(120, torch.Resource.Remaining);
        Assert.IsTrue(world.IsQueuedForRemoval(oil));
        Assert.AreEqual("Pickup", Assert.ContainsSingle(world.DrainPendingSounds()));
        Assert.IsFalse(torch.IsLightOn);
        torch.Resource.Consume(1);
        InteractionHandler.OnCollected(world, world.Player, oil);
        Assert.AreEqual(119, torch.Resource.Remaining);
        Assert.IsEmpty(world.DrainPendingSounds());
        world.ApplyPendingRemovals();
        Assert.DoesNotContain(oil, world.Objects);
    }

    [TestMethod]
    public async Task Action1_TogglesOnlyOnFreshPressAndReleaseDoesNotExtinguish()
    {
        var (world, torch, _) = await LoadAsync();
        var loop = new GameLoop(null!, null!, null!);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(GameLoop).GetField("_world", flags)!.SetValue(loop, world);
        var input = (InputState)typeof(GameLoop).GetField("_input", flags)!.GetValue(loop)!;
        var handle = typeof(GameLoop).GetMethod("HandleActionKeys", flags)!;
        input.KeyDown(input.Preset.Action1.Code);
        handle.Invoke(loop, null);
        Assert.IsTrue(torch.IsLightOn);
        Assert.AreEqual("on_carried_idle", world.Player.UpdateAttachedEquipment()!.Clip.Name);
        handle.Invoke(loop, null);
        Assert.IsTrue(torch.IsLightOn);
        input.KeyUp(input.Preset.Action1.Code);
        handle.Invoke(loop, null);
        Assert.IsTrue(torch.IsLightOn);
        input.KeyDown(input.Preset.Action1.Code);
        handle.Invoke(loop, null);
        Assert.IsFalse(torch.IsLightOn);
        Assert.AreEqual("off_carried_idle", world.Player.UpdateAttachedEquipment()!.Clip.Name);
    }

    [TestMethod]
    public async Task Consumption_OnlyWhileLit_DepletesAfterTwoMinutesAndRetainsRefillableItem()
    {
        var (world, torch, gear) = await LoadAsync();
        world.TickLights(10);
        Assert.AreEqual(120, torch.Resource!.Remaining);
        Assert.IsTrue(world.TryToggleLight());
        for (var second = 0; second < 119; second++)
        {
            world.TickLights(1);
        }
        Assert.AreEqual(1, torch.Resource.Remaining);
        Assert.IsTrue(torch.IsLightOn);
        world.TickLights(1);
        Assert.AreEqual(0, torch.Resource.Remaining);
        Assert.IsFalse(torch.IsLightOn);
        Assert.AreEqual(1, gear.Count);
        Assert.IsFalse(world.TryToggleLight());
        Assert.AreEqual("empty_carried_idle", world.Player.UpdateAttachedEquipment()!.Clip.Name);
        Assert.IsNull(torch.Frame.Light);

        var supply = new Collectable2D { SupplyType = "oil", SupplyAmount = 40 };
        supply.Spawn(torch.Sprite, "off", 0, Vector2D.Zero, CollectableType.Resource);
        InteractionHandler.OnCollected(world, world.Player, supply);
        Assert.IsTrue(world.IsQueuedForRemoval(supply));
        Assert.AreEqual(40, torch.Resource.Remaining);
        Assert.IsFalse(torch.IsLightOn);
        Assert.IsTrue(world.TryToggleLight());
    }

    [TestMethod]
    public async Task Refill_WhileLitPreservesFlameAndContinuesConsumingOil()
    {
        var (world, torch, _) = await LoadAsync();
        Assert.IsTrue(world.TryToggleLight());
        world.TickLights(20);
        var supply = new Collectable2D { SupplyType = "Oil", SupplyAmount = 120 };
        supply.Spawn(torch.Sprite, "off", 0, Vector2D.Zero, CollectableType.Resource);

        InteractionHandler.OnCollected(world, world.Player, supply);

        Assert.AreEqual(120, torch.Resource!.Remaining);
        Assert.IsTrue(world.IsQueuedForRemoval(supply));
        Assert.IsTrue(torch.IsLightOn);
        Assert.AreEqual("on_carried_idle", world.Player.UpdateAttachedEquipment()!.Clip.Name);
        world.TickLights(1);
        Assert.AreEqual(119, torch.Resource.Remaining);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Deselection_ExtinguishesAndReselectionDoesNotRelight(bool directSetter)
    {
        var (world, torch, gear) = await LoadAsync();
        Assert.IsTrue(world.TryToggleLight());
        var other = world.Player.FindGear("Key")!;
        if (directSetter)
        {
            world.Player.SelectedGear = other;
        }
        else
        {
            Assert.IsTrue(world.Player.TrySelectGear(other));
        }
        Assert.IsFalse(torch.IsLightOn);
        world.TickLights(5);
        Assert.AreEqual(120, torch.Resource!.Remaining);
        Assert.IsNull(world.Player.UpdateAttachedEquipment());
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        Assert.IsFalse(torch.IsLightOn);
        Assert.AreEqual("off_carried_idle", world.Player.UpdateAttachedEquipment()!.Clip.Name);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Drop_PreservesLightStateAndConsumesOnlyWhenLit(bool lit)
    {
        var (world, torch, gear) = await LoadAsync();
        if (lit)
        {
            Assert.IsTrue(world.TryToggleLight());
        }
        Assert.IsTrue(world.TryDropContainer());
        Assert.AreEqual(0, gear.Count);
        Assert.Contains(torch, world.Objects);
        Assert.AreEqual(MotionMode.Dynamic, torch.MotionMode);
        Assert.AreEqual(lit, torch.IsLightOn);
        Assert.AreEqual(lit ? "on" : "off", torch.Clip.Name);
        world.TickLights(5);
        Assert.AreEqual(lit ? 115 : 120, torch.Resource!.Remaining);
        Assert.AreEqual(lit, LightingRenderer.BuildFrame(world, new Camera(), 100, 25, 16, 32).Lights.Count > 0);
        if (lit)
        {
            world.TickLights(115);
            Assert.IsFalse(torch.IsLightOn);
            Assert.AreEqual("empty", torch.Clip.Name);
            Assert.IsNull(torch.Frame.Light);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task PickupOfLitDrop_KeepsBurningOnlyIfSlotIsSelected(bool selectOther)
    {
        var (world, torch, _) = await LoadAsync();
        Assert.IsTrue(world.TryToggleLight());
        Assert.IsTrue(world.TryDropContainer());
        if (selectOther)
        {
            world.Player.SelectedGear = world.Player.FindGear("Key");
        }
        torch.IsAwaitingSeparation = false;
        InteractionHandler.OnCollected(world, world.Player, torch);
        world.ApplyPendingRemovals();
        Assert.AreEqual(!selectOther, torch.IsLightOn);
        world.TickLights(3);
        Assert.AreEqual(selectOther ? 120 : 117, torch.Resource!.Remaining);
    }

    [TestMethod]
    public async Task Physics_LitTorchDoesNotThrustAndIsNotDoubleDrainedByRendering()
    {
        var (world, torch, _) = await LoadAsync();
        var (control, _, _) = await LoadAsync();
        var input = new InputState();
        input.KeyDown(input.Preset.Action1.Code);
        Assert.IsTrue(world.TryToggleLight());
        new PhysicsSystem().Step(world, input, 0.1);
        new PhysicsSystem().Step(control, input, 0.1);
        Assert.AreEqual(control.Player.Velocity, world.Player.Velocity);
        Assert.IsFalse(world.Player.IsEquipmentActive);
        Assert.IsTrue(torch.IsLightOn);
        Assert.AreEqual(119.9, torch.Resource!.Remaining, 1e-9);
        new AnimationSystem().Update(world, 0.1);
        LightingRenderer.BuildFrame(world, new Camera(), 100, 25, 16, 32);
        LightingRenderer.BuildFrame(world, new Camera(), 100, 25, 16, 32);
        Assert.AreEqual(119.9, torch.Resource.Remaining, 1e-9);
    }

    [TestMethod]
    public async Task FrozenTransition_PausesEquippedAndDroppedOilConsumption()
    {
        var (world, torch, _) = await LoadAsync();
        Assert.IsTrue(world.TryToggleLight());
        world.PendingTransition = PendingTransition.Death;
        world.TickLights(10);
        Assert.AreEqual(120, torch.Resource!.Remaining);
        world.PendingTransition = PendingTransition.None;
        Assert.IsTrue(world.TryDropContainer());
        world.PendingTransition = PendingTransition.EnterWorld;
        world.TickLights(10);
        Assert.AreEqual(120, torch.Resource.Remaining);
    }

    [TestMethod]
    public async Task CarryOver_PreservesOilAndLitStateWithSelectedSlot()
    {
        var (world, torch, _) = await LoadAsync();
        Assert.IsTrue(world.TryToggleLight());
        world.TickLights(15);
        var target = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        target.Player.CarryOverFrom(world.Player);
        Assert.AreSame(torch, target.Player.EquippedItem);
        Assert.IsTrue(torch.IsLightOn);
        Assert.AreEqual(105, torch.Resource!.Remaining);
        target.TickLights(1);
        Assert.AreEqual(104, torch.Resource.Remaining);
    }

    [TestMethod]
    [DataRow(-1, 0)]
    [DataRow(0, 1)]
    [DataRow(1, 2)]
    public async Task RegularPlayerSprite_DrawsTorchInFront(int direction, int fixtureX)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var torch = world.Objects.OfType<Collectable2D>().Single(item => item.ContainerGearName == "Torch");
        var platform = world.Objects.Single(body => body.Position.Equals(new Vector2D(54, 7)));
        InteractionHandler.OnCollected(world, world.Player, torch);
        world.ApplyPendingRemovals();
        world.Player.Position = new Vector2D(60, 4);
        world.Player.AddContact(ContactType.SurfaceBottom, platform);
        world.Player.MoveIntentX = direction;
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("Torch")!));
        Assert.AreEqual("Walk", world.Player.ResolvedPose);
        Assert.AreEqual("torch", torch.Sprite.Equipment!.PlayerArtwork);
        Assert.IsTrue(world.TryToggleLight());
        var glyphs = new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 }
            .BuildFrame(world, new Camera(), 100, 25);
        Assert.IsTrue(world.Player.IsEquipmentInFront);
        var head = glyphs.FindLastIndex(glyph => glyph.PixelX == 61 && glyph.PixelY == 4);
        var fixture = glyphs.FindLastIndex(glyph => glyph.Character == 'Ī' && glyph.PixelX == 60 + fixtureX && glyph.PixelY == 5);
        Assert.IsGreaterThanOrEqualTo(0, head);
        Assert.IsGreaterThan(head, fixture);
        world.Player.IsClimbing = true;
        world.Player.UpdatePose();
        world.Player.UpdateAttachedEquipment();
        Assert.AreEqual("Climb", world.Player.ResolvedPose);
        Assert.IsFalse(world.Player.IsEquipmentInFront);
    }

    [TestMethod]
    [DataRow("unlit")]
    [DataRow("lit")]
    [DataRow("empty")]
    public async Task AirborneTorch_UsesEditablePoseWithNormalJumpFacing(string state)
    {
        var (world, torch, _) = await LoadAsync();
        if (state == "lit")
        {
            Assert.IsTrue(world.TryToggleLight());
        }
        else if (state == "empty")
        {
            torch.Resource!.Consume(torch.Resource.Remaining);
        }
        foreach (var (intent, facing, suffix) in new[]
        {
            (-1, Facing.Left, "left"), (0, Facing.Idle, "idle"), (1, Facing.Right, "right"),
        })
        {
            world.Player.MoveIntentX = intent;
            world.Player.Velocity = new Vector2D(5, -2);
            world.Player.UpdatePose();
            Assert.AreEqual("Jump", world.Player.ResolvedPose);
            Assert.AreEqual(facing, world.Player.ResolvedFacing);
            Assert.AreEqual($"torch_jump_{suffix}", world.Player.Clip.Name);
            Assert.AreEqual(new Vector2D(3, 3), world.Player.Size);
            Assert.AreSame(torch, world.Player.UpdateAttachedEquipment());
            Assert.IsTrue(world.Player.IsEquipmentInFront);
            Assert.AreEqual(state == "empty" ? $"empty_carried_{suffix}"
                : state == "lit" ? $"on_carried_{suffix}" : $"off_carried_{suffix}", torch.Clip.Name);
        }
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear(Key2D.GearName)!));
        world.Player.UpdatePose();
        Assert.AreEqual("Jump", world.Player.ResolvedPose);
        Assert.AreEqual("jump_right", world.Player.Clip.Name);
    }

    [TestMethod]
    [DataRow("Walk", false)]
    [DataRow("Walk", true)]
    [DataRow("Climb", false)]
    [DataRow("Climb", true)]
    [DataRow("Shimmy", false)]
    [DataRow("Shimmy", true)]
    [DataRow("Jump", false)]
    [DataRow("Jump", true)]
    public async Task PoseLayering_PlacesTorchInFrontWhileUprightOrJumping(string pose, bool lit)
    {
        var (world, torch, _) = await LoadAsync();
        if (lit)
        {
            Assert.IsTrue(world.TryToggleLight());
        }
        var support = new StaticObject2D { ClimbStyle = pose == "Shimmy" ? ClimbStyle.Shimmy : ClimbStyle.Climb };
        if (pose == "Walk")
        {
            world.Player.AddContact(ContactType.SurfaceBottom, support);
        }
        world.Player.IsClimbing = pose is "Climb" or "Shimmy";
        if (world.Player.IsClimbing)
        {
            world.Player.AddContact(ContactType.Climbable, support);
        }
        world.Player.UpdatePose();
        Assert.AreEqual(pose, world.Player.ResolvedPose);
        Assert.AreEqual(Facing.Idle, world.Player.ResolvedFacing);
        Assert.AreSame(torch, world.Player.UpdateAttachedEquipment());
        Assert.AreEqual(pose is "Walk" or "Jump", world.Player.IsEquipmentInFront);
        Assert.AreEqual(lit ? "on_carried_idle" : "off_carried_idle", torch.Clip.Name);

        var glyphs = new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 }
            .BuildFrame(world, new Camera(), 100, 25);
        var fixture = glyphs.FindLastIndex(glyph => glyph.Character == 'Ī'
            && glyph.PixelX == torch.Position.X + 1 && glyph.PixelY == torch.Position.Y + 1);
        Assert.IsGreaterThanOrEqualTo(0, fixture);
        var playerCells = 0;
        for (var row = 0; row < world.Player.Frame.Height; row++)
        {
            for (var col = 0; col < world.Player.Frame.Width; col++)
            {
                var character = world.Player.Frame.Chars[row, col];
                if (character == world.Player.Sprite.EmptyChar)
                {
                    continue;
                }
                var playerGlyph = glyphs.FindLastIndex(glyph => glyph.Character == character
                    && glyph.PixelX == world.Player.Position.X + col && glyph.PixelY == world.Player.Position.Y + row);
                Assert.IsGreaterThanOrEqualTo(0, playerGlyph);
                Assert.AreEqual(pose is "Walk" or "Jump", fixture > playerGlyph);
                playerCells++;
            }
        }
        Assert.IsGreaterThan(0, playerCells);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MovementPermissions_BlockCrawlHangClamberAndSwimEvenWhenEmpty(bool empty)
    {
        var (world, torch, _) = await LoadAsync();
        if (empty)
        {
            torch.Resource!.Consume(torch.Resource.Remaining);
        }
        foreach (var movement in new[] { "Walk", "Jump", "Climb" })
        {
            Assert.IsTrue(world.Player.AllowsMovement(movement), movement);
        }
        foreach (var movement in new[] { "Crawl", "Hang", "Clamber", "Swim" })
        {
            Assert.IsFalse(world.Player.AllowsMovement(movement), movement);
        }
        var input = new InputState();
        world.Player.AddContact(ContactType.SurfaceBottom, new StaticObject2D());
        input.KeyDown(input.Preset.MoveDown.Code);
        new PhysicsSystem().Step(world, input, 0);
        Assert.AreEqual("Walk", world.Player.Stance);
        Assert.AreSame(torch, world.Player.EquippedItem);

        world.Player.RemoveContact(ContactType.SurfaceBottom);
        world.Player.IsTouchingHangable = true;
        input.KeyUp(input.Preset.MoveDown.Code);
        input.KeyDown(input.Preset.MoveUp.Code);
        new PhysicsSystem().Step(world, input, 0);
        Assert.IsFalse(world.Player.IsHanging);
        Assert.IsFalse(world.Player.IsClambering);
        Assert.AreEqual("Walk", world.Player.Stance);

        world.Player.IsTouchingHangable = false;
        world.Player.CurrentMedium = world.Materials.Get("Water");
        new PhysicsSystem().Step(world, input, 0);
        Assert.IsFalse(world.Player.IsSwimming);
        Assert.AreSame(torch, world.Player.EquippedItem);
    }

    [TestMethod]
    [DataRow("Crawl")]
    [DataRow("Hang")]
    [DataRow("Clamber")]
    [DataRow("Swim")]
    public async Task IncompatibleMovement_RefusesTorchSelection(string movement)
    {
        var (world, torch, gear) = await LoadAsync();
        var other = world.Player.FindGear(Key2D.GearName)!;
        Assert.IsTrue(world.Player.TrySelectGear(other));
        world.Player.Stance = movement is "Crawl" or "Clamber" ? "Crawl" : "Walk";
        world.Player.IsSwimming = movement == "Swim";
        world.Player.IsHanging = movement is "Hang" or "Clamber";
        if (movement == "Crawl")
        {
            world.Player.AddContact(ContactType.SurfaceBottom, new StaticObject2D());
        }
        Assert.IsFalse(world.Player.TrySelectGear(gear));
        Assert.AreSame(other, world.Player.SelectedGear);
        Assert.IsNull(world.Player.EquippedItem);
        Assert.AreEqual(1, gear.Count);
        Assert.IsTrue(gear.TryPeek(out var stored));
        Assert.AreSame(torch, stored);
    }

    private sealed class InvalidLightProvider(string original, string replacement) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            return text is not null && relativePath.EndsWith("Torch_settings.ini", StringComparison.Ordinal)
                ? text.Replace(original, replacement, StringComparison.Ordinal) : text;
        }
    }

    [TestMethod]
    [DataRow("ConsumptionPerSecond = 1", "ConsumptionPerSecond = 0", "ConsumptionPerSecond")]
    [DataRow("ConsumptionPerSecond = 1", "ConsumptionPerSecond = -1", "ConsumptionPerSecond")]
    [DataRow("ConsumptionPerSecond = 1", "ConsumptionPerSecond = NaN", "ConsumptionPerSecond")]
    [DataRow("ConsumptionPerSecond = 1", "ConsumptionPerSecond = Infinity", "ConsumptionPerSecond")]
    [DataRow("WorldOnClip = on", "WorldOnClip = ", "WorldOnClip")]
    [DataRow("ActiveClip = on", "", "ActiveClip")]
    [DataRow("EmptyClip = empty", "", "EmptyClip")]
    [DataRow("InactiveClip = off", "InactiveClip = off\nEmptyCarriedClip = ", "EmptyCarriedClip")]
    [DataRow("[Resource]", "[UnusedResource]", "EmptyClip")]
    [DataRow("[Physics]", "[Capability.Healing]\nHealthPerResource = 1\n[Physics]", "cannot combine")]
    public async Task InvalidLightCapability_IsRejected(string original, string replacement, string expectedError)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => new SpriteLoader(
            new InvalidLightProvider(original, replacement)).LoadAsync("Light/Torch", ["off"], null));
        Assert.Contains(expectedError, error.Message);
    }

    [TestMethod]
    public async Task DefaultWallFixture_UsesDefaultBulbColorAndKeepsFlickeringLightCenteredBelowSteelCap()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/WallLamp", ["on", "off"], null);
        var off = Assert.ContainsSingle(sprite.GetClip("off").Frames);
        Assert.IsNull(off.Light);
        Assert.AreEqual(' ', off.Fore[1, 0]);
        Assert.AreEqual('⊙', off.Chars[1, 0]);
        Assert.AreEqual('U', off.Fore[0, 0]);
        Assert.AreEqual('U', off.Fore[2, 0]);
        var clip = sprite.GetClip("on");
        Assert.HasCount(2, clip.Frames);
        Assert.AreEqual(0.18, clip.FrameDurationSeconds);
        Assert.AreEqual(AnimationMode.Loop, clip.AnimationMode);
        for (var index = 0; index < clip.Frames.Count; index++)
        {
            var frame = clip.Frames[index];
            Assert.AreEqual(3, frame.Width);
            Assert.AreEqual(3, frame.Height);
            Assert.AreEqual('⁔', frame.Chars[0, 0]);
            Assert.AreEqual('⊙', frame.Chars[1, 0]);
            Assert.AreEqual('˘', frame.Chars[2, 0]);
            Assert.AreEqual('U', frame.Fore[0, 0]);
            Assert.AreEqual(' ', frame.Fore[1, 0]);
            Assert.AreEqual('U', frame.Fore[2, 0]);
            Assert.IsNotNull(frame.Light);
            Assert.AreEqual((byte)(index == 0 ? 10 : 9),
                frame.Light[1 - sprite.LightOffsetY, -sprite.LightOffsetX]);
            for (var row = 0; row < 3; row++)
            {
                for (var col = 1; col < 3; col++)
                {
                    Assert.AreEqual(' ', frame.Chars[row, col]);
                    Assert.AreEqual(' ', frame.Fore[row, col]);
                }
            }
        }
        var fixture = new StaticObject2D();
        fixture.Spawn(sprite, "on", 0, Vector2D.Zero);
        Assert.AreEqual('Z', sprite.DefaultForeColor);
        Assert.IsTrue(fixture.AdvanceAnimation(0.18));
        Assert.AreEqual(' ', fixture.Frame.Fore[1, 0]);
        Assert.IsTrue(fixture.AdvanceAnimation(0.18));
        Assert.AreEqual(' ', fixture.Frame.Fore[1, 0]);
    }

    [TestMethod]
    public async Task ArtworkAndColorFrames_KeepCarriedPaddingAndCompactWorldClips()
    {
        var folder = Path.Combine(DiskAssetFileProvider.WwwRoot, "Assets", "Global", "Sprites", "Light", "Torch");
        var files = Directory.GetFiles(folder, "*.txt").Where(path => !path.EndsWith("_light.txt", StringComparison.Ordinal)).ToList();
        Assert.IsNotEmpty(files);
        foreach (var file in files)
        {
            foreach (var row in File.ReadAllLines(file))
            {
                if (row != "//end" && row.Length != 0)
                {
                    var expectedWidth = file.Contains("_carried_", StringComparison.Ordinal)
                        || Path.GetFileName(file).StartsWith("Torch_icon_", StringComparison.Ordinal) ? 3 : 1;
                    Assert.AreEqual(expectedWidth, row.Length, Path.GetFileName(file));
                }
            }
        }
        var clips = files.Where(path => path.EndsWith("_characters.txt", StringComparison.Ordinal))
            .Select(path => Path.GetFileName(path)["Torch_".Length..^"_characters.txt".Length]).ToArray();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/Torch", clips, null);
        foreach (var clip in clips)
        {
            foreach (var frame in sprite.GetClip(clip).Frames)
            {
                Assert.AreEqual(clip.Contains("_carried_", StringComparison.Ordinal) || clip == "icon" ? 3 : 1, frame.Width, clip);
                Assert.AreEqual(frame.Width, frame.Fore.GetLength(1), clip);
                Assert.AreEqual(frame.Width, frame.Back.GetLength(1), clip);
            }
        }
        var icon = Assert.ContainsSingle(sprite.GetClip("icon").Frames);
        Assert.AreEqual(' ', icon.Chars[0, 0]);
        Assert.AreEqual('Ī', icon.Chars[0, 1]);
        Assert.AreEqual(' ', icon.Chars[0, 2]);
        Assert.AreEqual('^', icon.Fore[0, 1]);
    }

    [TestMethod]
    [DataRow("off")]
    [DataRow("on")]
    [DataRow("empty")]
    public async Task DroppedTorch_CentersVisibleArtworkForEveryFacingAndState(string state)
    {
        foreach (var intent in new[] { -1, 0, 1 })
        {
            var (world, torch, _) = await LoadAsync();
            world.Player.MoveIntentX = intent;
            world.Player.UpdatePose();
            if (state == "on")
            {
                Assert.IsTrue(world.TryToggleLight());
            }
            else if (state == "empty")
            {
                torch.Resource!.Consume(torch.Resource.Remaining);
            }
            world.Player.UpdateAttachedEquipment();
            Assert.AreEqual(3, torch.Frame.Width);
            var playerCenterX = world.Player.Position.X + world.Player.Size.X / 2;
            Assert.IsTrue(world.TryDropContainer());
            Assert.AreEqual(state, torch.Clip.Name);
            Assert.AreEqual(new Vector2D(1, 2), torch.Size);
            Assert.AreEqual(playerCenterX, torch.Position.X + 0.5);
            Assert.AreEqual(world.Player.Velocity, torch.Velocity);
            foreach (var frame in torch.Clip.Frames)
            {
                Assert.AreEqual('Ī', frame.Chars[1, 0]);
                if (state == "on")
                {
                    Assert.AreEqual((byte)(frame.Chars[0, 0] == '♣' ? 10 : 9),
                        frame.Light![-torch.Sprite.LightOffsetY, -torch.Sprite.LightOffsetX]);
                }
            }
        }
    }

    [TestMethod]
    [DataRow("left", 0)]
    [DataRow("idle", 1)]
    [DataRow("right", 2)]
    public async Task FacingVariants_AlignUnlitLitAndEmptyFixturesWithWholeLightMasks(string facing, int column)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/Torch",
            [$"off_carried_{facing}", $"empty_carried_{facing}", $"on_carried_{facing}", "on"], null);
        foreach (var clipName in new[] { $"off_carried_{facing}", $"empty_carried_{facing}" })
        {
            var frame = Assert.ContainsSingle(sprite.GetClip(clipName).Frames);
            Assert.AreEqual('Ī', frame.Chars[1, column], clipName);
            Assert.AreEqual(clipName.Contains("empty", StringComparison.Ordinal) ? '1' : ' ', frame.Fore[1, column], clipName);
            Assert.IsNull(frame.Light);
            for (var x = 0; x < 3; x++)
            {
                Assert.AreEqual(' ', frame.Chars[0, x], clipName);
                Assert.AreEqual(x == column ? 'Ī' : ' ', frame.Chars[1, x], clipName);
            }
        }
        var lit = sprite.GetClip($"on_carried_{facing}");
        Assert.HasCount(2, lit.Frames);
        for (var index = 0; index < lit.Frames.Count; index++)
        {
            var frame = lit.Frames[index];
            Assert.AreEqual(index == 0 ? '♣' : '♠', frame.Chars[0, column]);
            Assert.AreEqual('Ī', frame.Chars[1, column]);
            Assert.AreEqual(index == 0 ? 'N' : 'M', frame.Fore[0, column]);
            Assert.AreEqual('X', frame.Fore[1, column]);
            var light = frame.Light;
            var worldLight = sprite.GetClip("on").Frames[index].Light;
            Assert.IsNotNull(light);
            Assert.IsNotNull(worldLight);
            Assert.AreEqual(worldLight.GetLength(0), light.GetLength(0));
            Assert.AreEqual(worldLight.GetLength(1) + column, light.GetLength(1));
            Assert.AreEqual((byte)(index == 0 ? 10 : 9), light[-sprite.LightOffsetY, column - sprite.LightOffsetX]);
            for (var row = 0; row < light.GetLength(0); row++)
            {
                for (var x = 0; x < light.GetLength(1); x++)
                {
                    Assert.AreEqual(x < column ? (byte)0 : worldLight[row, x - column], light[row, x],
                        $"{facing}, frame {index}, row {row}, column {x}");
                }
            }
        }
    }

    [TestMethod]
    public async Task FacingArtKeepsMaskCenteredOnFlame_AndLightFollowsPlayer()
    {
        var (world, torch, _) = await LoadAsync();
        Assert.IsTrue(world.TryToggleLight());
        foreach (var (facing, x) in new[] { ("left", 0), ("idle", 1), ("right", 2) })
        {
            var off = torch.Sprite.GetClip($"off_carried_{facing}").Frames[0];
            var clip = torch.Sprite.GetClip($"on_carried_{facing}");
            Assert.AreEqual('Ī', off.Chars[1, x]);
            Assert.IsNull(off.Light);
            Assert.HasCount(2, clip.Frames);
            Assert.AreEqual(0.18, clip.FrameDurationSeconds);
            for (var index = 0; index < clip.Frames.Count; index++)
            {
                var frame = clip.Frames[index];
                Assert.AreEqual(index == 0 ? '♣' : '♠', frame.Chars[0, x]);
                Assert.AreEqual('Ī', frame.Chars[1, x]);
                Assert.IsNotNull(frame.Light);
                Assert.AreEqual(index == 0 ? 10 : 9, frame.Light[-torch.Sprite.LightOffsetY, x - torch.Sprite.LightOffsetX]);
            }
        }
        var originalPosition = world.Player.Position;
        var original = LightingRenderer.BuildFrame(world, new Camera(), 100, 25, 1, 1).Lights;
        world.Player.Position += new Vector2D(5, 0);
        var moved = LightingRenderer.BuildFrame(world, new Camera(), 100, 25, 1, 1).Lights;
        Assert.AreEqual(original.Sum(light => light.Lighting), moved.Sum(light => light.Lighting), 1e-9);
        Assert.AreEqual(original.Min(light => light.X) + 5, moved.Min(light => light.X), 1e-9);
        Assert.AreEqual(originalPosition.X + 5, torch.Position.X);
    }
}
