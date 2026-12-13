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
            if (!normalized.Contains(oldValue, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Override anchor was not found in {relativePath}: {oldValue}");
            }

            return normalized.Replace(oldValue, newValue, StringComparison.Ordinal).Replace("\n", Environment.NewLine, StringComparison.Ordinal);
        }
    }

    private sealed class SpriteOverrideProvider(string suffix, string content) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public Task<string?> TryReadTextAsync(string relativePath) => relativePath.EndsWith(suffix, StringComparison.Ordinal)
            ? Task.FromResult<string?>(content) : _disk.TryReadTextAsync(relativePath);
    }

    private sealed class LightPaletteProvider(string palette) : IAssetFileProvider
    {
        private readonly AreaOverrideProvider _objects = new("Link = BuildingTorches", "Link = BuildingTorches\nLightColor = M");

        public Task<string?> TryReadTextAsync(string relativePath) => relativePath.EndsWith("Worlds/AncientWorld/ColorPalette.ini", StringComparison.Ordinal)
            ? Task.FromResult<string?>(palette) : _objects.TryReadTextAsync(relativePath);
    }

    [TestMethod]
    [DataRow("OffsetX", "0.5")]
    [DataRow("OffsetY", "NaN")]
    public async Task SpriteLight_InvalidOffset_IsRejected(string key, string value)
    {
        var provider = new SpriteOverrideProvider("Torch_settings.ini", $"[Light]\n{key} = {value}");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], null));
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
    [DataRow("Asset = Light/Torch\nLighting = 80")]
    public async Task LightingArea_InvalidPlacement_IsRejected(string replacement)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            World2D.LoadAsync(new AreaOverrideProvider("Lighting = 80", replacement), "AncientWorld", subWorld: 1));
        Assert.Contains("BuildingDarkness", error.Message);
    }

    [TestMethod]
    public async Task AncientRoom_SwitchControlsBothAnimatedTorchesWithoutRemovingDarkness()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        var area = world.Objects.OfType<LightingArea2D>().Single();
        var lightSwitch = world.Objects.OfType<Switch2D>().Single(item => item.LinkName == "BuildingTorches");
        var torches = world.Objects.OfType<Device2D>().Where(item => item.LinkName == "BuildingTorches").ToList();
        Assert.AreEqual(80, area.Lighting);
        Assert.IsTrue(area.IsOn);
        Assert.IsTrue(area.IsPassable);
        Assert.IsEmpty(area.CollisionRects);
        Assert.AreEqual(new Vector2D(16, 9), area.Position);
        Assert.AreEqual(new Vector2D(30, 10), area.Size);
        Assert.HasCount(2, torches);
        Assert.HasCount(2, lightSwitch.Targets);
        Assert.IsTrue(torches.All(item => !item.IsOn && item.Frame.Light is null));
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

        foreach (var torch in torches)
        {
            Assert.IsTrue(torch.IsPassable);
            Assert.AreEqual(50, torch.DimLight);
            Assert.AreEqual(new Vector2D(1, 2), torch.Size);
            Assert.AreEqual('♣', torch.Frame.Chars[0, 0]);
            Assert.AreEqual('Ī', torch.Frame.Chars[1, 0]);
            Assert.AreEqual('N', torch.Frame.Fore[0, 0]);
            Assert.AreEqual((byte)10, torch.Frame.Light![3, 6]);
            Assert.IsTrue(torch.AdvanceAnimation(0.18));
            Assert.AreEqual('♠', torch.Frame.Chars[0, 0]);
            Assert.AreEqual('M', torch.Frame.Fore[0, 0]);
            Assert.AreEqual((byte)9, torch.Frame.Light[3, 6]);
        }
        var after = LightingRenderer.BuildFrame(world, camera, 50, 25, 16, 32);
        Assert.AreEqual(before.Areas[0], after.Areas[0]);
        Assert.IsNotEmpty(after.Lights);
        Assert.IsTrue(after.Lights.All(rectangle => rectangle.Lighting < 0));
        Assert.IsTrue(lightSwitch.Operate(world));
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 50, 25, 16, 32).Lights);
    }

    [TestMethod]
    public async Task AncientThumbnail_TorchFlickersWithSpriteShapesColorsAndTiming()
    {
        var provider = new DiskAssetFileProvider();
        var summary = await WorldCatalog.LoadAsync(provider, "AncientWorld");
        var sprite = await new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], "AncientWorld");
        var clip = sprite.GetClip("on");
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
        var torch = Assert.ContainsSingle(world.Objects.OfType<StaticObject2D>().Where(item => item.Sprite.Name == "Light/Torch"));
        Assert.AreEqual(new Vector2D(12, 17), torch.Position);
        Assert.AreEqual("on", torch.Clip.Name);
        Assert.AreEqual(50, torch.DimLight);
        Assert.IsTrue(torch.IsPassable);
        Assert.IsNotNull(torch.Frame.Light);
        var lighting = LightingRenderer.BuildFrame(world, new Camera(), 80, 25, 16, 32);
        Assert.AreEqual(-50, lighting.Lights.Min(item => item.Lighting), 0.000001);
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
        var world = await World2D.LoadAsync(new AreaOverrideProvider("Link = BuildingTorches",
            $"Link = BuildingTorches\nDimLight = {dimLight.ToString(System.Globalization.CultureInfo.InvariantCulture)}"), "AncientWorld", subWorld: 1);
        var torches = world.Objects.OfType<Device2D>().Where(item => item.LinkName == "BuildingTorches").ToList();
        var lamp = torches[0];
        var other = torches[1];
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
    public async Task LightColor_UsesPlacementPaletteWithoutChangingSharedSprite()
    {
        var world = await World2D.LoadAsync(new AreaOverrideProvider("Link = BuildingTorches",
            "Link = BuildingTorches\nLightColor = M"), "AncientWorld", subWorld: 1);
        var lamps = world.Objects.OfType<Device2D>().Where(item => item.LinkName == "BuildingTorches").ToList();
        Assert.AreSame(lamps[0].Sprite, lamps[1].Sprite);
        Assert.AreEqual(new LightColor(230, 107, 0), lamps[0].LightColor);
        lamps[0].SetState(true);
        world.Objects.Clear();
        world.Objects.Add(lamps[0]);
        var lights = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Lights;
        Assert.IsNotEmpty(lights);
        Assert.IsTrue(lights.All(light => light.Color == new LightColor(230, 107, 0)));
    }

    [TestMethod]
    public async Task LightColor_WorldPaletteOverridesGlobalAndAcceptsShortHex()
    {
        var world = await World2D.LoadAsync(new LightPaletteProvider("[Colors]\nM = #1aF"), "AncientWorld", subWorld: 1);
        var lamp = world.Objects.OfType<Device2D>().First(item => item.LinkName == "BuildingTorches");
        Assert.AreEqual(new LightColor(17, 170, 255), lamp.LightColor);
    }

    [TestMethod]
    public async Task LightColor_InvalidPaletteValue_IsRejected()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new LightPaletteProvider("[Colors]\nM = red"), "AncientWorld", subWorld: 1));
        Assert.Contains("LightColor", error.Message);
    }

    [TestMethod]
    [DataRow("MM")]
    [DataRow("?")]
    [DataRow("#FF0000")]
    [DataRow("m")]
    [DataRow("")]
    public async Task LightColor_InvalidPlacement_IsRejected(string value)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider("Link = BuildingTorches", $"Link = BuildingTorches\nLightColor = {value}"), "AncientWorld", subWorld: 1));
        Assert.Contains("LightColor", error.Message);
    }

    [TestMethod]
    [DataRow("Entry = FromMain", "Entry = FromMain\nLightColor = M")]
    [DataRow("Lighting = 80", "Lighting = 80\nLightColor = M")]
    public async Task LightColor_NonSpritePlacementsAreRejected(string original, string replacement)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider(original, replacement), "AncientWorld", subWorld: 1));
        Assert.Contains("LightColor", error.Message);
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
            new AreaOverrideProvider("Link = BuildingTorches", $"Link = BuildingTorches\nDimLight = {value}"), "AncientWorld", subWorld: 1));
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
        // The hovering slab shadows part of the beam; it has its own test below.
        world.Objects.RemoveAll(item => item.Position.X == 30 && item.Position.Y == 12);
        var platform = world.Objects.Single(item => item.Position.X == 5 && item.Position.Y == 8);
        Assert.AreEqual(new Vector2D(6, 1), platform.Size);
        Assert.AreEqual("AncientStone", platform.MaterialName);
        var hatch = world.Objects.OfType<Gate2D>().Single(item => item.LinkName == "RoofHatch");
        Assert.IsTrue(hatch.VerticalSmoothing);
        hatch.VerticalSmoothing = false;
        Assert.AreEqual(new Vector2D(28, 8), hatch.ClosedPosition);
        Assert.AreEqual(new Vector2D(7, 1), hatch.ClosedSize);
        Assert.AreEqual(new Vector2D(0, -1), hatch.OpenDirection);
        Assert.AreEqual(new Vector2D(0, 1), hatch.LightDirection);
        Assert.AreEqual(15, hatch.LightAngleLeft);
        Assert.AreEqual(15, hatch.LightAngleRight);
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
        Assert.IsEmpty(partial.Lights);
        Assert.HasCount(128, partial.Daylight);
        Assert.AreEqual(-40, partial.Daylight[0].Lighting);
        Assert.IsTrue(hatch.AdvanceAnimation(0.25));
        Assert.AreEqual(new Vector2D(28, 6), hatch.Position);
        var full = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1);
        Assert.AreEqual(new LightingRectangle(28, 9, 1, 1, -80), full.Daylight[0]);
        Assert.AreEqual(18, full.Daylight[^1].Y);
        Assert.HasCount(partial.Daylight.Count, full.Daylight);
        for (var index = 0; index < full.Daylight.Count; index++)
        {
            Assert.AreEqual(partial.Daylight[index] with { Lighting = partial.Daylight[index].Lighting * 2 }, full.Daylight[index]);
        }
        var lastRow = full.Daylight.Where(light => light.Y == 18).ToList();
        Assert.HasCount(17, lastRow);
        Assert.AreEqual(23, lastRow.Min(light => light.X));
        Assert.AreEqual(40, lastRow.Max(light => light.X + light.Width));
        Assert.AreEqual(lastRow[0].Lighting, lastRow[^1].Lighting, 1e-9);
        Assert.IsTrue(button.Operate(world));
        hatch.AdvanceAnimation(0.5);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Daylight);
        Assert.IsFalse(hatch.IsPassable);
    }

    [TestMethod]
    public async Task AncientSubWorld_HoveringSlabShadowsTheDaylightBelowIt()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        var slab = world.Objects.Single(item => item.Position.X == 30 && item.Position.Y == 12);
        Assert.AreEqual(new Vector2D(3, 1), slab.Size);
        Assert.IsFalse(slab.IsPassable);
        var hatch = world.Objects.OfType<Gate2D>().Single(item => item.LinkName == "RoofHatch");
        hatch.VerticalSmoothing = false; // Smoothing would bleed a quarter of the lit row into the slab's top half-row.
        world.Objects.OfType<Switch2D>().Single(item => item.LinkName == "RoofHatch").Operate(world);
        hatch.AdvanceAnimation(0.5);

        var daylight = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Daylight;
        static bool Under(LightingRectangle cell) => cell.X < 33 && cell.X + cell.Width > 30;
        Assert.IsTrue(daylight.Any(cell => Under(cell) && cell.Y == 11), "Light reaches the slab's top.");
        Assert.IsTrue(daylight.Any(cell => Under(cell) && cell.Y == 12), "The slab's top face is lit.");
        Assert.IsFalse(daylight.Any(cell => Under(cell) && cell.Y >= 13), "The floor beneath the slab stays dark.");
        Assert.IsTrue(daylight.Any(cell => cell.X + cell.Width <= 30 && cell.Y == 14), "Light still passes beside the slab.");
        Assert.IsTrue(daylight.Any(cell => cell.X >= 33 && cell.Y == 14), "Light still passes beside the slab.");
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
    [DataRow(46, 34, true)]
    public async Task AncientRoom_DoorLightFollowsDisplayedOpeningProgress(int doorX, int lightX, bool beamComesFromRight)
    {
        var provider = new DiskAssetFileProvider();
        var world = await World2D.LoadAsync(provider, "AncientWorld", subWorld: 1);
        // Only the beam's own shape is checked here; walls and floors would shadow part of it.
        world.Objects.RemoveAll(item => item is not Gate2D && item != world.Player);
        var door = world.Objects.OfType<Gate2D>().Single(item => item.ClosedPosition.X == doorX);
        Assert.IsTrue(door.VerticalSmoothing);
        door.VerticalSmoothing = false;
        var original = await new SpriteLoader(provider).LoadAsync("Door", ["ancient"], "AncientWorld");
        var camera = new Camera();
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight);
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
        Assert.AreEqual(12, door.LightDepth);
        Assert.AreEqual(80, door.LightStrength);
        Assert.AreEqual(-22.5, door.LightAngleTop);
        Assert.AreEqual(22.5, door.LightAngleBottom);
        var otherDoor = world.Objects.OfType<Gate2D>().Single(item => item != door && item.LockName is not null);
        Assert.IsFalse(otherDoor.IsOn);

        door.SetState(true);
        Assert.IsTrue(door.IsPassable);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight);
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
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight);
        Assert.AreEqual(door.ClosedPosition, door.Position);

        void AssertBeam(double progress)
        {
            var lights = LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight;
            Assert.HasCount(98, lights);
            var byCell = lights.ToDictionary(rectangle => (rectangle.X / 16, rectangle.Y / 32));
            for (var col = 0; col < door.LightDepth; col++)
            {
                var cellFromDoor = beamComesFromRight ? door.LightDepth - 1 - col : col;
                var top = 11 + cellFromDoor * 0.2071067811865475;
                var expectedStrength = -80 * progress * (1 - cellFromDoor / (double)door.LightDepth);
                for (var row = (int)Math.Floor(top); row < Math.Min(20, Math.Ceiling(top + 8)); row++)
                {
                    var coverage = Math.Min(row + 1, top + 8) - Math.Max(row, top);
                    var rectangle = byCell[(lightX + col, row)];
                    Assert.AreEqual(16, rectangle.Width);
                    Assert.AreEqual(32, rectangle.Height);
                    Assert.AreEqual(expectedStrength * coverage, rectangle.Lighting, 1e-9);
                }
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
        var halfwayOpen = LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight.ToArray();

        door.SetState(false);
        CollectionAssert.AreEqual(halfwayOpen, LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight.ToArray());
        door.SetState(true);
        CollectionAssert.AreEqual(halfwayOpen, LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight.ToArray());
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(1, door.OpeningProgress);

        door.SetState(false);
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(0.5, door.OpeningProgress);
        var halfwayClosed = LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight.ToArray();
        door.SetState(true);
        CollectionAssert.AreEqual(halfwayClosed, LightingRenderer.BuildFrame(world, camera, 60, 20, 16, 32).Daylight.ToArray());
        door.AdvanceAnimation(0.25);
        Assert.AreEqual(1, door.OpeningProgress);
    }

    [TestMethod]
    [DataRow("Up", 9, 0)]
    [DataRow("Down", 11, 0)]
    [DataRow("Up", 9, 45)]
    [DataRow("Down", 11, 45)]
    [DataRow("Up", 9, -45)]
    [DataRow("Down", 11, -45)]
    public async Task Gate_VerticalLightBeamSpansClosedDoorWidth(string direction, int firstBeamRow, double angle)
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
            LightAngleLeft = -angle,
            LightAngleRight = angle,
        };
        gate.SpawnTwoState(sprite, "default", null, initialOn: false, position: new Vector2D(10, 10), span: 8);
        var closedSize = gate.ClosedSize;
        gate.SetState(true);
        gate.AdvanceAnimation(0.25);
        world.Objects.Add(gate);

        var lights = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 16, 32).Daylight;
        Assert.HasCount(16, lights);
        var byCell = lights.ToDictionary(rectangle => (rectangle.X / 16, rectangle.Y / 32));
        for (var depth = 0; depth < 2; depth++)
        {
            var firstColumn = 10 + depth * (angle / 45) * 2;
            var beamRow = direction == "Up" ? firstBeamRow - depth : firstBeamRow + depth;
            for (var col = 0; col < closedSize.X; col++)
            {
                var rectangle = byCell[(firstColumn + col, beamRow)];
                Assert.AreEqual(16, rectangle.Width);
                Assert.AreEqual(32, rectangle.Height);
                Assert.AreEqual(-50 * (1 - depth / 2.0), rectangle.Lighting, 1e-9);
            }
        }
    }

    [TestMethod]
    [DataRow(1, 0)]
    [DataRow(-1, 0)]
    [DataRow(1, 45)]
    [DataRow(-1, 45)]
    [DataRow(1, -45)]
    [DataRow(-1, -45)]
    public async Task Gate_HorizontalLightBeamAnglesIndependentlyOfDirection(int direction, double angle)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        world.Objects.Clear();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Door", ["ancient"], "AncientWorld");
        var gate = new Gate2D { LightDirection = new Vector2D(direction, 0), LightDepth = 3, LightStrength = 80, LightAngleTop = -angle, LightAngleBottom = angle };
        gate.SpawnTwoState(sprite, "ancient", null, initialOn: true, position: new Vector2D(20, 5), span: 8);
        world.Objects.Add(gate);

        var lights = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 16, 32).Daylight;
        Assert.HasCount(angle == 0 ? 24 : 25, lights);
        var byCell = lights.ToDictionary(rectangle => (rectangle.X / 16, rectangle.Y / 32));
        for (var depth = 0; depth < 3; depth++)
        {
            var firstColumn = direction > 0 ? 20 + gate.ClosedSize.X : 19;
            var top = 5 + depth * (angle / 45) / 2;
            var firstRow = (int)Math.Floor(top);
            var lastRow = (int)Math.Ceiling(top + 8);
            for (var row = firstRow; row < lastRow; row++)
            {
                var coverage = Math.Min(row + 1, top + 8) - Math.Max(row, top);
                var rectangle = byCell[(firstColumn + direction * depth, row)];
                Assert.AreEqual(16, rectangle.Width);
                Assert.AreEqual(32, rectangle.Height);
                Assert.AreEqual(-80 * (1 - depth / 3.0) * coverage, rectangle.Lighting, 1e-9);
            }
        }
    }

    [TestMethod]
    public async Task Gate_AngledLightClipsAtWorldEdge()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        world.Objects.Clear();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Door", ["ancient"], "AncientWorld");
        var gate = new Gate2D { LightDirection = new Vector2D(1, 0), LightDepth = 3, LightStrength = 80, LightAngleTop = -45, LightAngleBottom = 45 };
        gate.SpawnTwoState(sprite, "ancient", null, initialOn: true, position: new Vector2D(20, 17), span: 8);
        world.Objects.Add(gate);

        var lights = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 16, 32).Daylight;
        Assert.HasCount(8, lights);
        var byCell = lights.ToDictionary(rectangle => (rectangle.X / 16, rectangle.Y / 32));
        for (var depth = 0; depth < 3; depth++)
        {
            for (var row = depth == 2 ? 18 : 17; row < 20; row++)
            {
                var rectangle = byCell[(22 + depth, row)];
                var coverage = depth == 1 && row == 17 ? 0.5 : 1;
                Assert.AreEqual(16, rectangle.Width);
                Assert.AreEqual(32, rectangle.Height);
                Assert.AreEqual(-80 * (1 - depth / 3.0) * coverage, rectangle.Lighting, 1e-9);
            }
        }
    }

    [TestMethod]
    [DataRow(1, 0, 45, 45, -1, 1)]
    [DataRow(-1, 0, 45, 45, -1, 1)]
    [DataRow(0, 1, 45, 45, -1, 1)]
    [DataRow(0, -1, 45, 45, -1, 1)]
    [DataRow(1, 0, 45, 0, -1, 0)]
    [DataRow(-1, 0, 0, 45, 0, 1)]
    [DataRow(0, 1, 45, 0, -1, 0)]
    [DataRow(0, -1, 0, 45, 0, 1)]
    [DataRow(1, 0, -45, -45, 1, -1)]
    [DataRow(-1, 0, -45, 0, 1, 0)]
    [DataRow(0, 1, -45, -45, 1, -1)]
    [DataRow(0, -1, 0, -45, 0, -1)]
    public async Task Gate_EdgeAnglesControlEachSideIndependently(int directionX, int directionY,
        double firstAngle, double secondAngle, double firstSlope, double secondSlope)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        world.Objects.Clear();
        var horizontal = directionX != 0;
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(
            horizontal ? "Door" : "Hatch", ["ancient"], "AncientWorld");
        var gate = new Gate2D
        {
            LightDirection = new Vector2D(directionX, directionY),
            LightDepth = 3,
            LightStrength = 80,
            LightAngleTop = horizontal ? firstAngle : 0,
            LightAngleBottom = horizontal ? secondAngle : 0,
            LightAngleLeft = horizontal ? 0 : firstAngle,
            LightAngleRight = horizontal ? 0 : secondAngle,
        };
        gate.SpawnTwoState(sprite, "ancient", null, initialOn: true, position: new Vector2D(20, 10), span: 8);
        world.Objects.Add(gate);

        var actual = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Daylight
            .ToDictionary(rectangle => (rectangle.X, rectangle.Y));
        var expectedCount = 0;
        for (var depth = 0; depth < 3; depth++)
        {
            var scale = horizontal ? 0.5 : 2;
            var start = (horizontal ? 10 : 20) + depth * firstSlope * scale;
            var end = (horizontal ? 18 : 27) + depth * secondSlope * scale;
            if (end <= start)
            {
                break;
            }
            for (var cell = (int)Math.Floor(start); cell < Math.Ceiling(end); cell++)
            {
                var coverage = Math.Min(cell + 1, end) - Math.Max(cell, start);
                var x = horizontal ? (directionX > 0 ? 22 : 19) + directionX * depth : cell;
                var y = horizontal ? cell : (directionY > 0 ? 11 : 9) + directionY * depth;
                var rectangle = actual[(x, y)];
                Assert.AreEqual(1, rectangle.Width);
                Assert.AreEqual(1, rectangle.Height);
                Assert.AreEqual(-80 * (1 - depth / 3.0) * coverage, rectangle.Lighting, 1e-9);
                expectedCount++;
            }
        }
        Assert.HasCount(expectedCount, actual);
    }

    [TestMethod]
    public async Task Gate_NarrowingStopsAtTheTipWithoutReappearing()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        world.Objects.Clear();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Hatch", ["ancient"], "AncientWorld");
        var gate = new Gate2D
        {
            LightDirection = new Vector2D(0, 1), LightDepth = 8, LightStrength = 80,
            LightAngleLeft = -45, LightAngleRight = -45,
        };
        gate.SpawnTwoState(sprite, "ancient", null, initialOn: true, position: new Vector2D(20, 5), span: 6);
        world.Objects.Add(gate);
        var lights = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Daylight;
        Assert.HasCount(10, lights);
        Assert.AreEqual(6, lights.Min(rectangle => rectangle.Y));
        Assert.AreEqual(7, lights.Max(rectangle => rectangle.Y));
        Assert.AreEqual(-770, lights.Sum(rectangle => rectangle.Lighting), 1e-9);
    }

    [TestMethod]
    [DataRow("LightAngleTop", "NaN", "Right", "LightAngleTop")]
    [DataRow("LightAngleBottom", "Infinity", "Right", "LightAngleBottom")]
    [DataRow("LightAngleLeft", "90", "Down", "LightAngleLeft")]
    [DataRow("LightAngleRight", "-90", "Up", "LightAngleRight")]
    [DataRow("LightAngleTop", "nope", "Right", "LightAngleTop")]
    [DataRow("LightAngleLeft", "0", "Right", "LightAngleLeft")]
    [DataRow("LightAngleRight", "10", "Left", "LightAngleRight")]
    [DataRow("LightAngleTop", "0", "Down", "LightAngleTop")]
    [DataRow("LightAngleBottom", "10", "Up", "LightAngleBottom")]
    public async Task Gate_InvalidEdgeAngle_IsRejected(string key, string value, string direction, string expectedOption)
    {
        const string original = "LightDirection = Right\nLightDepth = 12\nLightStrength = 80\nLightAngleTop = -22.5\nLightAngleBottom = 22.5";
        var options = $"LightDirection = {direction}\nLightDepth = 6\nLightStrength = 80\n{key} = {value}";
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider(original, options), "AncientWorld", subWorld: 1));
        Assert.Contains(expectedOption, error.Message);
    }

    [TestMethod]
    [DataRow("LightAngleTop")]
    [DataRow("LightAngleBottom")]
    [DataRow("LightAngleLeft")]
    [DataRow("LightAngleRight")]
    public async Task Gate_EdgeAngleRequiresABeam(string key)
    {
        const string original = "LightDirection = Right\nLightDepth = 12\nLightStrength = 80\nLightAngleTop = -22.5\nLightAngleBottom = 22.5";
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider(original, $"{key} = 10"), "AncientWorld", subWorld: 1));
        Assert.Contains("LightDirection", error.Message);
    }

    [TestMethod]
    [DataRow("LightAngleTop")]
    [DataRow("LightAngleBottom")]
    [DataRow("LightAngleLeft")]
    [DataRow("LightAngleRight")]
    public async Task EdgeAngle_OnNonGate_IsRejected(string key)
    {
        const string original = "Kind = StaticObject\nSpan = 6";
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider(original, $"{original}\n{key} = 10"), "AncientWorld", subWorld: 1));
        Assert.Contains(key, error.Message);
        Assert.Contains("LadderPlatform", error.Message);
    }

    [TestMethod]
    [DataRow("-22.5", -22.5)]
    [DataRow("0", 0)]
    [DataRow("89.5", 89.5)]
    public async Task Gate_EdgeAngleAcceptsFiniteSignedDegrees(string text, double expected)
    {
        var world = await World2D.LoadAsync(new AreaOverrideProvider("LightAngleBottom = 22.5", $"LightAngleBottom = {text}"),
            "AncientWorld", subWorld: 1);
        var door = world.Objects.OfType<Gate2D>().Single(item => item.LockName == "LockLeft");
        Assert.AreEqual(expected, door.LightAngleBottom);
    }

    [TestMethod]
    [DataRow("LightAngle")]
    [DataRow("LightSpread")]
    [DataRow("LightSpreadTop")]
    [DataRow("LightSpreadBottom")]
    [DataRow("LightSpreadLeft")]
    [DataRow("LightSpreadRight")]
    public async Task Gate_ObsoleteLightOptions_AreRejectedWithReplacementGuidance(string key)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider("Lock = LockLeft", $"Lock = LockLeft\n{key} = 10"), "AncientWorld", subWorld: 1));
        Assert.Contains(key, error.Message);
        Assert.Contains("obsolete", error.Message);
        Assert.Contains("LightAngleTop", error.Message);
        Assert.Contains("LightAngleLeft", error.Message);
    }

    [TestMethod]
    public async Task AncientRoom_InitiallyOpenGateStartsWithFullLightBeam()
    {
        const string gateSettings = "Lock = LockLeft\nOpenDirection = Left\nLightDirection = Right\nLightDepth = 12\nLightStrength = 80\nLightAngleTop = -22.5\nLightAngleBottom = 22.5\nOperateSound = DoorMove";
        var world = await World2D.LoadAsync(new AreaOverrideProvider(gateSettings,
            "Lock = LockLeft\nOpenDirection = Left\nLightDirection = Right\nLightDepth = 12\nLightStrength = 80\nLightAngleTop = -22.5\nLightAngleBottom = 22.5\nInitialState = On\nOperateSound = DoorMove"), "AncientWorld", subWorld: 1);
        world.Objects.RemoveAll(item => item is not Gate2D && item != world.Player);
        var door = world.Objects.OfType<Gate2D>().Single(item => item.LockName == "LockLeft");
        Assert.IsTrue(door.IsOn);
        Assert.AreEqual(1, door.OpeningProgress);
        Assert.IsTrue(door.VerticalSmoothing);
        Assert.HasCount(209, LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 16, 32).Daylight);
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
        const string originalSettings = "Lock = LockLeft\nOpenDirection = Left\nLightDirection = Right\nLightDepth = 12\nLightStrength = 80\nLightAngleTop = -22.5\nLightAngleBottom = 22.5\nOperateSound = DoorMove";
        var replacement = $"Lock = LockLeft\n{options}\nOperateSound = DoorMove";
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new AreaOverrideProvider(originalSettings, replacement), "AncientWorld", subWorld: 1));
        Assert.Contains(expectedOption, error.Message);
    }

    [TestMethod]
    public async Task AttachedEquipment_LightFollowsCarriedArtworkAndDisappearsWhenDeselected()
    {
        var world = await World2D.LoadAsync(new SpriteOverrideProvider("JetPack_inactive_carried_idle_light.txt", "1"), "Throwables");
        var pack = world.Objects.OfType<Collectable2D>().First(item => item.ContainerGearName == "JetPack");
        InteractionHandler.OnCollected(world, world.Player, pack);
        world.ApplyPendingRemovals();
        world.Objects.RemoveAll(body => body != world.Player);
        Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("JetPack")!));
        var camera = new Camera();
        var frame = LightingRenderer.BuildFrame(world, camera, 80, 25, 16, 32);
        var light = Assert.ContainsSingle(frame.Lights);
        Assert.AreEqual(-10, light.Lighting);
        Assert.AreEqual(pack.Position.X * 16, light.X);
        Assert.AreEqual(pack.Position.Y * 32, light.Y);
        Assert.DoesNotContain(pack, world.Objects);
        pack.LightColor = new LightColor(255, 0, 0);
        var colored = Assert.ContainsSingle(LightingRenderer.BuildFrame(world, camera, 80, 25, 16, 32).Lights);
        Assert.AreEqual(pack.LightColor, colored.Color);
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
        var world = await World2D.LoadAsync(new AreaOverrideProvider("Lighting = 80", "Lighting = -40\nLink = BuildingTorches"), "AncientWorld", subWorld: 1);
        var area = world.Objects.OfType<LightingArea2D>().Single();
        var lightSwitch = world.Objects.OfType<Switch2D>().Single(item => item.LinkName == "BuildingTorches");
        Assert.IsFalse(area.IsOn);
        Assert.AreEqual(-40, area.Lighting);
        Assert.IsTrue(lightSwitch.Operate(world));
        Assert.IsTrue(area.IsOn);
        Assert.IsTrue(lightSwitch.Operate(world));
        Assert.IsFalse(area.IsOn);
    }

    [TestMethod]
    [DataRow(0.0, 0.0, 1)]
    [DataRow(0.5, 0.0, 2)]
    [DataRow(0.0, 0.5, 2)]
    [DataRow(0.5, 0.5, 4)]
    [DataRow(0.25, 0.125, 4)]
    public async Task LightMask_DistributesStrengthByWorldCellCoverage(double offsetX, double offsetY, int count)
    {
        var provider = new SpriteOverrideProvider("Torch_on_light.txt", "8\n//end\n8");
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var sprite = await new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], "AncientWorld");
        var lamp = new StaticObject2D();
        lamp.Spawn(sprite, "on", 0, new Vector2D(16 + offsetX, 8 + offsetY));
        lamp.LightColor = new LightColor(255, 0, 0);
        world.Objects.Clear();
        world.Objects.Add(lamp);

        var lights = LightingRenderer.BuildFrame(world, new Camera(), 80, 25, 16, 32).Lights;
        Assert.HasCount(count, lights);
        Assert.IsTrue(lights.All(light => light.Color == lamp.LightColor));
        var byCell = lights.ToDictionary(rectangle => (rectangle.X / 16, rectangle.Y / 32));
        Assert.AreEqual(-80 * (1 - offsetX) * (1 - offsetY), byCell[(10, 5)].Lighting, 1e-9);
        if (offsetX > 0)
        {
            Assert.AreEqual(-80 * offsetX * (1 - offsetY), byCell[(11, 5)].Lighting, 1e-9);
        }
        if (offsetY > 0)
        {
            Assert.AreEqual(-80 * (1 - offsetX) * offsetY, byCell[(10, 6)].Lighting, 1e-9);
        }
        if (offsetX > 0 && offsetY > 0)
        {
            Assert.AreEqual(-80 * offsetX * offsetY, byCell[(11, 6)].Lighting, 1e-9);
        }
        Assert.AreEqual(-80, lights.Sum(rectangle => rectangle.Lighting), 1e-9);
        Assert.IsTrue(lights.All(rectangle => rectangle.Width == 16 && rectangle.Height == 32));
        Assert.AreEqual(new Vector2D(16 + offsetX, 8 + offsetY), lamp.Position);
    }

    [TestMethod]
    public async Task LightMask_NeighbouringCellsAndIndependentSourcesAddBeforeClamping()
    {
        var provider = new SpriteOverrideProvider("Torch_on_light.txt", "88\n//end\n88");
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var sprite = await new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], "AncientWorld");
        world.Objects.Clear();
        for (var index = 0; index < 2; index++)
        {
            var lamp = new StaticObject2D();
            lamp.Spawn(sprite, "on", 0, new Vector2D(16.5, 8));
            world.Objects.Add(lamp);
        }

        var lights = LightingRenderer.BuildFrame(world, new Camera(), 80, 25, 1, 1).Lights;
        CollectionAssert.AreEquivalent(new[]
        {
            new LightingRectangle(10, 5, 1, 1, -80),
            new LightingRectangle(11, 5, 1, 1, -160),
            new LightingRectangle(12, 5, 1, 1, -80),
        }, lights);
    }

    [TestMethod]
    public async Task LightMask_ViewportClippingDoesNotChangeWorldCellCoverage()
    {
        var provider = new SpriteOverrideProvider("Torch_on_light.txt", "8\n//end\n8");
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var sprite = await new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], "AncientWorld");
        var lamp = new StaticObject2D();
        lamp.Spawn(sprite, "on", 0, new Vector2D(15.5, 8));
        world.Objects.Clear();
        world.Objects.Add(lamp);
        var camera = new Camera();
        camera.SnapTo(new Vector2D(20.75, 10), Vector2D.Zero, world.WidthCells, world.HeightCells, 20, 20);
        Assert.AreEqual(10.75, camera.Position.X);

        var light = Assert.ContainsSingle(LightingRenderer.BuildFrame(world, camera, 20, 20, 16, 32).Lights);
        Assert.AreEqual(0, light.X);
        Assert.AreEqual(4, light.Width);
        Assert.AreEqual(32, light.Height);
        Assert.AreEqual(-40, light.Lighting);
    }

    [TestMethod]
    public async Task LightMask_FollowsFractionalPositionAndCamera_EvenWithArtworkOffScreen()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/Torch", ["on"], "AncientWorld");
        var lamp = new StaticObject2D();
        lamp.Spawn(sprite, "on", 0, new Vector2D(60.25, 10.125));
        world.Objects.Clear();
        world.Objects.Add(lamp);
        var camera = new Camera();
        camera.SnapTo(new Vector2D(50, 10), Vector2D.Zero, world.WidthCells, world.HeightCells, 20, 20);
        var frame = LightingRenderer.BuildFrame(world, camera, 20, 20, 16, 32);
        Assert.IsNotEmpty(frame.Lights);
        Assert.IsTrue(frame.Lights.All(rectangle =>
            Math.Abs(rectangle.X / 16 + camera.Position.X - Math.Round(rectangle.X / 16 + camera.Position.X)) < 1e-9 &&
            Math.Abs(rectangle.Y / 32 + camera.Position.Y - Math.Round(rectangle.Y / 32 + camera.Position.Y)) < 1e-9));
        Assert.IsTrue(frame.Lights.All(rectangle => rectangle.X >= 0 && rectangle.X + rectangle.Width <= 320));
        lamp.Position = new Vector2D(100, 10);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 20, 20, 16, 32).Lights);
    }
}
