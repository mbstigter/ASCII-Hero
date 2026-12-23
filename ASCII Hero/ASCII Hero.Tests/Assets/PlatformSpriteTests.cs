using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class PlatformSpriteTests
{
    [TestMethod]
    [DataRow("ancient", "AncientStone")]
    [DataRow("classical", "ClassicalStone")]
    [DataRow("industrial", "IndustrialStone")]
    public async Task Platform_PreservesEndsAndRepeatsMiddle(string name, string material)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Platform", [name], worldName: null);
        var clip = sprite.GetClip(name);
        Assert.AreEqual(material, clip.DefaultMaterial);
        Assert.AreEqual(TileAxis.Horizontal, clip.TileAxis);
        Assert.IsNotNull(clip.SectionLayout);
        Assert.AreEqual(1, clip.SectionLayout.StartLength);
        Assert.AreEqual(1, clip.SectionLayout.EndLength);
        var frame = Assert.ContainsSingle(clip.Frames);
        Assert.AreEqual(5, frame.Width);
        foreach (var span in new[] { 3, 5, 7, 11 })
        {
            var tiled = SpriteFrameTiler.Tile(frame, clip.TileAxis, span, clip.SectionLayout);
            Assert.AreEqual(span, tiled.Width);
            Assert.AreEqual(frame.Height, tiled.Height);
            for (var y = 0; y < frame.Height; y++)
            {
                for (var x = 0; x < span; x++)
                {
                    var source = x == 0 ? 0 : x == span - 1 ? frame.Width - 1 : 1 + (x - 1) % (frame.Width - 2);
                    Assert.AreEqual(frame.Chars[y, source], tiled.Chars[y, x]);
                    Assert.AreEqual(frame.Fore[y, source], tiled.Fore[y, x]);
                    Assert.AreEqual(frame.Back[y, source], tiled.Back[y, x]);
                }
            }
        }
    }
}
