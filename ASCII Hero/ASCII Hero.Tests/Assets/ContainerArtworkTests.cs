using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class ContainerArtworkTests
{
    [TestMethod]
    [DataRow("JetPack")]
    [DataRow("HealthPack")]
    public async Task EmptyClip_MatchesPickupCharactersAndUsesOnlyGreys(string asset)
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
                Assert.IsTrue(empty.Fore[y, x] is ' ' or '1' or '2');
                Assert.IsTrue(empty.Back[y, x] is ' ' or '1' or '2');
            }
        }
    }

    [TestMethod]
    public async Task FuelPack_HasRequestedArtwork()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("FuelPack", ["default"], null);
        var frame = sprite.GetClip("default").Frames[0];
        Assert.AreEqual(1, frame.Width);
        Assert.AreEqual(2, frame.Height);
        Assert.AreEqual('⁔', frame.Chars[0, 0]);
        Assert.AreEqual('*', frame.Chars[1, 0]);
        Assert.AreEqual('M', frame.Fore[0, 0]);
        Assert.AreEqual('N', frame.Fore[1, 0]);
        Assert.AreEqual(' ', frame.Back[0, 0]);
        Assert.AreEqual('M', frame.Back[1, 0]);
    }
}
