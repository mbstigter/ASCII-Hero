using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class OrnamentPlacementTests
{
    [TestMethod]
    [DataRow("AncientWorld", "ancient")]
    [DataRow("IndustrialWorld", "industrial")]
    [DataRow("ClassicalWorld", "classical")]
    public async Task Colonnade_ContainsCenteredBandsAndMedallionsOnly(string worldName, string style)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        var ornaments = world.Decorations.OfType<BackgroundDecoration2D>().Where(body => body.Sprite.Name == "Ornament").ToArray();
        Assert.HasCount(4, ornaments);
        Assert.IsFalse(world.Objects.Any(body => body.Sprite.Name == "Ornament"));
        var ceiling = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Position.Equals(new Vector2D(29, 11)));
        var ground = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Position.Equals(new Vector2D(0, 24)));
        var columns = world.Decorations.OfType<BackgroundDecoration2D>().Where(body => body.Sprite.Name == "Column")
            .OrderBy(body => body.Position.X).ToArray();
        Assert.HasCount(3, columns);
        Assert.IsFalse(world.Objects.Any(body => body.Sprite.Name is "Column" or "ColumnBase" or "ColumnCapital" && body.IsPassable));
        Assert.HasCount(3, world.Decorations.OfType<BackgroundDecoration2D>().Where(body => body.Sprite.Name == "ColumnCapital"));
        Assert.HasCount(3, world.Decorations.OfType<BackgroundDecoration2D>().Where(body => body.Sprite.Name == "ColumnBase"));

        for (var bay = 0; bay < 2; bay++)
        {
            var left = columns[bay];
            var right = columns[bay + 1];
            var x = 33 + 10 * bay;
            var band = ornaments.Single(body => body.Position.Equals(new Vector2D(x, 15)));
            Assert.AreEqual(style + "_1", band.Clip.Name);
            Assert.IsTrue(band.IsPassable);
            Assert.AreEqual(TileAxis.Horizontal, band.Clip.TileAxis);
            var unit = Assert.ContainsSingle(band.Clip.Frames);
            Assert.AreEqual(6, unit.Height);
            Assert.AreEqual(7, band.Frame.Width);
            Assert.AreEqual(6, band.Frame.Height);
            Assert.AreEqual(left.Position.X + left.Frame.Width, band.Position.X);
            Assert.AreEqual(right.Position.X, band.Position.X + band.Frame.Width);
            Assert.AreEqual(band.Position.Y - (ceiling.Position.Y + ceiling.Frame.Height),
                ground.Position.Y - (band.Position.Y + band.Frame.Height));

            var width = style == "industrial" ? 7 : 5;
            var height = style == "classical" ? 5 : style == "ancient" ? 4 : 3;
            var position = new Vector2D(x + (7 - width) / 2, style == "industrial" ? 7 : 6);
            var medallion = ornaments.Single(body => body.Position.Equals(position));
            Assert.AreEqual(style + "_2", medallion.Clip.Name);
            Assert.IsTrue(medallion.IsPassable);
            Assert.AreEqual(width, medallion.Frame.Width);
            Assert.AreEqual(height, medallion.Frame.Height);

        }
    }

    [TestMethod]
    [DataRow("industrial_1")]
    [DataRow("classical_1")]
    [DataRow("ancient_1")]
    public async Task CarvedBands_RepeatAtPartialAndMultipleSpans(string clipName)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Ornament", [clipName], null);
        var clip = sprite.GetClip(clipName);
        var frame = Assert.ContainsSingle(clip.Frames);
        Assert.AreEqual(TileAxis.Horizontal, clip.TileAxis);
        foreach (var span in new[] { 3, 7, 8, 11, 19 })
        {
            var tiled = SpriteFrameTiler.Tile(frame, clip.TileAxis, span);
            Assert.AreEqual(span, tiled.Width);
            Assert.AreEqual(frame.Height, tiled.Height);
            for (var y = 0; y < tiled.Height; y++)
            {
                for (var x = 0; x < tiled.Width; x++)
                {
                    Assert.AreEqual(frame.Chars[y, x % frame.Width], tiled.Chars[y, x]);
                    Assert.AreEqual(frame.Fore[y, x % frame.Width], tiled.Fore[y, x]);
                    Assert.AreEqual(frame.Back[y, x % frame.Width], tiled.Back[y, x]);
                }
            }
        }
    }
}
