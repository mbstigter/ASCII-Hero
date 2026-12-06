using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class FlashlightAssetTests
{
    [TestMethod]
    public async Task Flashlight_UsesSingleSilverGlyphAndMirroredDirectionalBeams()
    {
        var provider = new DiskAssetFileProvider();
        var sprite = await new SpriteLoader(provider).LoadAsync("Light/Flashlight", ["off", "on_left", "on_right"], null);
        Assert.AreEqual('2', sprite.DefaultForeColor);
        Assert.AreEqual(-12, sprite.LightOffsetX);
        Assert.AreEqual(-3, sprite.LightOffsetY);
        foreach (var clipName in new[] { "off", "on_left", "on_right" })
        {
            var frame = Assert.ContainsSingle(sprite.GetClip(clipName).Frames);
            Assert.AreEqual(1, frame.Width);
            Assert.AreEqual(1, frame.Height);
            Assert.AreEqual('▬', frame.Chars[0, 0]);
        }
        Assert.IsNull(sprite.GetClip("off").Frames[0].Light);

        var world = await World2D.LoadAsync(provider, "AncientWorld", subWorld: 1);
        world.Objects.Clear();
        var flashlight = new StaticObject2D();
        flashlight.Spawn(sprite, "on_left", 0, new Vector2D(25, 8));
        world.Objects.Add(flashlight);
        var camera = new Camera();
        var left = LightingRenderer.BuildFrame(world, camera, 60, 20, 1, 1).Lights
            .ToDictionary(rectangle => (rectangle.X, rectangle.Y));
        flashlight.SetClip("on_right");
        var right = LightingRenderer.BuildFrame(world, camera, 60, 20, 1, 1).Lights
            .ToDictionary(rectangle => (rectangle.X, rectangle.Y));

        Assert.IsNotEmpty(left);
        Assert.HasCount(left.Count, right);
        foreach (var (position, rectangle) in left)
        {
            Assert.IsLessThanOrEqualTo(25, position.X);
            Assert.IsTrue(right.TryGetValue((50 - position.X, position.Y), out var mirrored));
            Assert.AreEqual(rectangle.Lighting, mirrored.Lighting);
        }
        Assert.IsTrue(right.Keys.All(position => position.X >= 25));
        Assert.AreEqual(-75, left[(25, 8)].Lighting);
        Assert.AreEqual(-75, right[(25, 8)].Lighting);
        Assert.AreEqual(-7.5, left[(13, 5)].Lighting);
        Assert.AreEqual(-7.5, right[(37, 5)].Lighting);

        flashlight.SetClip("off");
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 60, 20, 1, 1).Lights);
    }

    [TestMethod]
    [DataRow("off")]
    [DataRow("on")]
    [DataRow("empty")]
    public async Task FlashlightCarriedClips_KeepGlyphPositionAcrossStates(string state)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/Flashlight", ["icon"], null);
        foreach (var (facing, column, glyph) in new[] { ("left", 0, '▬'), ("idle", 1, '▪'), ("right", 2, '▬') })
        {
            var clip = sprite.GetClip($"{state}_carried_{facing}");
            Assert.HasCount(state == "on" && facing != "idle" ? 3 : 1, clip.Frames);
            foreach (var frame in clip.Frames)
            {
                Assert.AreEqual(glyph, frame.Chars[1, column]);
                Assert.AreEqual(state == "empty" ? '1' : ' ', frame.Fore[1, column]);
                Assert.AreEqual(state == "on", frame.Light is not null);
            }
            Assert.AreEqual(facing != "idle", clip.VerticalSmoothing);
        }
    }

    [TestMethod]
    [DataRow("off")]
    [DataRow("on")]
    [DataRow("empty")]
    public async Task WorldFacingClips_UseCompactArtworkAndStateAppropriateLighting(string state)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/Flashlight", ["off"], null);
        foreach (var facing in new[] { "idle", "left", "right" })
        {
            var clip = sprite.GetClip($"{state}_{facing}");
            var frame = Assert.ContainsSingle(clip.Frames);
            Assert.AreEqual(1, frame.Width);
            Assert.AreEqual(1, frame.Height);
            Assert.AreEqual(facing == "idle" ? '▪' : '▬', frame.Chars[0, 0]);
            Assert.AreEqual(state == "empty" ? '1' : ' ', frame.Fore[0, 0]);
            Assert.AreEqual(state == "on", frame.Light is not null);
            Assert.AreEqual(facing != "idle", clip.VerticalSmoothing);
            if (state == "on" && facing == "idle")
            {
                Assert.IsFalse(sprite.GetClip("on").VerticalSmoothing);
                var baseMask = sprite.GetClip("on").Frames[0].Light!;
                var mask = frame.Light!;
                Assert.AreEqual(baseMask.GetLength(0), mask.GetLength(0));
                Assert.AreEqual(baseMask.GetLength(1), mask.GetLength(1));
                for (var row = 0; row < mask.GetLength(0); row++)
                {
                    for (var col = 0; col < mask.GetLength(1); col++)
                    {
                        Assert.AreEqual(baseMask[row, col], mask[row, col]);
                    }
                }
            }
        }
    }

    [TestMethod]
    public async Task CarriedLight_RenderingUsesFacingSmoothing()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        var item = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(body => body.ContainerGearName == "Flashlight"));
        var support = world.Objects.Single(body => body.Position.Equals(new Vector2D(54, 7)));
        InteractionHandler.OnCollected(world, world.Player, item);
        world.ApplyPendingRemovals();
        world.Player.AddContact(ContactType.SurfaceBottom, support);
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("Flashlight")!));
        Assert.IsTrue(world.TryToggleLight());
        world.Player.Position = new Vector2D(30, 8);
        world.Objects.RemoveAll(body => body != world.Player);

        foreach (var (intent, suffix, smooth) in new[] { (0, "idle", false), (-1, "left", true), (1, "right", true) })
        {
            world.Player.MoveIntentX = intent;
            world.Player.UpdatePose();
            var lights = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Lights;
            Assert.AreEqual($"on_carried_{suffix}", item.Clip.Name);
            Assert.IsNotEmpty(lights);
            Assert.IsTrue(lights.All(rectangle => rectangle.Height == (smooth ? 0.5 : 1)), suffix);
        }
    }

    [TestMethod]
    public async Task CarriedBeam_ExpandsOnceAndMirrorsEveryFrame()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/Flashlight", ["icon"], null);
        var left = sprite.GetClip("on_carried_left");
        var right = sprite.GetClip("on_carried_right");
        for (var index = 0; index < 3; index++)
        {
            var leftMask = left.Frames[index].Light!;
            var rightMask = right.Frames[index].Light!;
            for (var row = 0; row < leftMask.GetLength(0); row++)
            {
                for (var col = 0; col < leftMask.GetLength(1); col++)
                {
                    var mirroredCol = 26 - col;
                    var mirrored = mirroredCol >= 0 && mirroredCol < rightMask.GetLength(1) && row < rightMask.GetLength(0)
                        ? rightMask[row, mirroredCol] : (byte)0;
                    Assert.AreEqual(leftMask[row, col], mirrored);
                }
            }
        }
        foreach (var clip in new[] { left, right })
        {
            Assert.AreEqual(AnimationMode.Once, clip.AnimationMode);
            Assert.AreEqual(0.06, clip.FrameDurationSeconds);
            var body = new StaticObject2D();
            body.Spawn(sprite, clip.Name, 0, Vector2D.Zero);
            body.AdvanceAnimation(0.059);
            Assert.AreSame(clip.Frames[0], body.Frame);
            body.AdvanceAnimation(0.0011);
            Assert.AreSame(clip.Frames[1], body.Frame);
            body.SetClip(clip.Name);
            body.AdvanceAnimation(0.06);
            Assert.AreSame(clip.Frames[2], body.Frame);
            body.AdvanceAnimation(1);
            Assert.AreSame(clip.Frames[2], body.Frame);
            body.SetClip("on_carried_idle");
            body.SetClip(clip.Name);
            Assert.AreSame(clip.Frames[0], body.Frame);
            var masks = clip.Frames.Select(frame => frame.Light!).ToArray();
            int Reach(byte[,] mask) => Enumerable.Range(0, mask.GetLength(1)).Count(col => mask[4, col] > 0);
            Assert.AreEqual(5, Reach(masks[0]));
            Assert.AreEqual(9, Reach(masks[1]));
            Assert.AreEqual(13, Reach(masks[2]));
        }
    }

    [TestMethod]
    public async Task FlashlightMasks_UseGateBeamCoverageAndIdleGlowIsCentered()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(
            "Light/Flashlight", ["off", "on_left", "on_right"], null);
        var left = sprite.GetClip("on_left").Frames[0].Light!;
        var right = sprite.GetClip("on_right").Frames[0].Light!;
        var carriedLeft = sprite.GetClip("on_carried_left").Frames[^1].Light!;
        var carriedRight = sprite.GetClip("on_carried_right").Frames[^1].Light!;
        var idle = sprite.GetClip("on_carried_idle").Frames[0].Light!;
        for (var rowOffset = -3; rowOffset <= 3; rowOffset++)
        {
            for (var distance = 0; distance <= 12; distance++)
            {
                // A 26.565-degree outward edge advances a quarter row per column at the 2:1 cell aspect ratio.
                var coverage = Math.Max(0, Math.Min(rowOffset + 1.0, 1 + distance * 0.25)
                    - Math.Max(rowOffset, -distance * 0.25));
                var expected = (byte)Math.Round(10 * (1 - distance / 13.0) * coverage, MidpointRounding.AwayFromZero);
                Assert.AreEqual(expected, right[3 + rowOffset, 12 + distance]);
                Assert.AreEqual(expected, left[3 + rowOffset, 12 - distance]);
                Assert.AreEqual(expected, carriedLeft[4 + rowOffset, 12 - distance]);
                Assert.AreEqual(expected, carriedRight[4 + rowOffset, 14 + distance]);
            }
        }

        for (var rowOffset = -3; rowOffset <= 3; rowOffset++)
        {
            byte previous = 10;
            for (var distance = 0; distance <= 6; distance++)
            {
                var strength = idle[4 + rowOffset, 13 + distance];
                Assert.AreEqual(strength, idle[4 + rowOffset, 13 - distance]);
                Assert.AreEqual(strength, idle[4 - rowOffset, 13 + distance]);
                Assert.IsLessThanOrEqualTo(previous, strength);
                previous = strength;
            }
        }
        Assert.AreEqual((byte)10, idle[4, 13]);
        Assert.IsGreaterThan((byte)0, idle[4, 7]);
        Assert.IsGreaterThan((byte)0, idle[1, 13]);
        Assert.AreEqual((byte)0, idle[4, 6]);
        Assert.AreEqual((byte)0, idle[0, 13]);
    }
}
