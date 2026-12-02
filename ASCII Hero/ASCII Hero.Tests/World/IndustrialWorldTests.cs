using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class IndustrialWorldTests
{
    [TestMethod]
    public async Task IndustrialWorld_IsBeforeClassicalAndShowsWallLampInThumbnail()
    {
        var provider = new DiskAssetFileProvider();
        var names = (await WorldCatalog.LoadWorldNamesAsync(provider)).ToList();
        var industrialIndex = names.IndexOf("IndustrialWorld");
        Assert.IsGreaterThanOrEqualTo(0, industrialIndex);
        Assert.AreEqual(industrialIndex + 1, names.IndexOf("ClassicalWorld"));
        Assert.AreEqual(industrialIndex + 2, names.IndexOf("AncientWorld"));
        Assert.AreEqual(industrialIndex + 3, names.IndexOf("Throwables"));
        var summary = await WorldCatalog.LoadAsync(provider, "IndustrialWorld");
        Assert.AreEqual("Industrial world", summary.Title);
        Assert.AreEqual('S', summary.WorldBackdrop);
        var thumbnail = Assert.ContainsSingle(summary.ThumbnailFrames);
        var lamp = await new SpriteLoader(provider).LoadAsync("Light/WallLamp", ["off"], "IndustrialWorld");
        var frame = Assert.ContainsSingle(lamp.GetClip("off").Frames);
        Assert.AreEqual('ж', thumbnail.Chars[2, 1]);
        Assert.AreEqual('L', thumbnail.Fore[2, 1]);
        Assert.AreEqual('K', thumbnail.Back[2, 1]);
        for (var y = 0; y < 3; y++)
        {
            Assert.AreEqual(frame.Chars[y, 0], thumbnail.Chars[y + 3, 5]);
            Assert.AreEqual(y == 1 ? 'Z' : 'U', thumbnail.Fore[y + 3, 5]);
            Assert.AreEqual(summary.EmptyChar, thumbnail.Back[y + 3, 5]);
        }
        summary.AdvanceThumbnailAnimation(1);
        Assert.AreSame(thumbnail, summary.CurrentThumbnailFrame);
    }

    [TestMethod]
    [DataRow("AncientWorld", '§', 'X')]
    [DataRow("IndustrialWorld", '█', 'T')]
    public async Task WorldThumbnails_ShowStyleSpecificLadderAndRepositionedPipe(string worldName, char pipeGlyph, char ladderColor)
    {
        var provider = new DiskAssetFileProvider();
        var summary = await WorldCatalog.LoadAsync(provider, worldName);
        var pipeClip = worldName == "AncientWorld" ? "ancient_vertical" : "industrial_vertical";
        var pipe = await new SpriteLoader(provider).LoadAsync("Pipe", [pipeClip], worldName);
        var source = pipe.GetClip(pipeClip).Frames[0];
        foreach (var frame in summary.ThumbnailFrames)
        {
            for (var y = 2; y <= 6; y++)
            {
                Assert.AreEqual('H', frame.Chars[y, 0]);
                Assert.AreEqual(ladderColor, frame.Fore[y, 0]);
                Assert.AreEqual(summary.EmptyChar, frame.Back[y, 0]);
            }
            for (var y = 1; y <= 6; y++)
            {
                Assert.AreEqual(pipeGlyph, frame.Chars[y, 10]);
                Assert.AreEqual(source.Fore[(y - 1) % source.Height, 0], frame.Fore[y, 10]);
                Assert.AreEqual(summary.EmptyChar, frame.Back[y, 10]);
                Assert.AreEqual(summary.EmptyChar, frame.Chars[y, 12]);
            }
        }
    }

    [TestMethod]
    [DataRow("IndustrialWorld")]
    [DataRow("ClassicalWorld")]
    public async Task BuildingWorld_HasNoLampOil(string worldName)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        Assert.IsEmpty(world.Objects.Where(body => body.Sprite.Name == "LampOil"));
    }

    [TestMethod]
    public async Task IndustrialWorld_HasOneUnlitWallLampAndNoTorch()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        Assert.IsEmpty(world.Objects.Where(body => body.Sprite.Name == "Light/Torch"));
        var lamp = Assert.ContainsSingle(world.Objects.Where(body => body.Sprite.Name == "Light/WallLamp"));
        Assert.AreEqual(new Vector2D(12, 17), lamp.Position);
        Assert.AreEqual("off", lamp.Clip.Name);
        Assert.AreEqual("Steel", lamp.MaterialName);
        Assert.IsTrue(lamp.IsPassable);
        Assert.AreEqual(50, lamp.DimLight);
        Assert.IsNull(lamp.Frame.Light);
        var renderer = new WorldRenderer();
        var camera = new Camera();
        var bulb = renderer.BuildFrame(world, camera, 100, 25)
            .Single(glyph => glyph.Character == '⊙' && glyph.PixelX == lamp.Position.X * renderer.CellWidthPixels && glyph.PixelY == (lamp.Position.Y + 1) * renderer.CellHeightPixels);
        Assert.AreEqual(world.Palette.TryGetColor('Z'), bulb.ForeColor);
        lamp.ForeColorOverride = '3';
        bulb = renderer.BuildFrame(world, camera, 100, 25)
            .Single(glyph => glyph.Character == '⊙' && glyph.PixelX == lamp.Position.X * renderer.CellWidthPixels && glyph.PixelY == (lamp.Position.Y + 1) * renderer.CellHeightPixels);
        Assert.AreEqual(world.Palette.TryGetColor('3'), bulb.ForeColor);
    }

    [TestMethod]
    public async Task IndustrialWorld_PreservesLayoutWithIndustrialAssetsAndUnbrokenFloor()
    {
        var provider = new DiskAssetFileProvider();
        var ancient = await World2D.LoadAsync(provider, "AncientWorld");
        var world = await World2D.LoadAsync(provider, "IndustrialWorld");
        Assert.AreEqual('S', world.WorldBackdrop);
        Assert.AreEqual(ancient.WidthCells, world.WidthCells);
        Assert.AreEqual(ancient.HeightCells, world.HeightCells);
        Assert.AreEqual(ancient.Player.Position, world.Player.Position);
        Assert.IsEmpty(world.Objects.OfType<Portal2D>());
        var floor = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Position.Equals(new Vector2D(0, 24)));
        Assert.AreEqual(world.WidthCells, floor.Size.X);
        Assert.AreEqual("IndustrialStone", floor.MaterialName);
        Assert.IsFalse(floor.IsPassable);
        Assert.AreEqual(world.WidthCells, floor.Frame.Width);
        for (var x = 0; x < floor.Frame.Width; x++)
        {
            Assert.AreEqual('^', floor.Frame.Chars[0, x]);
        }

        string[] masonry = ["Floor", "Wall", "Column", "ColumnBase", "ColumnCapital", "AnchorVertical", "AnchorHorizontal", "Ornament"];
        string[] metal = ["Ladder", "Pipe", "Door", "Hatch"];
        string[] switches = ["Button", "Lever"];
        foreach (var asset in masonry.Concat(metal).Concat(switches))
        {
            var items = world.Objects.Where(body => body.Sprite.Name == asset).ToArray();
            Assert.IsNotEmpty(items, asset);
            foreach (var body in items)
            {
                Assert.StartsWith("industrial", body.Clip.Name);
                Assert.IsFalse(body.Clip.Name.Contains("decayed", StringComparison.OrdinalIgnoreCase));
                if (masonry.Contains(asset))
                {
                    Assert.AreEqual("IndustrialStone", body.MaterialName);
                }
                else if (metal.Contains(asset))
                {
                    Assert.AreEqual("Steel", body.MaterialName);
                }
            }
        }
        foreach (var source in ancient.Objects.Where(body => masonry.Concat(metal).Concat(switches).Contains(body.Sprite.Name)
            && !(body.Sprite.Name == "Floor" && (body.Position.X == 0 || body.Position.X == 78) && body.Position.Y == 24)))
        {
            var match = world.Objects.Single(body => body.Sprite.Name == source.Sprite.Name && body.Position.Equals(source.Position));
            Assert.AreEqual(source.Size, match.Size, source.Sprite.Name);
            Assert.AreEqual(source.IsPassable, match.IsPassable, source.Sprite.Name);
            Assert.AreEqual(source.IsClimbable, match.IsClimbable, source.Sprite.Name);
            Assert.AreEqual(source.IsHangable, match.IsHangable, source.Sprite.Name);
        }
        var backgroundColumns = world.Objects.Where(body => body.Sprite.Name == "Column" && body.IsPassable).ToArray();
        Assert.HasCount(3, backgroundColumns);
        Assert.IsTrue(backgroundColumns.All(body => body.Clip.Name == "industrial"));
    }

    [TestMethod]
    public async Task IndustrialWorld_LinksAndKeyRemainFunctional()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        var rope = world.Objects.OfType<Device2D>().Single(body => body.LinkName == "IndustrialRope");
        var lever = world.Objects.OfType<Switch2D>().Single(body => body.LinkName == "IndustrialRope");
        Assert.AreEqual(default, rope.ConveyorVelocity);
        world.Player.Position = lever.Position;
        Assert.IsTrue(world.TryOperateSwitch());
        Assert.AreEqual("industrial_on", lever.Clip.Name);
        Assert.AreEqual(rope.RunningConveyorVelocity, rope.ConveyorVelocity);
        Assert.IsLessThan(0, rope.ConveyorVelocity.Y);
        Assert.IsTrue(world.TryOperateSwitch());
        Assert.AreEqual(default, rope.ConveyorVelocity);

        var button = world.Objects.OfType<Switch2D>().Single(body => body.LinkName == "IndustrialHatch");
        var hatch = Assert.ContainsSingle(button.Targets.OfType<Gate2D>());
        world.Player.Position = button.Position;
        Assert.IsTrue(world.TryOperateSwitch());
        Assert.IsTrue(hatch.IsOn);
        Assert.IsTrue(hatch.IsPassable);
        Assert.AreEqual("industrial_on", button.Clip.Name);

        var door = world.Objects.OfType<Gate2D>().Single(body => body.LockName == "Industrial");
        var key = world.Objects.OfType<Key2D>().Single(body => body.LockName == "Industrial");
        var keyGear = world.Player.FindGear(Key2D.GearName);
        Assert.IsNotNull(keyGear);
        world.Objects.Remove(key);
        keyGear.Add(key);
        world.Player.SelectedGear = keyGear;
        world.Player.Position = door.Position;
        Assert.IsTrue(world.TryOperateGate());
        Assert.IsTrue(door.IsOn);
        Assert.AreEqual(1, keyGear.Count);
    }
}
