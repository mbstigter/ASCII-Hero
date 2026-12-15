using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class TreeSpriteTests
{
    [TestMethod]
    [DataRow("small")]
    [DataRow("medium")]
    [DataRow("large")]
    [DataRow("round")]
    public async Task SeasonalTrees_SupportAdjustableTrunkHeights(string size)
    {
        var names = new[] { $"{size}_green", $"{size}_brown" };
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Tree", names, worldName: null);
        foreach (var name in names)
        {
            var clip = sprite.GetClip(name);
            Assert.AreEqual(TileAxis.Vertical, clip.TileAxis);
            Assert.IsNotNull(clip.SectionLayout);
            Assert.AreEqual(0, clip.SectionLayout.EndLength);
            foreach (var trunkHeight in new[] { 1, 2, 3, 5 })
            {
                var span = clip.SectionLayout.StartLength + trunkHeight;
                var tiled = SpriteFrameTiler.Tile(clip.Frames[0], clip.TileAxis, span, clip.SectionLayout);
                Assert.AreEqual(span, tiled.Height);
            }
        }
    }
}
