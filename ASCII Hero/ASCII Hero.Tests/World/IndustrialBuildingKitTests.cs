using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class IndustrialBuildingKitTests
{
    private sealed class FloorOverrideProvider(string? placementMaterial = null, string? clipMaterial = null) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var text = await _disk.TryReadTextAsync(relativePath);
            if (text is null)
            {
                return null;
            }
            text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            if (relativePath.EndsWith("AncientWorld_objects.ini", StringComparison.Ordinal))
            {
                const string original = "[AncientFloorGround]\n; --- Identity ---\nAsset = Floor\nClip = ancient\nMaterial = AncientStone";
                var replacement = "[AncientFloorGround]\n; --- Identity ---\nAsset = Floor\nClip = industrial";
                if (placementMaterial is not null)
                {
                    replacement += $"\nMaterial = {placementMaterial}";
                }
                Assert.Contains(original, text);
                return text.Replace(original, replacement, StringComparison.Ordinal);
            }
            if (clipMaterial is not null && relativePath.EndsWith("Floor_settings.ini", StringComparison.Ordinal))
            {
                const string original = "[Physics.industrial]\nDefaultMaterial = IndustrialStone";
                Assert.Contains(original, text);
                return text.Replace(original, $"[Physics.industrial]\nDefaultMaterial = {clipMaterial}", StringComparison.Ordinal);
            }
            return text;
        }
    }

    [TestMethod]
    [DataRow("Floor", "ancient", "industrial", TileAxis.Horizontal)]
    [DataRow("Wall", "ancient", "industrial", TileAxis.Vertical)]
    [DataRow("Column", "ancient", "industrial", TileAxis.Vertical)]
    [DataRow("ColumnBase", "ancient", "industrial", TileAxis.None)]
    [DataRow("ColumnCapital", "ancient", "industrial", TileAxis.None)]
    [DataRow("AnchorVertical", "ancient_down", "industrial_down", TileAxis.None)]
    [DataRow("AnchorVertical", "ancient_up", "industrial_up", TileAxis.None)]
    [DataRow("AnchorHorizontal", "ancient_left", "industrial_left", TileAxis.None)]
    [DataRow("AnchorHorizontal", "ancient_right", "industrial_right", TileAxis.None)]
    [DataRow("Ornament", "ancient_1", "industrial_1", TileAxis.Horizontal)]
    [DataRow("Ornament", "ancient_2", "industrial_2", TileAxis.None)]
    public async Task IndustrialClips_CopyAncientGeometryAndUseBrickPalette(string asset, string ancientName, string industrialName, TileAxis axis)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, [ancientName, industrialName], null);
        var ancient = sprite.GetClip(ancientName);
        var industrial = sprite.GetClip(industrialName);
        Assert.AreEqual("AncientStone", sprite.DefaultMaterial);
        Assert.IsNull(ancient.DefaultMaterial);
        Assert.AreEqual("IndustrialStone", industrial.DefaultMaterial);
        Assert.AreEqual(axis, ancient.TileAxis);
        Assert.AreEqual(axis, industrial.TileAxis);
        var oldBody = new StaticObject2D();
        oldBody.Spawn(sprite, ancientName, 0, new Vector2D(0, 0));
        Assert.AreEqual("AncientStone", oldBody.MaterialName);
        var oldFrame = Assert.ContainsSingle(ancient.Frames);
        var frame = Assert.ContainsSingle(industrial.Frames);
        Assert.AreEqual(oldFrame.Width, frame.Width);
        Assert.AreEqual(oldFrame.Height, frame.Height);
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                var character = oldFrame.Chars[y, x];
                Assert.AreEqual(character, frame.Chars[y, x]);
                var expectedBack = oldFrame.Back[y, x] switch
                {
                    'Y' when asset is "ColumnBase" or "ColumnCapital" => 'U',
                    var color when color == sprite.EmptyChar => sprite.EmptyChar,
                    _ => 'K'
                };
                var expectedFore = expectedBack == 'U' ? 'T'
                    : character is '▀' or '▄' or '▌' or '▐' ? 'K'
                    : oldFrame.Fore[y, x] == sprite.EmptyChar ? sprite.EmptyChar : 'L';
                Assert.AreEqual(expectedFore, frame.Fore[y, x]);
                Assert.AreEqual(expectedBack, frame.Back[y, x]);
            }
        }
        if (axis != TileAxis.None)
        {
            var tiled = SpriteFrameTiler.Tile(frame, axis, 17);
            Assert.AreEqual(axis == TileAxis.Horizontal ? 17 : frame.Width, tiled.Width);
            Assert.AreEqual(axis == TileAxis.Vertical ? 17 : frame.Height, tiled.Height);
            for (var y = 0; y < tiled.Height; y++)
            {
                for (var x = 0; x < tiled.Width; x++)
                {
                    Assert.AreEqual(frame.Chars[y % frame.Height, x % frame.Width], tiled.Chars[y, x]);
                    Assert.AreEqual(frame.Fore[y % frame.Height, x % frame.Width], tiled.Fore[y, x]);
                    Assert.AreEqual(frame.Back[y % frame.Height, x % frame.Width], tiled.Back[y, x]);
                }
            }
        }
    }

    [TestMethod]
    public async Task IndustrialFloor_UsesClipMaterialAndKeepsItWhenClipChanges()
    {
        var world = await World2D.LoadAsync(new FloorOverrideProvider(), "AncientWorld");
        var floor = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Clip.Name == "industrial");
        var brick = world.Materials.Get("Brick");
        var material = world.Materials.Get("IndustrialStone");
        Assert.AreEqual('ж', material.Character);
        Assert.AreEqual('L', material.ForegroundColor);
        Assert.AreEqual('K', material.BackgroundColor);
        Assert.AreEqual(brick.Density, material.Density);
        Assert.AreEqual(brick.Friction, material.Friction);
        Assert.AreEqual(brick.Restitution, material.Restitution);
        Assert.AreEqual(brick.Hardness, material.Hardness);
        Assert.AreEqual("IndustrialStone", floor.MaterialName);
        Assert.AreEqual(material.Density, floor.Density);
        Assert.AreEqual(material.Friction, floor.Friction);
        Assert.AreEqual(material.Restitution, floor.Restitution);
        Assert.AreEqual(material.Hardness, floor.Hardness);
        var renderer = new WorldRenderer();
        var glyph = renderer.BuildFrame(world, new Camera(), 100, 50).First(g => g.Character == 'ж');
        Assert.AreEqual(world.Palette.TryGetColor('L'), glyph.ForeColor);
        Assert.AreEqual(world.Palette.TryGetColor('K'), glyph.BackColor);
        floor.SetClip("ancient");
        Assert.AreEqual("IndustrialStone", floor.MaterialName);
        Assert.AreEqual(material.Density, floor.Density);
        var ancientFloor = world.Objects.First(body => body.Sprite.Name == "Floor" && body != floor);
        Assert.AreEqual("AncientStone", ancientFloor.MaterialName);
        Assert.AreEqual(world.Materials.Get("AncientStone").Density, ancientFloor.Density);
    }

    [TestMethod]
    public async Task PlacementMaterial_OverridesClipDefault()
    {
        var world = await World2D.LoadAsync(new FloorOverrideProvider(placementMaterial: "AncientStone"), "AncientWorld");
        var floor = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Clip.Name == "industrial");
        Assert.AreEqual("AncientStone", floor.MaterialName);
        Assert.AreEqual(world.Materials.Get("AncientStone").Density, floor.Density);
        var renderer = new WorldRenderer();
        Assert.IsTrue(renderer.BuildFrame(world, new Camera(), 100, 50).Any(g =>
            g.Character == '₪' && g.PixelX == floor.Position.X * renderer.CellWidthPixels && g.PixelY == floor.Position.Y * renderer.CellHeightPixels));
        floor.SetClip("ancient");
        Assert.AreEqual("AncientStone", floor.MaterialName);
    }

    [TestMethod]
    public async Task UndefinedClipMaterial_IsRejectedButCanBeOverridden()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new FloorOverrideProvider(clipMaterial: "MissingStone"), "AncientWorld"));
        Assert.Contains("MissingStone", error.Message);
        var world = await World2D.LoadAsync(new FloorOverrideProvider(placementMaterial: "Brick", clipMaterial: "MissingStone"), "AncientWorld");
        Assert.AreEqual("Brick", world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Clip.Name == "industrial").MaterialName);
    }

    [TestMethod]
    public async Task EmptyClipMaterial_IsRejected()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new FloorOverrideProvider(clipMaterial: ""), "AncientWorld"));
        Assert.Contains("[Physics.industrial]", error.Message);
    }

    private sealed class MemoryProvider(Dictionary<string, string> files) : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) =>
            Task.FromResult(files.GetValueOrDefault(relativePath));
    }

    [TestMethod]
    public async Task ClipSwitch_DoesNotAssignMaterialAfterMateriallessSpawn()
    {
        var provider = new MemoryProvider(new Dictionary<string, string>
        {
            ["Assets/Global/Sprites/Thing/Thing_settings.ini"] = "[Physics.on]\nDefaultMaterial = Brick",
            ["Assets/Global/Sprites/Thing/Thing_off_characters.txt"] = "x",
            ["Assets/Global/Sprites/Thing/Thing_on_characters.txt"] = "x",
        });
        var sprite = await new SpriteLoader(provider).LoadAsync("Thing", ["off", "on"], null);
        var body = new StaticObject2D();
        body.Spawn(sprite, "off", 0, new Vector2D(0, 0));
        Assert.IsNull(body.MaterialName);
        body.SetClip("on");
        Assert.IsNull(body.MaterialName);
    }
}
