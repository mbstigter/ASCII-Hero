using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class IndustrialWorldTests
{
    [TestMethod]
    [DataRow("AncientWorld", "Light/Torch")]
    [DataRow("ClassicalWorld", "Light/Torch")]
    [DataRow("IndustrialWorld", "Light/WallLamp")]
    public async Task LeftColonnade_IsNarrowedAndLightIsCentered(string worldName, string lightAsset)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        var roof = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Position.Equals(new Vector2D(5, 11)));
        Assert.AreEqual(15, roof.Frame.Width);
        foreach (var x in new[] { 6, 16 })
        {
            Assert.IsNotNull(world.Objects.Single(body => body.Sprite.Name == "ColumnCapital" && body.Position.Equals(new Vector2D(x, 12))));
            Assert.IsNotNull(world.Objects.Single(body => body.Sprite.Name == "Column" && body.Position.Equals(new Vector2D(x, 14))));
            Assert.IsNotNull(world.Objects.Single(body => body.Sprite.Name == "ColumnBase" && body.Position.Equals(new Vector2D(x, 22))));
        }
        var light = world.Objects.Single(body => body.Sprite.Name == lightAsset && body.Position.Equals(new Vector2D(12, 17)));
        Assert.AreNotEqual(' ', light.Frame.Chars[1, 0]);
        Assert.AreEqual((6 + 3 + 16) / 2.0, light.Position.X + 0.5);
        var pipe = world.Objects.Single(body => body.Sprite.Name == "Pipe" && body.Position.Equals(new Vector2D(21, 8)));
        Assert.IsTrue(pipe.IsClimbable);
    }

    [TestMethod]
    public async Task IndustrialWorld_IsBeforeClassicalAndHasStaticThumbnail()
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
        var thumbnail = Assert.ContainsSingle(summary.ThumbnailFrames);
        summary.AdvanceThumbnailAnimation(1);
        Assert.AreSame(thumbnail, summary.CurrentThumbnailFrame);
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
        Assert.AreEqual(world.Palette.TryGetColor(lamp.Sprite.DefaultForeColor!.Value), bulb.ForeColor);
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
        var bodies = world.Objects.Concat(world.Decorations).ToArray();
        foreach (var asset in masonry.Concat(metal).Concat(switches))
        {
            var items = bodies.Where(body => body.Sprite.Name == asset).ToArray();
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
        foreach (var source in ancient.Objects.Concat(ancient.Decorations).Where(body => masonry.Concat(metal).Concat(switches).Contains(body.Sprite.Name)
            && !(body.Sprite.Name == "Ornament" && body.Clip.Name == "ancient_2")
            && !(body.Sprite.Name == "Floor" && (body.Position.X == 0 || body.Position.X == 78) && body.Position.Y == 24)))
        {
            var match = bodies.Single(body => body.Sprite.Name == source.Sprite.Name && body.Position.Equals(source.Position));
            Assert.AreEqual(source.GetType(), match.GetType(), source.Sprite.Name);
            Assert.AreEqual(source.Size, match.Size, source.Sprite.Name);
            Assert.AreEqual(source.IsPassable, match.IsPassable, source.Sprite.Name);
            Assert.AreEqual(source.IsClimbable, match.IsClimbable, source.Sprite.Name);
            Assert.AreEqual(source.IsHangable, match.IsHangable, source.Sprite.Name);
        }
        var backgroundColumns = world.Decorations.OfType<BackgroundDecoration2D>().Where(body => body.Sprite.Name == "Column").ToArray();
        Assert.HasCount(3, backgroundColumns);
        Assert.IsTrue(backgroundColumns.All(body => body.Clip.Name == "industrial"));
        Assert.IsFalse(world.Objects.Any(body => body.Sprite.Name is "Column" or "ColumnBase" or "ColumnCapital" or "Ornament" && body.IsPassable));
    }

    [TestMethod]
    public async Task IndustrialWorld_LinksAndKeyRemainFunctional()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        var chain = world.Objects.OfType<Device2D>().Single(body => body.LinkName == "IndustrialChain");
        var lever = world.Objects.OfType<Switch2D>().Single(body => body.LinkName == "IndustrialChain");
        Assert.AreEqual(default, chain.ConveyorVelocity);
        world.Player.Position = lever.Position;
        Assert.IsTrue(world.TryOperateSwitch());
        Assert.AreEqual("industrial_on", lever.Clip.Name);
        Assert.AreEqual(chain.RunningConveyorVelocity, chain.ConveyorVelocity);
        Assert.IsLessThan(0, chain.ConveyorVelocity.Y);
        Assert.IsTrue(world.TryOperateSwitch());
        Assert.AreEqual(default, chain.ConveyorVelocity);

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
