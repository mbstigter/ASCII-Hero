using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class GateAnimationTests
{
    private sealed class InitiallyOnSwitchProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            return text is not null && relativePath.EndsWith("DoorsAndHatches_objects.ini", StringComparison.Ordinal)
                ? text.Replace("[ButtonSwitch]", "[ButtonSwitch]\nInitialState = On", StringComparison.Ordinal)
                : text;
        }
    }

    private sealed class IndustrialGateProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            if (text is null || !relativePath.EndsWith("AncientWorld_objects.ini", StringComparison.Ordinal))
            {
                return text;
            }
            text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            const string door = "Asset = Door\nClip = ancient\nMaterial = AncientStone\nKind = Gate";
            const string hatch = "Asset = Hatch\nClip = ancient\nKind = Gate\nMaterial = AncientStone";
            Assert.Contains(door, text);
            Assert.Contains(hatch, text);
            return text.Replace(door, "Asset = Door\nClip = industrial\nKind = Gate", StringComparison.Ordinal)
                .Replace(hatch, "Asset = Hatch\nClip = industrial\nKind = Gate", StringComparison.Ordinal);
        }
    }

    [TestMethod]
    [DataRow("AncientWorld", "ancient")]
    [DataRow("ClassicalWorld", "classical")]
    [DataRow("IndustrialWorld", "industrial")]
    public async Task StyledHatch_FitsBuildingAndKeepsWidthAcrossFrames(string worldName, string clipName)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        var link = worldName.Replace("World", "Hatch", StringComparison.Ordinal);
        var hatch = world.Objects.OfType<Gate2D>().Single(gate => gate.LinkName == link);
        Assert.AreEqual(clipName, hatch.Clip.Name);
        Assert.AreEqual(new Vector2D(101, 7), hatch.ClosedPosition);
        Assert.AreEqual(new Vector2D(7, 1), hatch.ClosedSize);
        var frames = hatch.Clip.Frames;
        Assert.HasCount(3, frames);
        for (var index = 0; index < frames.Count; index++)
        {
            var frame = frames[index];
            Assert.AreEqual(7, frame.Width);
            Assert.AreEqual(index + 1, frame.Height);
        }
        var roofs = world.Objects.Where(body => body.Sprite.Name == "Floor" && body.Position.Y == 7 && body.Position.X >= 86)
            .OrderBy(body => body.Position.X).ToArray();
        Assert.HasCount(2, roofs);
        Assert.AreEqual(new Vector2D(86, 7), roofs[0].Position);
        Assert.AreEqual(15, roofs[0].Frame.Width);
        Assert.AreEqual(hatch.ClosedPosition.X, roofs[0].Position.X + roofs[0].Size.X);
        Assert.AreEqual(hatch.ClosedPosition.X + hatch.ClosedSize.X, roofs[1].Position.X);
        Assert.AreEqual(15, roofs[1].Frame.Width);
        var wall = world.Objects.Single(body => body.Sprite.Name == "Wall" && body.Position.Equals(new Vector2D(87, 8)));
        var door = world.Objects.OfType<Gate2D>().Single(gate => gate.Sprite.Name == "Door");
        Assert.AreEqual(wall.Position.X, door.ClosedPosition.X);
        Assert.AreEqual(wall.Position.Y + wall.Size.Y, door.ClosedPosition.Y);
        var button = world.Objects.OfType<Switch2D>().Single(item => item.LinkName == hatch.LinkName);
        Assert.IsTrue(button.Operate(world));
        hatch.AdvanceAnimation(0.5);
        Assert.IsTrue(hatch.IsPassable);
        Assert.AreEqual(7, hatch.Frame.Width);
        Assert.AreEqual(3, hatch.Frame.Height);
        Assert.IsTrue(button.Operate(world));
        hatch.AdvanceAnimation(0.5);
        Assert.IsFalse(hatch.IsPassable);
        Assert.AreEqual(7, hatch.Frame.Width);
        Assert.AreEqual(1, hatch.Frame.Height);
    }

    [TestMethod]
    [DataRow("Door", "default")]
    [DataRow("Door", "ancient")]
    [DataRow("Door", "industrial")]
    [DataRow("Hatch", "default")]
    [DataRow("Hatch", "ancient")]
    [DataRow("Hatch", "industrial")]
    public async Task Gate_AnimatesBothWaysWhileCollisionChangesImmediately(string asset, string open)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, [open], null);
        var gate = new Gate2D();
        gate.SpawnTwoState(sprite, open, null, initialOn: false, position: new Vector2D(0, 0), span: 8);
        var openClip = sprite.GetClip(open);
        var frames = openClip.Frames.Select(frame => SpriteFrameTiler.Tile(frame, openClip.TileAxis, 8)).ToArray();

        Assert.AreEqual(0.25, openClip.FrameDurationSeconds);
        Assert.IsFalse(gate.IsPassable);
        gate.SetState(true);
        Assert.IsTrue(gate.IsPassable);
        Assert.AreEqual(frames[0].Width, gate.Frame.Width);
        gate.AdvanceAnimation(0.25);
        Assert.AreEqual(frames[1].Width, gate.Frame.Width);
        Assert.AreEqual(frames[1].Height, gate.Frame.Height);
        gate.AdvanceAnimation(0.25);
        Assert.AreEqual(frames[2].Width, gate.Frame.Width);
        Assert.AreEqual(frames[2].Height, gate.Frame.Height);

        gate.SetState(false);
        Assert.IsFalse(gate.IsPassable);
        Assert.AreEqual(open, gate.Clip.Name);
        Assert.AreEqual(frames[2].Height, gate.Frame.Height);
        CollectionAssert.AreEqual(gate.ClosedCollisionRects.ToArray(), gate.CollisionRects.ToArray());
        gate.AdvanceAnimation(0.25);
        Assert.AreEqual(frames[1].Width, gate.Frame.Width);
        Assert.AreEqual(frames[1].Height, gate.Frame.Height);
        CollectionAssert.AreEqual(gate.ClosedCollisionRects.ToArray(), gate.CollisionRects.ToArray());
        gate.AdvanceAnimation(0.25);
        Assert.AreEqual(open, gate.Clip.Name);
        Assert.AreEqual(frames[0].Width, gate.Frame.Width);
        Assert.AreEqual(frames[0].Height, gate.Frame.Height);
        Assert.IsFalse(gate.IsPassable);
        gate.AdvanceAnimation(1);
        Assert.AreEqual(frames[0].Width, gate.Frame.Width);
        Assert.AreEqual(frames[0].Height, gate.Frame.Height);
    }

    [TestMethod]
    [DataRow("Door")]
    [DataRow("Hatch")]
    public async Task IndustrialGate_UsesSteelMaterialAndMatchingAnimation(string asset)
    {
        var provider = new DiskAssetFileProvider();
        var sprite = await new SpriteLoader(provider).LoadAsync(asset, ["ancient", "industrial"], null);
        var ancient = sprite.GetClip("ancient");
        var industrial = sprite.GetClip("industrial");
        Assert.AreEqual("Steel", industrial.DefaultMaterial);
        Assert.AreEqual(TileAxis.None, industrial.TileAxis);
        Assert.AreEqual(ancient.AnimationMode, industrial.AnimationMode);
        Assert.AreEqual(ancient.FrameDurationSeconds, industrial.FrameDurationSeconds);
        Assert.HasCount(ancient.Frames.Count, industrial.Frames);
        var gate = new Gate2D();
        gate.SpawnTwoState(sprite, "industrial", null, initialOn: false, position: new Vector2D(0, 0));
        Assert.AreEqual("Steel", gate.MaterialName);
        for (var index = 0; index < ancient.Frames.Count; index++)
        {
            var source = ancient.Frames[index];
            var frame = industrial.Frames[index];
            Assert.AreEqual(source.Width, frame.Width);
            Assert.AreEqual(source.Height, frame.Height);
        }
    }

    [TestMethod]
    public async Task IndustrialGates_WorldLoadingAppliesSteelPhysics()
    {
        var world = await World2D.LoadAsync(new IndustrialGateProvider(), "AncientWorld");
        var gates = world.Objects.OfType<Gate2D>().Where(gate => gate.Clip.Name == "industrial").ToArray();
        Assert.HasCount(2, gates);
        var steel = world.Materials.Get("Steel");
        foreach (var gate in gates)
        {
            Assert.AreEqual("Steel", gate.MaterialName);
            Assert.AreEqual(steel.Density, gate.Density);
            Assert.AreEqual(steel.Friction, gate.Friction);
            Assert.AreEqual(steel.Restitution, gate.Restitution);
            Assert.AreEqual(steel.Hardness, gate.Hardness);
        }
    }

    [TestMethod]
    [DataRow("Door", "DoorMove")]
    [DataRow("Hatch", "HatchMove")]
    public async Task GateSound_MatchesFullMovementDuration(string asset, string soundName)
    {
        var provider = new DiskAssetFileProvider();
        var sprite = await new SpriteLoader(provider).LoadAsync(asset, ["default"], null);
        var sounds = await SoundLibrary.LoadAsync(provider, null);
        var clip = sprite.GetClip("default");
        var sound = sounds.Definitions.Single(item => item.Name == soundName);

        Assert.AreEqual((clip.Frames.Count - 1) * clip.FrameDurationSeconds!.Value, sound.DurationSeconds, 1e-9);
    }

    [TestMethod]
    [DataRow("Door", "Left")]
    [DataRow("Door", "Right")]
    [DataRow("Hatch", "Up")]
    [DataRow("Hatch", "Down")]
    public async Task Gate_DirectionalOpeningKeepsItsClosedEdgeAndCollisionAnchored(string asset, string direction)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, ["default"], null);
        var closedPosition = new Vector2D(10, 10);
        var gate = new Gate2D
        {
            OpenDirection = direction switch
            {
                "Left" => new Vector2D(-1, 0),
                "Right" => new Vector2D(1, 0),
                "Up" => new Vector2D(0, -1),
                _ => new Vector2D(0, 1),
            }
        };
        gate.SpawnTwoState(sprite, "default", null, initialOn: false, position: closedPosition, span: 8);
        var closedSize = gate.ClosedSize;
        var closedRects = gate.ClosedCollisionRects.ToArray();

        gate.SetState(true);
        gate.AdvanceAnimation(0.5);
        Assert.AreEqual(closedPosition, gate.ClosedPosition);
        if (direction == "Left")
        {
            Assert.AreEqual(closedPosition.X + closedSize.X, gate.Position.X + gate.Frame.Width);
        }
        else if (direction == "Up")
        {
            Assert.AreEqual(closedPosition.Y + closedSize.Y, gate.Position.Y + gate.Frame.Height);
        }
        else
        {
            Assert.AreEqual(closedPosition, gate.Position);
        }
        CollectionAssert.AreEqual(
            gate.LocalCollisionRects.Select(rect => rect.Translate(gate.Position)).ToArray(),
            gate.CollisionRects.ToArray());

        gate.SetState(false);
        CollectionAssert.AreEqual(closedRects, gate.ClosedCollisionRects.ToArray());
        CollectionAssert.AreEqual(closedRects, gate.CollisionRects.ToArray());
        gate.AdvanceAnimation(0.25);
        Assert.AreEqual(closedPosition, gate.ClosedPosition);
        CollectionAssert.AreEqual(closedRects, gate.CollisionRects.ToArray());
        gate.AdvanceAnimation(0.25);
        Assert.AreEqual(closedPosition, gate.Position);
        Assert.AreEqual(0, gate.OpeningProgress);
    }

    [TestMethod]
    [DataRow("Door")]
    [DataRow("Hatch")]
    public async Task Gate_OmittedDirectionKeepsTopLeftFixed(string asset)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, ["default"], null);
        var closedPosition = new Vector2D(10, 10);
        var gate = new Gate2D();
        gate.SpawnTwoState(sprite, "default", null, initialOn: false, position: closedPosition, span: 8);
        gate.SetState(true);
        gate.AdvanceAnimation(0.5);
        Assert.AreEqual(closedPosition, gate.Position);
        Assert.AreEqual(closedPosition, gate.ClosedPosition);
    }

    [TestMethod]
    [DataRow(false, 2)]
    [DataRow(true, 6)]
    public async Task SingleClipGate_InitialStateHoldsItsEndpoint(bool initialOn, int expectedWidth)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Door", ["default"], null);
        var gate = new Gate2D();
        gate.SpawnTwoState(sprite, "default", null, initialOn, new Vector2D(0, 0));
        gate.AdvanceAnimation(2);
        Assert.AreEqual(expectedWidth, gate.Frame.Width);
        Assert.AreEqual(initialOn, gate.IsPassable);
        Assert.AreEqual(initialOn ? 1 : 0, gate.OpeningProgress);
    }

    [TestMethod]
    public async Task Gate_CullingUsesExpandedLeftwardArtworkPosition()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "DoorsAndHatches");
        world.Objects.Clear();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Door", ["default"], null);
        var gate = new Gate2D { OpenDirection = new Vector2D(-1, 0) };
        gate.SpawnTwoState(sprite, "default", null, initialOn: false, position: new Vector2D(10, 5), span: 8);
        gate.SetState(true);
        gate.AdvanceAnimation(0.25);
        world.Objects.Add(gate);

        var camera = new Camera();
        camera.SnapTo(new Vector2D(8, 6), Vector2D.Zero, world.WidthCells, world.HeightCells, 2, 2);
        var glyphs = new WorldRenderer().BuildFrame(world, camera, 2, 2);

        Assert.AreEqual(8, gate.Position.X);
        Assert.IsTrue(glyphs.Any(glyph => glyph.PixelX == 16 && glyph.PixelY == 0));
    }

    [TestMethod]
    public async Task Gate_ReachUsesExpandedArtworkAndClosingUsesAuthoredClosedShape()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: 1);
        var gate = world.Objects.OfType<Gate2D>().Single(item => item.LockName == "LockLeft");
        var closedPosition = gate.ClosedPosition;
        var key = world.Objects.OfType<Key2D>().Single(item => item.LockName == "LockLeft");
        var gear = world.Player.FindGear(Key2D.GearName)!;
        world.Objects.Remove(key);
        gear.Add(key);
        world.Player.SelectedGear = gear;
        gate.SetState(true);
        gate.AdvanceAnimation(0.25);
        Assert.AreEqual(gate.ClosedPosition.X - 2, gate.Position.X);
        world.Player.Position = new Vector2D(gate.Position.X - world.Player.LocalPhysicalBounds.Right - 0.5, gate.Position.Y);

        Assert.IsTrue(world.TryOperateGate());
        Assert.IsFalse(gate.IsOn);
        Assert.AreEqual(closedPosition, gate.ClosedPosition);
        Assert.IsFalse(world.Player.CollisionRects.Any(playerRect => gate.ClosedCollisionRects.Any(playerRect.Overlaps)));
    }

    [TestMethod]
    public async Task LinkedGate_InitiallyOnStartsAtOpenEndpoint()
    {
        var world = await World2D.LoadAsync(new InitiallyOnSwitchProvider(), "DoorsAndHatches");
        var gate = world.Objects.OfType<Gate2D>().Single(item => item.LinkName == "GreyDoor");
        Assert.IsTrue(gate.IsOn);
        Assert.IsTrue(gate.IsPassable);
        Assert.AreEqual(6, gate.Frame.Width);
        gate.AdvanceAnimation(1);
        Assert.AreEqual(6, gate.Frame.Width);
    }

    [TestMethod]
    public async Task TwoClipGate_StillReturnsToClosedClip()
    {
        var original = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Door", ["default"], null);
        var open = original.GetClip("default");
        var closed = new SpriteClip { Name = "closed", Frames = [open.Frames[0]] };
        var sprite = new SpriteAsset
        {
            Name = "TestGate",
            EmptyChar = original.EmptyChar,
            Clips = new Dictionary<string, SpriteClip> { ["closed"] = closed, ["default"] = open },
        };
        var gate = new Gate2D();
        gate.SpawnTwoState(sprite, "closed", "default", initialOn: false, position: new Vector2D(0, 0));
        gate.SetState(true);
        gate.AdvanceAnimation(1);
        gate.SetState(false);
        Assert.AreEqual("default", gate.Clip.Name);
        gate.AdvanceAnimation(1);
        Assert.AreEqual("closed", gate.Clip.Name);
        Assert.AreEqual(2, gate.Frame.Width);
    }

    [TestMethod]
    public async Task TwoClipGate_InitiallyOpenStartsAndStaysAtOpenEndpoint()
    {
        var original = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Door", ["default"], null);
        var loadedOpen = original.GetClip("default");
        var open = new SpriteClip
        {
            Name = loadedOpen.Name,
            Frames = loadedOpen.Frames,
            FrameDurationSeconds = loadedOpen.FrameDurationSeconds,
            AnimationMode = loadedOpen.AnimationMode,
            Reverse = true,
        };
        var closed = new SpriteClip { Name = "closed", Frames = [open.Frames[0]] };
        var sprite = new SpriteAsset
        {
            Name = "TestGate",
            EmptyChar = original.EmptyChar,
            Clips = new Dictionary<string, SpriteClip> { ["closed"] = closed, ["default"] = open },
        };
        var gate = new Gate2D();
        gate.SpawnTwoState(sprite, "closed", "default", initialOn: true, position: new Vector2D(0, 0));
        var openWidth = open.Frames[^1].Width;

        Assert.AreEqual(openWidth, gate.Frame.Width);
        Assert.AreEqual(1, gate.OpeningProgress);
        gate.AdvanceAnimation(1);
        Assert.AreEqual(openWidth, gate.Frame.Width);
        Assert.AreEqual(1, gate.OpeningProgress);
    }

    [TestMethod]
    public async Task Gate_ReversesDirectionDuringMovement()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Door", ["default"], null);
        var gate = new Gate2D();
        gate.SpawnTwoState(sprite, "default", null, initialOn: false, position: new Vector2D(0, 0));
        gate.SetState(true);
        gate.AdvanceAnimation(0.25);
        gate.SetState(false);
        Assert.AreEqual(4, gate.Frame.Width);
        gate.SetState(true);
        Assert.AreEqual(4, gate.Frame.Width);
        gate.AdvanceAnimation(0.25);
        Assert.AreEqual(6, gate.Frame.Width);
        Assert.IsTrue(gate.IsPassable);
    }

    private static readonly string[] expected = ["LeverPull", "HatchMove", "DoorMove"];

    [TestMethod]
    public async Task Switch_RejectsEntireOperationWhenAnyLinkedGateIsBlocked()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "DoorsAndHatches");
        var lever = world.Objects.OfType<Switch2D>().Single(item => item.LinkName == "GreyHatch");
        var hatch = lever.Targets.OfType<Gate2D>().Single();
        var otherGate = world.Objects.OfType<Gate2D>().Single(item => item.LockName == "Blue");
        var crate = world.Objects.OfType<DynamicObject2D>().First();
        lever.Targets.Add(otherGate);
        world.Player.Position = lever.Position;
        Assert.IsTrue(world.TryOperateSwitch());
        hatch.AdvanceAnimation(1);
        otherGate.AdvanceAnimation(1);
        crate.Position = otherGate.Position;
        world.DrainPendingSounds();

        Assert.IsFalse(lever.Operate(world));
        Assert.IsFalse(world.TryOperateSwitch());
        Assert.IsTrue(lever.IsOn);
        Assert.IsTrue(hatch.IsOn);
        Assert.IsTrue(otherGate.IsOn);
        Assert.IsEmpty(world.DrainPendingSounds());

        crate.Position = new Vector2D(0, 0);
        Assert.IsTrue(world.TryOperateSwitch());
        Assert.IsFalse(lever.IsOn);
        Assert.IsFalse(hatch.IsOn);
        Assert.IsFalse(otherGate.IsOn);
        CollectionAssert.AreEqual(expected, world.DrainPendingSounds().ToArray());
    }

    [TestMethod]
    public async Task Switch_RefusesToCloseOnPlayer()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "DoorsAndHatches");
        var button = world.Objects.OfType<Switch2D>().Single(item => item.LinkName == "GreyDoor");
        var gate = button.Targets.OfType<Gate2D>().Single();
        world.Player.Position = button.Position;
        Assert.IsTrue(world.TryOperateSwitch());
        gate.AdvanceAnimation(1);
        button.Position = gate.Position;
        world.Player.Position = gate.Position;
        world.DrainPendingSounds();

        Assert.IsFalse(world.TryOperateSwitch());
        Assert.IsTrue(button.IsOn);
        Assert.IsTrue(gate.IsOn);
        Assert.IsEmpty(world.DrainPendingSounds());
    }

    [TestMethod]
    public async Task KeyGate_RefusesToCloseOnCrate()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "DoorsAndHatches");
        var gate = world.Objects.OfType<Gate2D>().Single(item => item.LockName == "Blue");
        var key = world.Objects.OfType<Key2D>().Single(item => item.LockName == "Blue");
        var gear = world.Player.FindGear(Key2D.GearName)!;
        gear.Add(key);
        world.Objects.Remove(key);
        world.Player.SelectedGear = gear;
        gate.SetState(true);
        gate.AdvanceAnimation(1);
        world.Player.Position = new Vector2D(gate.Position.X - world.Player.Size.X - 0.5, gate.Position.Y);
        world.Objects.OfType<DynamicObject2D>().First().Position = gate.Position;
        world.DrainPendingSounds();

        Assert.IsFalse(world.TryOperateGate());
        Assert.IsTrue(gate.IsOn);
        Assert.IsEmpty(world.DrainPendingSounds());
    }

    [TestMethod]
    public async Task ClosingGate_UsesClosedCollisionCharactersDuringAnimation()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "DoorsAndHatches");
        var gate = world.Objects.OfType<Gate2D>().Single(item => item.LockName == "Blue");
        var closed = gate.Sprite.GetClip("default");
        var empty = new SpriteFrame { Chars = new char[,] { { '.', '.' } }, Fore = new char[1, 2], Back = new char[1, 2] };
        var open = new SpriteClip
        {
            Name = "open",
            Frames = [closed.Frames[0], empty],
            TileAxis = closed.TileAxis,
            AnimationMode = AnimationMode.Once,
            FrameDurationSeconds = 0.25,
        };
        var sprite = new SpriteAsset
        {
            Name = "TestGate",
            EmptyChar = '.',
            Clips = new Dictionary<string, SpriteClip> { ["closed"] = closed, ["open"] = open },
        };
        gate.SpawnTwoState(sprite, "open", null, initialOn: false, position: new Vector2D(10, 10), span: 8);
        world.Objects.RemoveAll(body => body != gate && body != world.Player);
        gate.SetState(true);
        gate.AdvanceAnimation(0.25);
        gate.SetState(false);
        Assert.AreEqual('.', gate.Frame.Chars[0, 0]);
        Assert.AreNotEqual('.', gate.CollisionFrame.Chars[0, 0]);
        world.Player.Position = gate.Position;
        var before = world.Player.Position;

        new CollisionSystem().Resolve(world, 0);

        Assert.AreNotEqual(before, world.Player.Position);
        Assert.IsFalse(gate.IsPassable);
    }
}
