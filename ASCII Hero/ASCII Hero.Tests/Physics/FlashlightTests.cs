using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class FlashlightTests
{
    private sealed class PlacementProvider(string options) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();
        public async Task<string?> TryReadTextAsync(string path)
        {
            var text = await _disk.TryReadTextAsync(path);
            return text is not null && path.EndsWith("IndustrialWorld_objects.ini", StringComparison.Ordinal)
                ? text.Replace("InitialState = Off", string.Empty, StringComparison.Ordinal)
                    .Replace("CollectSound = TorchPickup", string.Empty, StringComparison.Ordinal)
                    .Replace("DropSound = TorchDrop", string.Empty, StringComparison.Ordinal)
                    .Replace("Facing = Idle", options, StringComparison.Ordinal)
                : text;
        }
    }

    [TestMethod]
    [DataRow("", "off_idle", false)]
    [DataRow("Facing = Left\nInitialState = On", "on_left", true)]
    [DataRow("Facing = Right\nInitialState = On", "on_right", true)]
    [DataRow("Facing = Idle\nInitialState = On", "on_idle", true)]
    [DataRow("Facing = Right\nInitialState = Off", "off_right", false)]
    [DataRow("Facing = left\nInitialState = on", "on_left", true)]
    public async Task GearPlacement_InitializesFacingAndLightState(string options, string clip, bool on)
    {
        var world = await World2D.LoadAsync(new PlacementProvider(options), "IndustrialWorld");
        var item = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(body => body.ContainerGearName == "Flashlight"));
        Assert.AreEqual(clip, item.Clip.Name);
        Assert.AreEqual(on, item.IsLightOn);
        world.TickLights(1);
        Assert.AreEqual(on ? 239 : 240, item.Resource!.Remaining);
    }

    [TestMethod]
    [DataRow("Facing = Up", "Facing")]
    [DataRow("Facing = 1", "Facing")]
    [DataRow("Facing = Left, Right", "Facing")]
    [DataRow("Kind = StaticObject\nFacing = Right", "Facing")]
    [DataRow("Asset = Light/WallLamp\nFacing = Idle", "Facing")]
    [DataRow("Asset = Light/WallLamp\nInitialState = On", "InitialState")]
    [DataRow("InitialState = Maybe", "InitialState")]
    public async Task GearPlacement_RejectsInvalidOptions(string options, string key)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            World2D.LoadAsync(new PlacementProvider(options), "IndustrialWorld"));
        Assert.Contains(key, error.Message);
    }

    [TestMethod]
    public async Task IndustrialFlashlight_IsOnPlatformAndCanBePickedUpAndToggled()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        var flashlight = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(item => item.ContainerGearName == "Flashlight"));
        var platform = world.Objects.Single(body => body.Position.Equals(new Vector2D(54, 7)));
        var gear = world.Player.FindGear("Flashlight")!;
        Assert.AreEqual(new Vector2D(60, 6), flashlight.Position);
        Assert.AreEqual(platform.Top, flashlight.Bottom);
        Assert.AreEqual(CollectableType.Container, flashlight.Type);
        Assert.AreEqual("Battery", flashlight.Sprite.Resource!.ResourceType);
        Assert.AreEqual(ResourceDisplay.Percent, flashlight.Sprite.Resource.Display);
        Assert.AreEqual(240, flashlight.Resource!.Remaining);
        Assert.IsFalse(flashlight.IsLightOn);
        Assert.AreEqual("off_idle", flashlight.Clip.Name);
        Assert.AreEqual('▪', flashlight.Frame.Chars[0, 0]);
        Assert.AreEqual('▪', gear.IconFrame!.Chars[0, 0]);
        Assert.AreEqual('^', gear.IconFrame.Fore[0, 0]);

        world.Objects.RemoveAll(body => body != world.Player && body != flashlight);
        world.Player.Position = new Vector2D(59, 5);
        new CollisionSystem().Resolve(world, 1.0 / 60);
        world.ApplyPendingRemovals();
        Assert.AreEqual(1, gear.Count);
        Assert.DoesNotContain(flashlight, world.Objects);
        Assert.IsTrue(world.Player.TrySelectGear(gear));
        Assert.AreSame(flashlight, world.Player.EquippedItem);

        var loop = new GameLoop(null!, null!, null!);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(GameLoop).GetField("_world", flags)!.SetValue(loop, world);
        var input = (InputState)typeof(GameLoop).GetField("_input", flags)!.GetValue(loop)!;
        var handle = typeof(GameLoop).GetMethod("HandleActionKeys", flags)!;
        input.KeyDown(input.Preset.Action1.Code);
        handle.Invoke(loop, null);
        Assert.IsTrue(flashlight.IsLightOn);
        handle.Invoke(loop, null);
        Assert.IsTrue(flashlight.IsLightOn);
        input.KeyUp(input.Preset.Action1.Code);
        handle.Invoke(loop, null);
        Assert.IsTrue(flashlight.IsLightOn);
        input.KeyDown(input.Preset.Action1.Code);
        handle.Invoke(loop, null);
        Assert.IsFalse(flashlight.IsLightOn);
        world.TickLights(10);
        Assert.AreEqual(240, flashlight.Resource.Remaining);
    }

    [TestMethod]
    [DataRow("Torch", "AncientWorld", "off")]
    [DataRow("Torch", "AncientWorld", "on")]
    [DataRow("Torch", "AncientWorld", "empty")]
    [DataRow("Flashlight", "IndustrialWorld", "off")]
    [DataRow("Flashlight", "IndustrialWorld", "on")]
    [DataRow("Flashlight", "IndustrialWorld", "empty")]
    public async Task CarriedLight_WalkUsesCustomIdleAndNormalDirectionalClips(string gearName, string worldName, string state)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        var item = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>()
            .Where(body => body.ContainerGearName == gearName));
        InteractionHandler.OnCollected(world, world.Player, item);
        world.ApplyPendingRemovals();
        var support = world.Objects.Single(body => body.Position.Equals(new Vector2D(54, 7)));
        world.Player.AddContact(ContactType.SurfaceBottom, support);
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear(gearName)!));
        if (state == "on")
        {
            Assert.IsTrue(world.TryToggleLight());
        }
        else if (state == "empty")
        {
            item.Resource!.Consume(item.Resource.Remaining);
        }
        var prefix = gearName.ToLowerInvariant();
        foreach (var (intent, suffix) in new[] { (0, "idle"), (-1, "left"), (1, "right") })
        {
            world.Player.MoveIntentX = intent;
            world.Player.UpdatePose();
            Assert.AreEqual("Walk", world.Player.ResolvedPose);
            var expectedClip = suffix == "idle" ? $"{prefix}_walk_idle" : $"walk_{suffix}";
            Assert.AreSame(world.Player.Sprite.GetClip(expectedClip), world.Player.Clip);
            Assert.AreEqual(new Vector2D(3, 3), world.Player.Size);
            Assert.AreSame(item, world.Player.UpdateAttachedEquipment());
            Assert.IsTrue(world.Player.IsEquipmentInFront);
            Assert.AreEqual("Step", world.Player.Sprite.PoseSounds[world.Player.ResolvedPose]);
        }
        world.DrainPendingSounds();
        world.Player.Velocity = new Vector2D(2.4, 0);
        var animation = new AnimationSystem();
        animation.Update(world, 1);
        Assert.AreSame(world.Player.Clip.Frames[1], world.Player.Frame);
        Assert.AreEqual("Step", Assert.ContainsSingle(world.DrainPendingSounds()));
        world.Player.MoveIntentX = 0;
        world.Player.Velocity = Vector2D.Zero;
        world.Player.UpdatePose();
        animation.Update(world, 1);
        Assert.IsEmpty(world.DrainPendingSounds());
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("Key")!));
        world.Player.UpdatePose();
        Assert.AreEqual("Walk", world.Player.ResolvedPose);
        Assert.AreEqual("walk_idle", world.Player.Clip.Name);
    }

    [TestMethod]
    [DataRow("off")]
    [DataRow("on")]
    [DataRow("empty")]
    public async Task AirborneFlashlight_UsesIndependentPlayerClips(string state)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        var flashlight = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>()
            .Where(item => item.ContainerGearName == "Flashlight"));
        InteractionHandler.OnCollected(world, world.Player, flashlight);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("Flashlight")!));
        if (state == "on")
        {
            Assert.IsTrue(world.TryToggleLight());
        }
        else if (state == "empty")
        {
            flashlight.Resource!.Consume(flashlight.Resource.Remaining);
        }
        foreach (var (intent, facing, suffix) in new[]
        {
            (-1, Facing.Left, "left"), (0, Facing.Idle, "idle"), (1, Facing.Right, "right")
        })
        {
            world.Player.MoveIntentX = intent;
            world.Player.Velocity = new Vector2D(5, -2);
            world.Player.UpdatePose();
            Assert.AreEqual("Jump", world.Player.ResolvedPose);
            Assert.AreEqual(facing, world.Player.ResolvedFacing);
            Assert.AreEqual($"flashlight_jump_{suffix}", world.Player.Clip.Name);
            Assert.AreNotSame(world.Player.Sprite.GetClip($"torch_jump_{suffix}"), world.Player.Clip);
            Assert.AreEqual(new Vector2D(3, 3), world.Player.Size);
            Assert.AreSame(flashlight, world.Player.UpdateAttachedEquipment());
            Assert.IsTrue(world.Player.IsEquipmentInFront);
            Assert.AreEqual($"{state}_carried_{suffix}", flashlight.Clip.Name);
        }
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("Key")!));
        world.Player.UpdatePose();
        Assert.AreEqual("Jump", world.Player.ResolvedPose);
        Assert.AreEqual("jump_right", world.Player.Clip.Name);
    }

    [TestMethod]
    [DataRow("Torch", "AncientWorld", -1)]
    [DataRow("Torch", "AncientWorld", 0)]
    [DataRow("Torch", "AncientWorld", 1)]
    [DataRow("JetPack", "Throwables", -1)]
    [DataRow("JetPack", "Throwables", 0)]
    [DataRow("JetPack", "Throwables", 1)]
    public async Task DroppedGear_WithoutVariantsKeepsBaseWorldClip(string gearName, string worldName, int intent)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        var item = world.Objects.OfType<Collectable2D>().First(body => body.ContainerGearName == gearName);
        var originalClip = item.Clip;
        InteractionHandler.OnCollected(world, world.Player, item);
        world.ApplyPendingRemovals();
        world.Objects.RemoveAll(body => body != world.Player);
        world.Player.Position = new Vector2D(30, 8);
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear(gearName)!));
        world.Player.MoveIntentX = intent;
        world.Player.UpdatePose();
        Assert.IsTrue(world.TryDropContainer());
        Assert.AreSame(originalClip, item.Clip);
        item.Resource!.Consume(item.Resource.Remaining);
        item.ShowWorldClip();
        Assert.AreEqual(item.Sprite.Resource!.EmptyClip, item.Clip.Name);
    }

    [TestMethod]
    [DataRow(-1, "on_left", "off_left", "empty_left")]
    [DataRow(0, "on_idle", "off_idle", "empty_idle")]
    [DataRow(1, "on_right", "off_right", "empty_right")]
    public async Task DroppedFlashlight_RetainsFacingAcrossLightAndResourceStates(int intent, string litClip, string offClip, string emptyClip)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        var item = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(body => body.ContainerGearName == "Flashlight"));
        InteractionHandler.OnCollected(world, world.Player, item);
        world.ApplyPendingRemovals();
        world.Player.Position = new Vector2D(60, 4);
        world.Player.AddContact(ContactType.SurfaceBottom, world.Objects.Single(body => body.Position.Equals(new Vector2D(54, 7))));
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("Flashlight")!));
        world.Player.MoveIntentX = intent;
        world.Player.UpdatePose();
        Assert.IsTrue(world.TryToggleLight());
        Assert.IsTrue(world.TryDropContainer());
        Assert.AreEqual(litClip, item.Clip.Name);
        Assert.AreEqual(intent == 0 ? '▪' : '▬', item.Frame.Chars[0, 0]);
        Assert.AreEqual(world.Player.Position.X + world.Player.Size.X / 2, item.Position.X + 0.5);
        var lights = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Lights;
        Assert.IsNotEmpty(lights);
        if (intent == 0)
        {
            Assert.IsTrue(lights.Any(rect => rect.X < item.Position.X));
            Assert.IsTrue(lights.Any(rect => rect.X > item.Position.X));
            Assert.IsTrue(lights.All(rect => rect.Height == 1));
        }
        else
        {
            Assert.IsTrue(lights.All(rect => intent < 0 ? rect.X <= item.Position.X : rect.X >= item.Position.X));
        }
        item.SetLightOn(false);
        Assert.AreEqual(offClip, item.Clip.Name);
        item.SetLightOn(true);
        Assert.AreEqual(litClip, item.Clip.Name);
        item.TickLight(239);
        Assert.AreEqual(1, item.Resource!.Remaining);
        Assert.IsTrue(item.IsLightOn);
        item.TickLight(1);
        Assert.AreEqual(0, item.Resource.Remaining);
        Assert.IsFalse(item.IsLightOn);
        Assert.AreEqual(emptyClip, item.Clip.Name);
    }

    [TestMethod]
    public async Task CarriedFlashlight_TracksFacingAndBattery_AndDropKeepsItLit()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        var flashlight = world.Objects.OfType<Collectable2D>().Single(item => item.ContainerGearName == "Flashlight");
        var platform = world.Objects.Single(body => body.Position.Equals(new Vector2D(54, 7)));
        InteractionHandler.OnCollected(world, world.Player, flashlight);
        world.ApplyPendingRemovals();
        world.Player.Position = new Vector2D(60, 4);
        world.Player.AddContact(ContactType.SurfaceBottom, platform);
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("Flashlight")!));
        Assert.IsTrue(world.TryToggleLight());

        foreach (var (intent, suffix, glyphX, farX) in new[] { (-1, "left", 60, 48), (0, "idle", 61, 59), (1, "right", 62, 74) })
        {
            world.Player.MoveIntentX = intent;
            world.Player.UpdatePose();
            Assert.AreSame(flashlight, world.Player.UpdateAttachedEquipment());
            Assert.AreEqual($"on_carried_{suffix}", flashlight.Clip.Name);
            Assert.AreEqual(suffix == "idle" ? '▪' : '▬', flashlight.Frame.Chars[1, glyphX - 60]);
            flashlight.AdvanceAnimation(0.12);
            var lights = LightingRenderer.BuildFrame(world, new Camera(), 100, 25, 1, 1).Lights;
            var center = Assert.ContainsSingle(lights.Where(rect => rect.X == glyphX && rect.Y == 5));
            Assert.AreEqual(suffix == "idle" ? -100 : -75, center.Lighting);
            Assert.AreEqual(suffix == "idle" ? 1 : 0.5, center.Height);
            Assert.AreEqual(suffix == "idle" ? -10 : -7.5,
                Assert.ContainsSingle(lights.Where(rect => rect.X == farX && rect.Y == 2)).Lighting);
        }

        world.TickLights(20);
        Assert.AreEqual(220, flashlight.Resource!.Remaining);
        Assert.IsTrue(world.TryDropContainer());
        Assert.IsTrue(flashlight.IsLightOn);
        Assert.AreEqual("on_right", flashlight.Clip.Name);
        Assert.Contains(flashlight, world.Objects);
        world.TickLights(220);
        Assert.AreEqual(0, flashlight.Resource.Remaining);
        Assert.IsFalse(flashlight.IsLightOn);
        Assert.AreEqual("empty_right", flashlight.Clip.Name);
        Assert.IsNull(flashlight.Frame.Light);
    }
}
