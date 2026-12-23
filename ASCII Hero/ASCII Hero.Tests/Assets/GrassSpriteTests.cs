using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class GrassSpriteTests
{
    [TestMethod]
    [DataRow("leftwall_brown")]
    [DataRow("leftwall_green")]
    [DataRow("leftwall_toxic")]
    [DataRow("rightwall_brown")]
    [DataRow("rightwall_green")]
    [DataRow("rightwall_toxic")]
    public async Task WallClips_LoadWithOriginalLayout(string name)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Grass", [name], worldName: null);
        var clip = sprite.GetClip(name);
        Assert.AreEqual("Plant", sprite.DefaultMaterial);
        Assert.AreEqual(TileAxis.None, clip.TileAxis);
        var frame = Assert.ContainsSingle(clip.Frames);
        Assert.AreEqual(4, frame.Width);
        Assert.AreEqual(8, frame.Height);
    }

    [TestMethod]
    [DataRow("floor_brown")]
    [DataRow("floor_green")]
    [DataRow("floor_toxic")]
    [DataRow("hanging_brown")]
    [DataRow("hanging_green")]
    [DataRow("hanging_toxic")]
    public async Task FloorAndHangingClips_StillTileHorizontally(string name)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Grass", [name], worldName: null);
        Assert.AreEqual(TileAxis.Horizontal, sprite.GetClip(name).TileAxis);
    }
}
