using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class AssetTextReaderFrameTerminatorTests
{
    [TestMethod]
    [DataRow("X")]
    [DataRow("X\n//end frame")]
    [DataRow("X\n//end frame\n")]
    [DataRow("X\r\n  //end frame  \r\n")]
    [DataRow("X\n//end")]
    [DataRow("X\n//end\n")]
    public void CharacterLayer_SingleFrameHasNoTrailingEmptyFrame(string content)
    {
        var frame = Assert.ContainsSingle(AssetTextReader.ParseCharsLayer(content, ' '));
        Assert.AreEqual(1, frame.GetLength(0));
        Assert.AreEqual(1, frame.GetLength(1));
        Assert.AreEqual('X', frame[0, 0]);
    }

    [TestMethod]
    [DataRow("A\n//end frame\nB")]
    [DataRow("A\n//end frame\nB\n//end frame")]
    [DataRow("A\n//end frame\nB\n//end")]
    [DataRow("A\n//end\nB\n//end")]
    [DataRow("A\n//end\nB\n//end frame")]
    public void CharacterLayer_MultipleFramesSupportBothMarkers(string content)
    {
        var frames = AssetTextReader.ParseCharsLayer(content, ' ');
        Assert.HasCount(2, frames);
        Assert.AreEqual('A', frames[0][0, 0]);
        Assert.AreEqual('B', frames[1][0, 0]);
    }

    [TestMethod]
    public void ConsecutiveMarkersRetainAnExplicitEmptyFrame()
    {
        var frames = AssetTextReader.ParseCharsLayer("A\n//end frame\n//end frame\nB\n//end frame", ' ');
        Assert.HasCount(3, frames);
        Assert.AreEqual(0, frames[1].GetLength(0));
        Assert.AreEqual('B', frames[2][0, 0]);
    }

    [TestMethod]
    public void SecondaryLayersAndFixedSizeFramesUseTheSameFrameBoundaries()
    {
        const string artwork = "AB\n//end frame\nCD\n//end frame";
        const string colors = "12\n//end frame\n34\n//end frame";
        var characters = AssetTextReader.ParseCharsLayer(artwork, ' ');
        var secondary = AssetTextReader.ParseSecondaryLayer(colors, characters, ' ');
        var fixedFrames = AssetTextReader.ParseFixedSizeFrames(artwork, 2, 1, ' ');
        var fixedSecondary = AssetTextReader.ParseFixedSizeSecondaryFrames(colors, 2, 2, 1, ' ');

        Assert.HasCount(2, secondary);
        Assert.HasCount(2, fixedFrames);
        Assert.HasCount(2, fixedSecondary);
        Assert.AreEqual('3', secondary[1][0, 0]);
        Assert.AreEqual('D', fixedFrames[1][0, 1]);
        Assert.AreEqual('4', fixedSecondary[1][0, 1]);
    }

    [TestMethod]
    public void LightLayer_AcceptsFinalTerminatorAndPreservesEmptyFrame()
    {
        var frames = AssetTextReader.ParseLightLayer("1\n//end frame\n\n//end frame", 2, "Fixture");
        Assert.HasCount(2, frames);
        Assert.AreEqual((byte)1, frames[0][0, 0]);
        Assert.AreEqual(0, frames[1].GetLength(1));
    }

    [TestMethod]
    public void NonMarkerTextRemainsArtwork()
    {
        var frame = Assert.ContainsSingle(AssetTextReader.ParseCharsLayer("//end frame!", ' '));
        Assert.AreEqual("//end frame!".Length, frame.GetLength(1));
        Assert.AreEqual('!', frame[0, frame.GetLength(1) - 1]);
    }
}
