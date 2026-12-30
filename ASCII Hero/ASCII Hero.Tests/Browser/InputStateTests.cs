using ASCII_Hero.Client.Game.Browser;

namespace ASCII_Hero.Tests.Browser;

[TestClass]
public sealed class InputStateTests
{
    [TestMethod]
    public void IsJumpKeyDown_StaysTrueWhileHeld()
    {
        var input = new InputState();
        input.KeyDown("Space");

        Assert.IsTrue(input.IsJumpKeyDown);
        Assert.IsTrue(input.IsJumpKeyDown);
    }

    [TestMethod]
    public void IsJumpKeyDown_FalseAfterKeyUp()
    {
        var input = new InputState();
        input.KeyDown("Space");
        input.KeyUp("Space");

        Assert.IsFalse(input.IsJumpKeyDown);
    }

    [TestMethod]
    public void IsUpKeyDown_NeverIncludesJumpKeys()
    {
        var input = new InputState();
        input.KeyDown("Space");
        input.KeyDown("ControlLeft");

        Assert.IsFalse(input.IsUpKeyDown);
    }

    [TestMethod]
    public void IsLeftKeyDown_ArrowAndWasdBothWork()
    {
        var arrow = new InputState();
        arrow.KeyDown("ArrowLeft");
        var wasd = new InputState();
        wasd.KeyDown("KeyA");

        Assert.IsTrue(arrow.IsLeftKeyDown);
        Assert.IsTrue(wasd.IsLeftKeyDown);
    }

    [TestMethod]
    public void IsConfirmKeyDown_ActionOrJumpKeysAndMenuEnter()
    {
        foreach (var code in new[] { "Enter", "KeyJ", "Space" })
        {
            var input = new InputState();
            input.KeyDown(code);
            Assert.IsTrue(input.IsConfirmKeyDown, code);
        }
        foreach (var code in new[] { "KeyE", "ControlLeft" })
        {
            var input = new InputState();
            input.KeyDown(code);
            Assert.IsFalse(input.IsConfirmKeyDown, code);
            Assert.IsFalse(input.IsAction1KeyDown, code);
            Assert.IsFalse(input.IsJumpKeyDown, code);
        }
        var enter = new InputState();
        enter.KeyDown("Enter");
        Assert.IsFalse(enter.IsAction1KeyDown);
    }

    [TestMethod]
    public void DebugShortcuts_RequireUppercaseCharacterAndClearOnKeyUp()
    {
        var input = new InputState();
        input.KeyDown("KeyF", "f");
        input.KeyDown("KeyO", "o");
        input.KeyDown("KeyP", "p");

        Assert.IsFalse(input.IsFpsToggleKeyDown);
        Assert.IsFalse(input.IsObjectCounterToggleKeyDown);
        Assert.IsFalse(input.IsParallaxCycleKeyDown);

        input.KeyUp("KeyF");
        input.KeyUp("KeyO");
        input.KeyUp("KeyP");
        input.KeyDown("KeyF", "F");
        input.KeyDown("KeyO", "O");
        input.KeyDown("KeyP", "P");

        Assert.IsTrue(input.IsFpsToggleKeyDown);
        Assert.IsTrue(input.IsObjectCounterToggleKeyDown);
        Assert.IsTrue(input.IsParallaxCycleKeyDown);

        input.KeyUp("KeyF");
        input.KeyUp("KeyO");
        input.KeyUp("KeyP");
        Assert.IsFalse(input.IsFpsToggleKeyDown);
        Assert.IsFalse(input.IsObjectCounterToggleKeyDown);
        Assert.IsFalse(input.IsParallaxCycleKeyDown);
    }

    [TestMethod]
    public void IsGearRingKeyDown_Tab()
    {
        var input = new InputState();
        input.KeyDown("Tab");

        Assert.IsTrue(input.IsGearRingKeyDown);
        Assert.IsFalse(input.IsConfirmKeyDown);
    }
}
