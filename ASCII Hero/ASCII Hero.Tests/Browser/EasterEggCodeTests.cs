using ASCII_Hero.Client.Game.Menu;

namespace ASCII_Hero.Tests.Browser;

[TestClass]
public sealed class EasterEggCodeTests
{
    [TestMethod]
    [DataRow("AMIGA", "_EasterEggs/Amiga")]
    [DataRow("ATARI", "_EasterEggs/Atari")]
    [DataRow("BREAKOUT", "_EasterEggs/Breakout")]
    public void CompleteUppercaseCode_SelectsWorld(string text, string world)
    {
        var code = new EasterEggCode();
        foreach (var character in text)
        {
            Assert.IsTrue(code.HandleKey(character.ToString()));
        }
        Assert.AreEqual(world, code.WorldName);
        code.Reset();
        Assert.IsNull(code.WorldName);
    }

    [TestMethod]
    [DataRow("X")]
    [DataRow("ArrowLeft")]
    [DataRow("a")]
    public void IncorrectKey_ResetsSequence(string wrongKey)
    {
        var code = new EasterEggCode();
        Assert.IsTrue(code.HandleKey("A"));
        Assert.IsFalse(code.HandleKey(wrongKey));
        Assert.IsFalse(code.HandleKey("M"));
        Assert.IsNull(code.WorldName);
        foreach (var character in "AMIGA")
        {
            Assert.IsTrue(code.HandleKey(character.ToString()));
        }
        Assert.AreEqual("_EasterEggs/Amiga", code.WorldName);
    }

    [TestMethod]
    public void ShiftAndCapsLock_DoNotInterruptUppercaseEntry()
    {
        var code = new EasterEggCode();
        Assert.IsTrue(code.HandleKey("A"));
        Assert.IsFalse(code.HandleKey("Shift"));
        Assert.IsFalse(code.HandleKey("CapsLock"));
        foreach (var character in "TARI")
        {
            Assert.IsTrue(code.HandleKey(character.ToString()));
        }
        Assert.AreEqual("_EasterEggs/Atari", code.WorldName);
    }
}
