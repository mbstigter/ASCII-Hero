using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class FoliageSpriteTests
{
    [TestMethod]
    [DataRow("green")]
    [DataRow("brown")]
    public async Task FloorAndHangingFoliage_LoadAsLowTileablePlants(string color)
    {
        var loader = new SpriteLoader(new DiskAssetFileProvider());
        var floorName = $"floor_{color}";
        var hangingName = $"hanging_{color}";
        var foliage = await loader.LoadAsync("Foliage", [floorName, hangingName], worldName: null);
        var grass = await loader.LoadAsync("Grass", ["floor_green"], worldName: null);
        var clip = foliage.GetClip(floorName);
        var hanging = foliage.GetClip(hangingName);
        var frame = Assert.ContainsSingle(clip.Frames);
        var hangingFrame = Assert.ContainsSingle(hanging.Frames);
        Assert.AreEqual("Plant", foliage.DefaultMaterial);
        Assert.AreEqual(TileAxis.Horizontal, clip.TileAxis);
        Assert.AreEqual(TileAxis.Horizontal, hanging.TileAxis);
        Assert.AreEqual(grass.GetClip("floor_green").Frames[0].Width, frame.Width);
        Assert.AreEqual(2, frame.Height);
        Assert.AreEqual(frame.Width, hangingFrame.Width);
        Assert.AreEqual(frame.Height, hangingFrame.Height);
        var tiled = SpriteFrameTiler.Tile(frame, clip.TileAxis, 24);
        Assert.AreEqual(24, tiled.Width);
        Assert.AreEqual(2, tiled.Height);
        for (var y = 0; y < tiled.Height; y++)
        {
            for (var x = 0; x < tiled.Width; x++)
            {
                Assert.AreEqual(frame.Chars[y, x % frame.Width], tiled.Chars[y, x]);
                Assert.AreEqual(frame.Fore[y, x % frame.Width], tiled.Fore[y, x]);
            }
        }
    }

    [TestMethod]
    [DataRow("green")]
    [DataRow("brown")]
    public async Task WallFoliage_LoadsAndTilesVertically(string color)
    {
        var names = new[] { $"floor_{color}", $"leftwall_{color}", $"rightwall_{color}" };
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Foliage", names, worldName: null);
        foreach (var name in names.Skip(1))
        {
            var clip = sprite.GetClip(name);
            var frame = Assert.ContainsSingle(clip.Frames);
            Assert.AreEqual(TileAxis.Vertical, clip.TileAxis);
            Assert.AreEqual(2, frame.Width);
            Assert.AreEqual(8, frame.Height);
            var tiled = SpriteFrameTiler.Tile(frame, clip.TileAxis, 24);
            Assert.AreEqual(2, tiled.Width);
            Assert.AreEqual(24, tiled.Height);
            for (var y = 0; y < tiled.Height; y++)
            {
                for (var x = 0; x < tiled.Width; x++)
                {
                    Assert.AreEqual(frame.Chars[y % frame.Height, x], tiled.Chars[y, x]);
                    Assert.AreEqual(frame.Fore[y % frame.Height, x], tiled.Fore[y, x]);
                }
            }
        }
    }
}
