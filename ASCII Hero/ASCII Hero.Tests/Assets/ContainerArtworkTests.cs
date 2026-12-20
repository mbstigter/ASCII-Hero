using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class ContainerArtworkTests
{
    [TestMethod]
    [DataRow("JetPack")]
    [DataRow("HealthPack")]
    public async Task EmptyClip_MatchesPickupCharacters(string asset)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, ["default", "empty"], null);
        var full = sprite.GetClip("default").Frames[0];
        var empty = sprite.GetClip("empty").Frames[0];
        Assert.AreEqual(full.Width, empty.Width);
        Assert.AreEqual(full.Height, empty.Height);
        for (var y = 0; y < full.Height; y++)
        {
            for (var x = 0; x < full.Width; x++)
            {
                Assert.AreEqual(full.Chars[y, x], empty.Chars[y, x]);
            }
        }
    }

    [TestMethod]
    public async Task JetFuel_HasRequestedArtwork()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("JetFuel", ["default"], null);
        var frame = sprite.GetClip("default").Frames[0];
        Assert.AreEqual(1, frame.Width);
        Assert.AreEqual(2, frame.Height);
        Assert.AreEqual('⁔', frame.Chars[0, 0]);
        Assert.AreEqual('*', frame.Chars[1, 0]);
    }
}
