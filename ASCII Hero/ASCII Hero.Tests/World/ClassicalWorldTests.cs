using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class ClassicalWorldTests
{
    [TestMethod]
    [DataRow("Floor", "ancient", "classical", TileAxis.Horizontal)]
    [DataRow("Wall", "ancient", "classical", TileAxis.Vertical)]
    [DataRow("Column", "ancient", "classical", TileAxis.Vertical)]
    [DataRow("ColumnBase", "ancient", "classical", TileAxis.None)]
    [DataRow("ColumnCapital", "ancient", "classical", TileAxis.None)]
    [DataRow("AnchorVertical", "ancient_down", "classical_down", TileAxis.None)]
    [DataRow("AnchorVertical", "ancient_up", "classical_up", TileAxis.None)]
    [DataRow("AnchorHorizontal", "ancient_left", "classical_left", TileAxis.None)]
    [DataRow("AnchorHorizontal", "ancient_right", "classical_right", TileAxis.None)]
    [DataRow("Ornament", "ancient_1", "classical_1", TileAxis.Horizontal)]
    [DataRow("Ornament", "ancient_2", "classical_2", TileAxis.None)]
    public async Task Masonry_PreservesAncientGeometryAndUsesClassicalPalette(string asset, string sourceName, string clipName, TileAxis axis)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, [sourceName, clipName], null);
        var source = Assert.ContainsSingle(sprite.GetClip(sourceName).Frames);
        var clip = sprite.GetClip(clipName);
        var frame = Assert.ContainsSingle(clip.Frames);
        Assert.AreEqual("ClassicalStone", clip.DefaultMaterial);
        Assert.AreEqual(axis, clip.TileAxis);
        Assert.AreEqual(source.Width, frame.Width);
        Assert.AreEqual(source.Height, frame.Height);
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                Assert.AreEqual(source.Chars[y, x], frame.Chars[y, x]);
                var accent = asset is "ColumnBase" or "ColumnCapital";
                var expectedBack = source.Back[y, x] == sprite.EmptyChar ? sprite.EmptyChar
                    : accent && source.Back[y, x] == 'Y' ? '7' : '3';
                var expectedFore = source.Fore[y, x] == sprite.EmptyChar ? sprite.EmptyChar
                    : source.Chars[y, x] is '▀' or '▄' or '▌' or '▐' ? '3'
                    : accent && source.Fore[y, x] == 'X' ? '6' : '2';
                Assert.AreEqual(expectedBack, frame.Back[y, x]);
                Assert.AreEqual(expectedFore, frame.Fore[y, x]);
            }
        }
    }

    [TestMethod]
    [DataRow("Door")]
    [DataRow("Hatch")]
    public async Task Gates_KeepAncientShapesAndWoodColorsWithClassicalGlyph(string asset)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, ["ancient", "classical"], null);
        var source = sprite.GetClip("ancient");
        var clip = sprite.GetClip("classical");
        Assert.AreEqual("Wood", sprite.DefaultMaterial);
        Assert.AreEqual(TileAxis.None, clip.TileAxis);
        Assert.AreEqual(source.FrameDurationSeconds, clip.FrameDurationSeconds);
        Assert.HasCount(3, clip.Frames);
        for (var i = 0; i < clip.Frames.Count; i++)
        {
            var frame = clip.Frames[i];
            var old = source.Frames[i];
            Assert.AreEqual(old.Width, frame.Width);
            Assert.AreEqual(old.Height, frame.Height);
            for (var y = 0; y < frame.Height; y++)
            {
                for (var x = 0; x < frame.Width; x++)
                {
                    Assert.AreEqual(old.Chars[y, x] == '^' ? 'Ш' : old.Chars[y, x], frame.Chars[y, x]);
                    Assert.AreEqual(old.Fore[y, x], frame.Fore[y, x]);
                    Assert.AreEqual(old.Back[y, x], frame.Back[y, x]);
                }
            }
        }
    }

    [TestMethod]
    [DataRow("vertical", TileAxis.Vertical)]
    [DataRow("horizontal", TileAxis.Horizontal)]
    public async Task Ladder_UsesRegularGlyphsAndWoodColors(string direction, TileAxis axis)
    {
        var clipName = "classical_" + direction;
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Ladder", [direction, clipName], null);
        var source = Assert.ContainsSingle(sprite.GetClip(direction).Frames);
        var clip = sprite.GetClip(clipName);
        var frame = Assert.ContainsSingle(clip.Frames);
        Assert.AreEqual("Wood", sprite.DefaultMaterial);
        Assert.AreEqual(axis, clip.TileAxis);
        Assert.AreEqual(source.Width, frame.Width);
        Assert.AreEqual(source.Height, frame.Height);
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                Assert.AreEqual(source.Chars[y, x], frame.Chars[y, x]);
                if (frame.Chars[y, x] != sprite.EmptyChar) Assert.AreEqual('X', frame.Fore[y, x]);
            }
        }
    }

    [TestMethod]
    [DataRow("vertical", TileAxis.Vertical)]
    [DataRow("horizontal", TileAxis.Horizontal)]
    public async Task Pipe_UsesIndustrialGeometryAndWoodColor(string direction, TileAxis axis)
    {
        var industrialName = "industrial_" + direction;
        var classicalName = "classical_" + direction;
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Pipe", [industrialName, classicalName], null);
        var source = Assert.ContainsSingle(sprite.GetClip(industrialName).Frames);
        var clip = sprite.GetClip(classicalName);
        var frame = Assert.ContainsSingle(clip.Frames);
        Assert.AreEqual("Wood", clip.DefaultMaterial);
        Assert.AreEqual(axis, clip.TileAxis);
        Assert.AreEqual(source.Width, frame.Width);
        Assert.AreEqual(source.Height, frame.Height);
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                Assert.AreEqual(source.Chars[y, x], frame.Chars[y, x]);
                Assert.AreEqual('X', frame.Fore[y, x]);
                Assert.AreEqual(source.Back[y, x], frame.Back[y, x]);
            }
        }
    }

    [TestMethod]
    [DataRow("up")]
    [DataRow("down")]
    [DataRow("left")]
    [DataRow("right")]
    public async Task Spikes_ShimmerInClassicalColorsWhileKeepingAncientShapes(string direction)
    {
        var ancientName = "ancient_" + direction;
        var classicalName = "classical_" + direction;
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Spike", [ancientName, classicalName], null);
        var source = Assert.ContainsSingle(sprite.GetClip(ancientName).Frames);
        var clip = sprite.GetClip(classicalName);
        Assert.AreEqual(0.5, clip.FrameDurationSeconds);
        Assert.HasCount(2, clip.Frames);
        Assert.AreEqual(source.Chars[0, 0], clip.Frames[0].Chars[0, 0]);
        Assert.AreEqual(source.Chars[0, 0], clip.Frames[1].Chars[0, 0]);
        Assert.AreEqual('2', clip.Frames[0].Fore[0, 0]);
        Assert.AreEqual('3', clip.Frames[1].Fore[0, 0]);
    }

    [TestMethod]
    public async Task World_HasClassicalAssetsUnlitTorchAndWorkingControls()
    {
        var provider = new DiskAssetFileProvider();
        var names = (await WorldCatalog.LoadWorldNamesAsync(provider)).ToList();
        Assert.AreEqual(names.IndexOf("IndustrialWorld") + 1, names.IndexOf("ClassicalWorld"));
        var summary = await WorldCatalog.LoadAsync(provider, "ClassicalWorld");
        Assert.AreEqual("Classical world", summary.Title);
        Assert.AreEqual('C', summary.WorldBackdrop);
        Assert.HasCount(1, summary.ThumbnailFrames);
        foreach (var frame in summary.ThumbnailFrames)
        {
            Assert.AreEqual('ш', frame.Chars[2, 1]);
            Assert.AreEqual('2', frame.Fore[2, 1]);
            Assert.AreEqual('3', frame.Back[2, 1]);
            Assert.AreEqual('H', frame.Chars[2, 0]);
            for (var y = 1; y <= 6; y++)
            {
                Assert.AreEqual('█', frame.Chars[y, 10]);
                Assert.AreEqual('X', frame.Fore[y, 10]);
            }
        }
        var thumbnail = summary.ThumbnailFrames[0];
        Assert.AreEqual(summary.EmptyChar, thumbnail.Chars[4, 5]);
        Assert.AreEqual('Ī', thumbnail.Chars[5, 5]);
        Assert.AreEqual('X', thumbnail.Fore[5, 5]);
        summary.AdvanceThumbnailAnimation(1);
        Assert.AreSame(thumbnail, summary.CurrentThumbnailFrame);

        var world = await World2D.LoadAsync(provider, "ClassicalWorld");
        var industrial = await World2D.LoadAsync(provider, "IndustrialWorld");
        Assert.AreEqual(industrial.WidthCells, world.WidthCells);
        Assert.AreEqual(industrial.HeightCells, world.HeightCells);
        Assert.AreEqual(industrial.Player.Position, world.Player.Position);
        Assert.IsEmpty(world.Objects.OfType<Portal2D>());
        Assert.IsEmpty(world.Objects.Where(body => body.Sprite.Name == "Light/WallLamp"));
        var torch = Assert.ContainsSingle(world.Objects.Where(body => body.Sprite.Name == "Light/Torch"));
        Assert.AreEqual(new Vector2D(12, 17), torch.Position);
        Assert.AreEqual("off", torch.Clip.Name);
        Assert.AreEqual(50, torch.DimLight);
        Assert.IsNull(torch.Frame.Light);
        var material = world.Materials.Get("ClassicalStone");
        Assert.AreEqual('ш', material.Character);
        Assert.AreEqual('2', material.ForegroundColor);
        Assert.AreEqual('3', material.BackgroundColor);
        var stone = world.Materials.Get("AncientStone");
        Assert.AreEqual(stone.Density, material.Density);
        Assert.AreEqual(stone.Friction, material.Friction);
        Assert.AreEqual(stone.Restitution, material.Restitution);
        Assert.AreEqual(stone.Hardness, material.Hardness);
        string[] masonry = ["Floor", "Wall", "Column", "ColumnBase", "ColumnCapital", "AnchorVertical", "AnchorHorizontal", "Ornament"];
        string[] wooden = ["Ladder", "Pipe", "Door", "Hatch"];
        foreach (var asset in masonry.Concat(wooden).Concat(["Button", "Lever"]))
        {
            var items = world.Objects.Where(body => body.Sprite.Name == asset).ToArray();
            Assert.IsNotEmpty(items, asset);
            foreach (var body in items)
            {
                Assert.StartsWith("classical", body.Clip.Name);
                if (masonry.Contains(asset)) Assert.AreEqual("ClassicalStone", body.MaterialName);
                if (wooden.Contains(asset)) Assert.AreEqual("Wood", body.MaterialName);
            }
        }
        var floor = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Position.Equals(new Vector2D(0, 24)));
        Assert.AreEqual(world.WidthCells, floor.Frame.Width);
        Assert.IsFalse(floor.IsPassable);
        var rope = world.Objects.OfType<Device2D>().Single(body => body.LinkName == "ClassicalRope");
        var lever = world.Objects.OfType<Switch2D>().Single(body => body.LinkName == "ClassicalRope");
        world.Player.Position = lever.Position;
        Assert.IsTrue(world.TryOperateSwitch());
        Assert.AreEqual(rope.RunningConveyorVelocity, rope.ConveyorVelocity);
        var button = world.Objects.OfType<Switch2D>().Single(body => body.LinkName == "ClassicalHatch");
        var hatch = Assert.ContainsSingle(button.Targets.OfType<Gate2D>());
        world.Player.Position = button.Position;
        Assert.IsTrue(world.TryOperateSwitch());
        Assert.IsTrue(hatch.IsPassable);
        var door = world.Objects.OfType<Gate2D>().Single(body => body.LockName == "Classical");
        var key = world.Objects.OfType<Key2D>().Single(body => body.LockName == "Classical");
        var gear = world.Player.FindGear(Key2D.GearName);
        Assert.IsNotNull(gear);
        world.Objects.Remove(key);
        gear.Add(key);
        world.Player.SelectedGear = gear;
        world.Player.Position = door.Position;
        Assert.IsTrue(world.TryOperateGate());
        Assert.IsTrue(door.IsOn);
        Assert.AreEqual(1, gear.Count);
    }
}
