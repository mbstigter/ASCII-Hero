using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class LightingTests
{
    private sealed class AreaOverrideProvider(string oldValue, string newValue) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            if (text is null || !relativePath.EndsWith("AncientWorld_1_objects.ini", StringComparison.Ordinal))
            {
                return text;
            }

            var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            return normalized.Replace(oldValue, newValue, StringComparison.Ordinal).Replace("\n", Environment.NewLine, StringComparison.Ordinal);
        }
    }

    private sealed class SpriteOverrideProvider(string suffix, string content) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public Task<string?> TryReadTextAsync(string relativePath) => relativePath.EndsWith(suffix, StringComparison.Ordinal)
            ? Task.FromResult<string?>(content) : _disk.TryReadTextAsync(relativePath);
    }

    [TestMethod]
    [DataRow("OffsetX", "0.5")]
    [DataRow("OffsetY", "NaN")]
    public async Task SpriteLight_InvalidOffset_IsRejected(string key, string value)
    {
        var provider = new SpriteOverrideProvider("Lantern_settings.ini", $"[Light]\n{key} = {value}");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            new SpriteLoader(provider).LoadAsync("Lantern", ["ancient_on"], null));
        Assert.Contains(key, error.Message);
    }

    [TestMethod]
    public void LightLayer_DecodesDigitsAndPadsWithoutUsingArtworkDimensions()
    {
        var frames = AssetTextReader.ParseLightLayer(" 1234567890\n1", 1, "Lamp/on");
        var light = frames[0];
        Assert.AreEqual(2, light.GetLength(0));
        Assert.AreEqual(11, light.GetLength(1));
        for (var col = 0; col <= 10; col++)
        {
            Assert.AreEqual((byte)col, light[0, col]);
        }
        Assert.AreEqual((byte)1, light[1, 0]);
        Assert.AreEqual((byte)0, light[1, 10]);
    }

    [TestMethod]
    [DataRow("x", 1)]
    [DataRow("\t1", 1)]
    [DataRow(".1", 1)]
    [DataRow("1//end", 1)]
    [DataRow("1\n//end\n2", 1)]
    [DataRow("1", 2)]
    public void LightLayer_InvalidCodesOrMismatchedFrames_AreRejected(string content, int frameCount)
    {
        var error = Assert.ThrowsExactly<FormatException>(() => AssetTextReader.ParseLightLayer(content, frameCount, "Lamp/on"));
        Assert.Contains("Lamp/on", error.Message);
    }

    [TestMethod]
    [DataRow("Lighting = NaN")]
    [DataRow("Lighting = Infinity")]
    [DataRow("Lighting = 101")]
    [DataRow("Lighting = -101")]
    [DataRow("Width = 0\nLighting = 80")]
    [DataRow("InitialState = Maybe\nLighting = 80")]
    [DataRow("Asset = Lantern\nLighting = 80")]
    public async Task LightingArea_InvalidPlacement_IsRejected(string replacement)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            World2D.LoadAsync(new AreaOverrideProvider("Lighting = 80", replacement), "AncientWorld", subWorld: 1));
        Assert.Contains("BuildingDarkness", error.Message);
    }

    [TestMethod]
    public async Task AncientRoom_SwitchControlsBothAnimatedLanternsWithoutRemovingDarkness()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        var area = world.Objects.OfType<LightingArea2D>().Single();
        var lightSwitch = world.Objects.OfType<Switch2D>().Single(item => item.LinkName == "BuildingLanterns");
        var lanterns = world.Objects.OfType<Device2D>().Where(item => item.LinkName == "BuildingLanterns").ToList();
        Assert.AreEqual(80, area.Lighting);
        Assert.IsTrue(area.IsOn);
        Assert.IsTrue(area.IsPassable);
        Assert.IsEmpty(area.CollisionRects);
        Assert.AreEqual(new Vector2D(16, 9), area.Position);
        Assert.AreEqual(new Vector2D(30, 10), area.Size);
        Assert.HasCount(2, lanterns);
        Assert.HasCount(2, lightSwitch.Targets);
        Assert.IsTrue(lanterns.All(item => !item.IsOn && item.Frame.Light is null));
        Assert.AreEqual(new Vector2D(4, 17), lightSwitch.Position);
        Assert.AreEqual(60, world.WidthCells);
        Assert.AreEqual(20, world.HeightCells);
        Assert.AreEqual(1, world.SubWorld);
        Assert.AreEqual(new Vector2D(8, 16), world.Entries["FromMain"]);
        Assert.AreEqual(new Vector2D(55, 11), Assert.ContainsSingle(world.Objects.OfType<Portal2D>()).Position);

        var camera = new Camera();
        camera.SnapTo(new Vector2D(31, 14), new Vector2D(1, 1), world.WidthCells, world.HeightCells, 50, 25);
        var before = LightingRenderer.BuildFrame(world, camera, 50, 25, 16, 32);
        Assert.HasCount(1, before.Areas);
        Assert.IsEmpty(before.Lights);
        Assert.IsTrue(lightSwitch.Operate(world));

        foreach (var lantern in lanterns)
        {
            Assert.IsTrue(lantern.IsPassable);
            Assert.AreEqual(0, lantern.DimLight);
            Assert.AreEqual(new Vector2D(1, 2), lantern.Size);
            Assert.AreEqual('♣', lantern.Frame.Chars[0, 0]);
            Assert.AreEqual('Ī', lantern.Frame.Chars[1, 0]);
            Assert.AreEqual('N', lantern.Frame.Fore[0, 0]);
            Assert.AreEqual((byte)10, lantern.Frame.Light![3, 6]);
            Assert.IsTrue(lantern.AdvanceAnimation(0.18));
            Assert.AreEqual('♠', lantern.Frame.Chars[0, 0]);
            Assert.AreEqual('M', lantern.Frame.Fore[0, 0]);
            Assert.AreEqual((byte)9, lantern.Frame.Light[3, 6]);
        }
        var after = LightingRenderer.BuildFrame(world, camera, 50, 25, 16, 32);
        Assert.AreEqual(before.Areas[0], after.Areas[0]);
        Assert.IsNotEmpty(after.Lights);
        Assert.IsTrue(after.Lights.All(rectangle => rectangle.Lighting < 0));
        Assert.IsTrue(lightSwitch.Operate(world));
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 50, 25, 16, 32).Lights);
    }

    [TestMethod]
    public async Task AncientThumbnail_LanternFlickersWithSpriteShapesColorsAndTiming()
    {
        var provider = new DiskAssetFileProvider();
        var summary = await WorldCatalog.LoadAsync(provider, "AncientWorld");
        var sprite = await new SpriteLoader(provider).LoadAsync("Lantern", ["ancient_on"], "AncientWorld");
        var clip = sprite.GetClip("ancient_on");
        Assert.HasCount(2, summary.ThumbnailFrames);
        for (var index = 0; index < 2; index++)
        {
            var frame = summary.CurrentThumbnailFrame;
            Assert.AreSame(summary.ThumbnailFrames[index], frame);
            Assert.AreEqual(clip.Frames[index].Chars[0, 0], frame.Chars[4, 5]);
            Assert.AreEqual(clip.Frames[index].Fore[0, 0], frame.Fore[4, 5]);
            Assert.AreEqual(clip.Frames[index].Chars[1, 0], frame.Chars[5, 5]);
            Assert.AreEqual(clip.Frames[index].Fore[1, 0], frame.Fore[5, 5]);
            Assert.AreEqual(summary.EmptyChar, frame.Back[4, 5]);
            Assert.AreEqual(summary.EmptyChar, frame.Back[5, 5]);
            summary.AdvanceThumbnailAnimation(clip.FrameDurationSeconds!.Value);
        }
        Assert.AreSame(summary.ThumbnailFrames[0], summary.CurrentThumbnailFrame);
    }

    [TestMethod]
    public async Task AncientMainWorld_PreservesExistingSceneryAndHasNoLightingRoom()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        Assert.AreEqual(124, world.WidthCells);
        Assert.IsEmpty(world.Objects.OfType<LightingArea2D>());
        var lantern = Assert.ContainsSingle(world.Objects.Where(item => item.Sprite.Name == "Lantern"));
        Assert.AreEqual(new Vector2D(12, 17), lantern.Position);
        Assert.AreEqual("ancient_on", lantern.Clip.Name);
        Assert.AreEqual(80, lantern.DimLight);
        Assert.IsTrue(lantern.IsPassable);
        Assert.IsNotNull(lantern.Frame.Light);
        var lighting = LightingRenderer.BuildFrame(world, new Camera(), 80, 25, 16, 32);
        Assert.AreEqual(-20, lighting.Lights.Min(item => item.Lighting), 0.000001);
        var pipe = world.Objects.Single(item => item.Position.X == 31 && item.Position.Y == 5);
        var column = world.Objects.Single(item => item.Position.X == 6 && item.Position.Y == 14);
        var columnBase = world.Objects.Single(item => item.Position.X == 6 && item.Position.Y == 22);
        Assert.AreEqual("Pipe", pipe.Sprite.Name);
        Assert.AreEqual("Column", column.Sprite.Name);
        Assert.AreEqual("ColumnBase", columnBase.Sprite.Name);
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(50.0)]
    [DataRow(87.5)]
    [DataRow(100.0)]
    public async Task DimLight_ScalesEveryCellWithoutChangingSharedMasks(double dimLight)
    {
        var world = await World2D.LoadAsync(new AreaOverrideProvider("Link = BuildingLanterns",
            $"Link = BuildingLanterns\nDimLight = {dimLight.ToString(System.Globalization.CultureInfo.InvariantCulture)}"), "AncientWorld", subWorld: 1);
        var lanterns = world.Objects.OfType<Device2D>().Where(item => item.LinkName == "BuildingLanterns").ToList();
        var lamp = lanterns[0];
        var other = lanterns[1];
        Assert.AreSame(lamp.Sprite, other.Sprite);
        Assert.AreEqual(dimLight, lamp.DimLight);
        lamp.SetState(true);
        world.Objects.Clear();
        world.Objects.Add(lamp);
        var camera = new Camera();
        for (var frame = 0; frame < 2; frame++)
        {
            lamp.DimLight = 0;
            var baseline = LightingRenderer.BuildFrame(world, camera, 60, 20, 1, 1).Lights;
            lamp.DimLight = dimLight;
            var actual = LightingRenderer.BuildFrame(world, camera, 60, 20, 1, 1).Lights;
            if (dimLight == 100)
            {
                Assert.IsEmpty(actual);
            }
            else
            {
                Assert.HasCount(baseline.Count, actual);
                for (var i = 0; i < baseline.Count; i++)
                {
                    Assert.AreEqual(baseline[i] with { Lighting = baseline[i].Lighting * (1 - dimLight / 100) }, actual[i]);
                }
            }
            Assert.AreEqual((byte)(frame == 0 ? 10 : 9), lamp.Frame.Light![3, 6]);
            lamp.AdvanceAnimation(0.18);
        }
        Assert.AreEqual(dimLight, other.DimLight);
    }

    [TestMethod]
    [DataRow("-1")]
    [DataRow("101")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("invalid")]
    public async Task DimLight_InvalidPlacement_IsRejected(string value)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider("Link = BuildingLanterns", $"Link = BuildingLanterns\nDimLight = {value}"), "AncientWorld", subWorld: 1));
        Assert.Contains("DimLight", error.Message);
    }

    [TestMethod]
    public async Task AncientSubWorld_LeftLadderReachesFromTopToFloor()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        var ladder = Assert.ContainsSingle(world.Objects.Where(item => item.Sprite.Name == "Ladder"));
        Assert.AreEqual(Vector2D.Zero, ladder.Position);
        Assert.AreEqual(world.HeightCells - 1, ladder.Size.Y);
        Assert.IsTrue(ladder.IsPassable);
        Assert.IsTrue(ladder.IsClimbable);
    }

    [TestMethod]
    public async Task AncientSubWorld_RoofAccessAndHatchAdmitDaylightFromAbove()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        var platform = world.Objects.Single(item => item.Position.X == 5 && item.Position.Y == 8);
        Assert.AreEqual(new Vector2D(6, 1), platform.Size);
        Assert.AreEqual("AncientStone", platform.MaterialName);
        var hatch = world.Objects.OfType<Gate2D>().Single(item => item.LinkName == "RoofHatch");
        Assert.AreEqual(new Vector2D(28, 8), hatch.ClosedPosition);
        Assert.AreEqual(new Vector2D(6, 1), hatch.ClosedSize);
        Assert.AreEqual(new Vector2D(0, -1), hatch.OpenDirection);
        Assert.AreEqual(new Vector2D(0, 1), hatch.LightDirection);
        var roofs = world.Objects.Where(item => item.Sprite.Name == "Floor" && item.Position.Y == 8 && item.Position.X >= 14)
            .OrderBy(item => item.Position.X).ToList();
        Assert.HasCount(2, roofs);
        Assert.AreEqual(hatch.ClosedPosition.X, roofs[0].Position.X + roofs[0].Size.X);
        Assert.AreEqual(hatch.ClosedPosition.X + hatch.ClosedSize.X, roofs[1].Position.X);
        Assert.AreEqual(48, roofs[1].Position.X + roofs[1].Size.X);
        var button = world.Objects.OfType<Switch2D>().Single(item => item.LinkName == "RoofHatch");
        Assert.AreEqual(new Vector2D(24, 6), button.Position);
        Assert.IsTrue(button.Operate(world));
        Assert.IsTrue(hatch.AdvanceAnimation(0.25));
        var partial = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1);
        Assert.HasCount(10, partial.Lights);
        Assert.AreEqual(-40, partial.Lights[0].Lighting);
        Assert.IsTrue(hatch.AdvanceAnimation(0.25));
        Assert.AreEqual(new Vector2D(28, 6), hatch.Position);
        var full = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1);
        Assert.AreEqual(new LightingRectangle(28, 9, 6, 1, -80), full.Lights[0]);
        Assert.AreEqual(18, full.Lights[^1].Y);
        Assert.IsTrue(button.Operate(world));
        hatch.AdvanceAnimation(0.5);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Lights);
        Assert.IsFalse(hatch.IsPassable);
    }

    [TestMethod]
    [DataRow("LockLeft", 12, 14, 46)]
    [DataRow("LockRight", 44, 46, 14)]
    public async Task AncientRoom_EachKeyOpensOnlyItsOwnDoor(string lockName, int keyX, int matchingDoorX, int otherDoorX)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        Assert.HasCount(2, world.Objects.OfType<Key2D>());
        var key = world.Objects.OfType<Key2D>().Single(item => item.LockName == lockName);
        Assert.AreEqual(new Vector2D(keyX, 18), key.Position);
        var gear = world.Player.FindGear(Key2D.GearName)!;
        world.Objects.Remove(key);
        gear.Add(key);
        world.Player.SelectedGear = gear;
        var doors = world.Objects.OfType<Gate2D>().Where(item => item.LockName is not null).ToList();
        Assert.HasCount(2, doors);
        var matchingDoor = doors.Single(item => item.Position.X == matchingDoorX);
        var otherDoor = doors.Single(item => item.Position.X == otherDoorX);
        var roof = world.Objects.Single(item => item.Position.X == 14 && item.Position.Y == 8);
        Assert.AreEqual(new Vector2D(14, 1), roof.Size);
        world.Player.Position = otherDoor.Position;
        Assert.IsFalse(world.TryOperateGate());
        Assert.IsFalse(otherDoor.IsPassable);
        world.Player.Position = matchingDoor.Position;
        Assert.IsTrue(world.TryOperateGate());
        Assert.IsTrue(matchingDoor.IsPassable);
        Assert.IsFalse(otherDoor.IsOn);
        Assert.AreEqual(1, gear.Count);
    }

    [TestMethod]
    [DataRow(14, 16, false)]
    [DataRow(46, 40, true)]
    public async Task AncientRoom_DoorLightFollowsDisplayedOpeningProgress(int doorX, int lightX, bool beamComesFromRight)
    {
        var provider = new DiskAssetFileProvider();
        var world = await World2D.LoadAsync(provider, "AncientWorld", subWorld: 1);
        var door = world.Objects.OfType<Gate2D>().Single(item => item.ClosedPosition.X == doorX);
        var original = await new SpriteLoader(provider).LoadAsync("Door", ["ancient"], "AncientWorld");
        var camera = new Camera();
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights);
        foreach (var (frame, index) in door.Clip.Frames.Select((frame, index) => (frame, index)))
        {
            var expected = original.GetClip("ancient").Frames[index];
            Assert.AreEqual(expected.Width, frame.Width);
            Assert.AreEqual(expected.Height, frame.Height);
            for (var row = 0; row < frame.Height; row++)
            {
                for (var col = 0; col < frame.Width; col++)
                {
                    Assert.AreEqual(expected.Chars[row, col], frame.Chars[row, col]);
                }
            }
        }
        Assert.AreEqual("Door", door.Sprite.Name);
        Assert.AreEqual(beamComesFromRight ? new Vector2D(1, 0) : new Vector2D(-1, 0), door.OpenDirection);
        Assert.AreEqual(beamComesFromRight ? new Vector2D(-1, 0) : new Vector2D(1, 0), door.LightDirection);
        Assert.AreEqual(6, door.LightDepth);
        Assert.AreEqual(80, door.LightStrength);
        var otherDoor = world.Objects.OfType<Gate2D>().Single(item => item != door && item.LockName is not null);
        Assert.IsFalse(otherDoor.IsOn);

        door.SetState(true);
        Assert.IsTrue(door.IsPassable);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights);
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(0.5, door.OpeningProgress);
        AssertBeam(progress: 0.5);
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(1, door.OpeningProgress);
        AssertBeam(progress: 1);
        Assert.AreEqual(beamComesFromRight ? doorX : doorX - 4, door.Position.X);
        Assert.AreEqual(new Vector2D(doorX, 11), door.ClosedPosition);

        door.SetState(false);
        Assert.IsFalse(door.IsPassable);
        AssertBeam(progress: 1);
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(0.5, door.OpeningProgress);
        AssertBeam(progress: 0.5);
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(0, door.OpeningProgress);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights);
        Assert.AreEqual(door.ClosedPosition, door.Position);

        void AssertBeam(double progress)
        {
            var lights = LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights;
            Assert.HasCount(6, lights);
            var byColumn = lights.ToDictionary(rectangle => (int)(rectangle.X / 16));
            for (var col = 0; col < 6; col++)
            {
                var cellFromDoor = beamComesFromRight ? 5 - col : col;
                var expectedStrength = -80 * progress * (1 - cellFromDoor / 6.0);
                var rectangle = byColumn[lightX + col];
                Assert.AreEqual((lightX + col) * 16, rectangle.X);
                Assert.AreEqual(11 * 32, rectangle.Y);
                Assert.AreEqual(16, rectangle.Width);
                Assert.AreEqual(8 * 32, rectangle.Height);
                Assert.AreEqual(expectedStrength, rectangle.Lighting, 1e-9);
            }
        }
    }

    [TestMethod]
    public async Task GateLight_ReversalKeepsTheDisplayedAnimationIntensity()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        var door = world.Objects.OfType<Gate2D>().Single(item => item.ClosedPosition.X == 14);
        var camera = new Camera();
        door.SetState(true);
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(0.5, door.OpeningProgress);
        var halfwayOpen = LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights.ToArray();

        door.SetState(false);
        CollectionAssert.AreEqual(halfwayOpen, LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights.ToArray());
        door.SetState(true);
        CollectionAssert.AreEqual(halfwayOpen, LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights.ToArray());
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(1, door.OpeningProgress);

        door.SetState(false);
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(0.5, door.OpeningProgress);
        var halfwayClosed = LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights.ToArray();
        door.SetState(true);
        CollectionAssert.AreEqual(halfwayClosed, LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Lights.ToArray());
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(1, door.OpeningProgress);
    }

    [TestMethod]
    [DataRow("Up", 9)]
    [DataRow("Down", 11)]
    public async Task Gate_VerticalLightBeamSpansClosedDoorWidth(string direction, int firstBeamRow)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "DoorsAndHatches");
        world.Objects.Clear();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Hatch", ["default"], null);
        var vector = direction == "Up" ? new Vector2D(0, -1) : new Vector2D(0, 1);
        var gate = new Gate2D
        {
            OpenDirection = vector,
            LightDirection = vector,
            LightDepth = 2,
            LightStrength = 100,
        };
        gate.SpawnTwoState(sprite, "default", null, initialOn: false, position: new Vector2D(10, 10), span: 8);
        var closedSize = gate.ClosedSize;
        gate.SetState(true);
        gate.AdvanceAnimation(0.25);
        world.Objects.Add(gate);

        var lights = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 16, 32).Lights;
        Assert.HasCount(2, lights);
        for (var depth = 0; depth < 2; depth++)
        {
            Assert.AreEqual(10 * 16, lights[depth].X);
            var beamRow = direction == "Up" ? firstBeamRow - depth : firstBeamRow + depth;
            Assert.AreEqual(beamRow * 32, lights[depth].Y);
            Assert.AreEqual(closedSize.X * 16, lights[depth].Width);
            Assert.AreEqual(32, lights[depth].Height);
            Assert.AreEqual(-50 * (1 - depth / 2.0), lights[depth].Lighting);
        }
    }

    [TestMethod]
    public async Task AncientRoom_InitiallyOpenGateStartsWithFullLightBeam()
    {
        const string gateSettings = "Lock = LockLeft\nOpenDirection = Left\nLightDirection = Right\nLightDepth = 6\nLightStrength = 80\nOperateSound = DoorMove";
        var world = await World2D.LoadAsync(new AreaOverrideProvider(gateSettings,
            "Lock = LockLeft\nOpenDirection = Left\nLightDirection = Right\nLightDepth = 6\nLightStrength = 80\nInitialState = On\nOperateSound = DoorMove"), "AncientWorld", subWorld: 1);
        var door = world.Objects.OfType<Gate2D>().Single(item => item.LockName == "LockLeft");
        Assert.IsTrue(door.IsOn);
        Assert.AreEqual(1, door.OpeningProgress);
        Assert.HasCount(6, LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 16, 32).Lights);
    }

    [TestMethod]
    [DataRow("LightDirection = Right", "LightDepth")]
    [DataRow("LightDirection = Right\nLightDepth = 6", "LightStrength")]
    [DataRow("LightDirection = Right\nLightStrength = 80", "LightDepth")]
    [DataRow("LightDepth = 6", "LightDirection")]
    [DataRow("LightStrength = 80", "LightDirection")]
    [DataRow("LightDirection = Right\nLightDepth = 0\nLightStrength = 80", "LightDepth")]
    [DataRow("LightDirection = Right\nLightDepth = 6\nLightStrength = NaN", "LightStrength")]
    [DataRow("LightDirection = Right\nLightDepth = 6\nLightStrength = 101", "LightStrength")]
    [DataRow("OpenDirection = Northeast", "OpenDirection")]
    public async Task Gate_DirectionalLightOptionsRequireValidValues(string options, string expectedOption)
    {
        const string originalSettings = "Lock = LockLeft\nOpenDirection = Left\nLightDirection = Right\nLightDepth = 6\nLightStrength = 80\nOperateSound = DoorMove";
        var replacement = $"Lock = LockLeft\n{options}\nOperateSound = DoorMove";
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider(originalSettings, replacement), "AncientWorld", subWorld: 1));
        Assert.Contains(expectedOption, error.Message);
    }

    [TestMethod]
    public async Task AttachedEquipment_LightFollowsCarriedArtworkAndDisappearsWhenDeselected()
    {
        var world = await World2D.LoadAsync(new SpriteOverrideProvider("JetPack_carried_idle_light.txt", "1"), "Throwables");
        var pack = world.Objects.OfType<Collectable2D>().First(item => item.ContainerGearName == "JetPack");
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("JetPack")!));
        var camera = new Camera();
        var frame = LightingRenderer.BuildFrame(world, camera, 80, 25, 16, 32);
        var light = Assert.ContainsSingle(frame.Lights);
        Assert.AreEqual(-10, light.Lighting);
        Assert.AreEqual(pack.Position.X * 16, light.X);
        Assert.AreEqual(pack.Position.Y * 32, light.Y);
        Assert.DoesNotContain(pack, world.Objects);
        pack.DimLight = 50;
        Assert.AreEqual(-5, Assert.ContainsSingle(LightingRenderer.BuildFrame(world, camera, 80, 25, 16, 32).Lights).Lighting);
        pack.DimLight = 100;
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 80, 25, 16, 32).Lights);
        pack.DimLight = 0;
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear(Key2D.GearName)!));
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 80, 25, 16, 32).Lights);
    }

    [TestMethod]
    public async Task LightingArea_LinkReusesSwitchStateAndAcceptsSignedValues()
    {
        var world = await World2D.LoadAsync(new AreaOverrideProvider("Lighting = 80", "Lighting = -40\nLink = BuildingLanterns"), "AncientWorld", subWorld: 1);
        var area = world.Objects.OfType<LightingArea2D>().Single();
        var lightSwitch = world.Objects.OfType<Switch2D>().Single(item => item.LinkName == "BuildingLanterns");
        Assert.IsFalse(area.IsOn);
        Assert.AreEqual(-40, area.Lighting);
        Assert.IsTrue(lightSwitch.Operate(world));
        Assert.IsTrue(area.IsOn);
        Assert.IsTrue(lightSwitch.Operate(world));
        Assert.IsFalse(area.IsOn);
    }

    [TestMethod]
    public async Task LightMask_FollowsFractionalPositionAndCamera_EvenWithArtworkOffScreen()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Lantern", ["ancient_on"], "AncientWorld");
        var lamp = new StaticObject2D();
        lamp.Spawn(sprite, "ancient_on", 0, new Vector2D(60.25, 10.125));
        world.Objects.Clear();
        world.Objects.Add(lamp);
        var camera = new Camera();
        camera.SnapTo(new Vector2D(50, 10), Vector2D.Zero, world.WidthCells, world.HeightCells, 20, 20);
        var frame = LightingRenderer.BuildFrame(world, camera, 20, 20, 16, 32);
        Assert.IsNotEmpty(frame.Lights);
        Assert.IsTrue(frame.Lights.Any(rectangle => rectangle.X % 16 == 4 && rectangle.Y % 32 == 4));
        Assert.IsTrue(frame.Lights.All(rectangle => rectangle.X >= 0 && rectangle.X + rectangle.Width <= 320));
        lamp.Position = new Vector2D(100, 10);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 20, 20, 16, 32).Lights);
    }
}
