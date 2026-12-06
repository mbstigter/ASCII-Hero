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
        var ornaments = world.Objects.Where(body => body.Sprite.Name == "Ornament").ToArray();
        Assert.HasCount(4, ornaments);
        var ceiling = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Position.Equals(new Vector2D(29, 11)));
        var ground = world.Objects.Single(body => body.Sprite.Name == "Floor" && body.Position.Equals(new Vector2D(0, 24)));
        var columns = world.Objects.Where(body => body.Sprite.Name == "Column" && body.IsPassable)
            .OrderBy(body => body.Position.X).ToArray();
        Assert.HasCount(3, columns);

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

            var medallion = ornaments.Single(body => body.Position.Equals(new Vector2D(35 + 10 * bay, 7)));
            Assert.AreEqual(style + "_2", medallion.Clip.Name);
            Assert.IsTrue(medallion.IsPassable);
            Assert.AreEqual(3, medallion.Frame.Width);
            Assert.AreEqual(3, medallion.Frame.Height);

        }
    }
}
