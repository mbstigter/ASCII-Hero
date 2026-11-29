using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.Rendering;

namespace ASCII_Hero.Tests.Browser;

[TestClass]
public sealed class KeyBindingsPresetTests
{
    private const string Settings = """
        [KeyBindingsPresets]
        Modern = Modern
        Retro = Retro
        Custom = Custom
        [KeyBindings.Modern]
        MoveLeft = A, KeyA
        MoveRight = D, KeyD
        MoveUp = W, KeyW
        MoveDown = S, KeyS
        Jump = Spacebar, Space
        Action = J, KeyJ
        GearWheel = Tab, Tab
        [KeyBindings.Retro]
        MoveLeft = ←, ArrowLeft
        MoveRight = →, ArrowRight
        MoveUp = ↑, ArrowUp
        MoveDown = ↓, ArrowDown
        Jump = Z, KeyZ
        Action = X, KeyX
        GearWheel = Tab, Tab
        [KeyBindings.Custom]
        MoveLeft = H, KeyH
        MoveRight = L, KeyL
        MoveUp = K, KeyK
        MoveDown = N, KeyN
        Jump = U, KeyU
        Action = I, KeyI
        GearWheel = Y, KeyY
        """;

    private static IReadOnlyList<KeyBindingsPreset> Presets() => KeyBindingsPreset.Load(IniDocument.Parse(Settings));

    [TestMethod]
    public void Load_PreservesOrderAndLabelsAndAllowsThirdPreset()
    {
        var presets = Presets();
        CollectionAssert.AreEqual(new[] { "Modern", "Retro", "Custom" }, presets.Select(p => p.Name).ToArray());
        Assert.AreEqual(new KeyBinding("↑", "ArrowUp"), presets[1].MoveUp);
        Assert.AreEqual(new KeyBinding("I", "KeyI"), presets[2].Action);
    }

    [TestMethod]
    [DataRow("Action = X, KeyX", "Action = X, Escape")]
    [DataRow("Action = X, KeyX", "Action = X, Space")]
    [DataRow("Action = X, KeyX", "Action = X, KeyW")]
    [DataRow("Action = X, KeyX", "Action = X, KeyZ")]
    [DataRow("Action = X, KeyX", "Action = X, KeyQ")]
    [DataRow("Action = X, KeyX", "Action = X, NotAKey")]
    [DataRow("Action = X, KeyX", "Action = X")]
    [DataRow("Action = X, KeyX", "Action = {X}, KeyX")]
    public void Load_RejectsInvalidOrConflictingBindings(string original, string replacement)
    {
        var error = Assert.ThrowsExactly<InvalidOperationException>(
            () => KeyBindingsPreset.Load(IniDocument.Parse(Settings.Replace(original, replacement))));
        StringAssert.Contains(error.Message, "KeyBindings.Retro");
    }

    [TestMethod]
    public void Load_RejectsMissingPresetsAndMissingBinding()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => KeyBindingsPreset.Load(IniDocument.Parse("")));
        var error = Assert.ThrowsExactly<InvalidOperationException>(() =>
            KeyBindingsPreset.Load(IniDocument.Parse(Settings.Replace("Action = X, KeyX", ""))));
        StringAssert.Contains(error.Message, "Action");
    }

    [TestMethod]
    public void Load_AllowsDebugKeysForGameplay()
    {
        var settings = Settings.Replace("Action = X, KeyX", "Action = F, KeyF")
            .Replace("Jump = Z, KeyZ", "Jump = O, KeyO");
        var input = new InputState { Preset = KeyBindingsPreset.Load(IniDocument.Parse(settings))[1] };
        input.KeyDown("KeyF");
        input.KeyDown("KeyO");
        Assert.IsTrue(input.IsActionKeyDown);
        Assert.IsTrue(input.IsJumpKeyDown);
        Assert.IsTrue(input.IsFpsToggleKeyDown);
        Assert.IsTrue(input.IsObjectCounterToggleKeyDown);
    }

    [TestMethod]
    public void Input_CombinesCustomAndAlwaysActiveKeysWithoutOldBindings()
    {
        var preset = Presets()[2];
        foreach (var (code, test) in new (string, Func<InputState, bool>)[]
        {
            ("KeyH", i => i.IsLeftKeyDown), ("KeyA", i => i.IsLeftKeyDown), ("ArrowLeft", i => i.IsLeftKeyDown),
            ("KeyL", i => i.IsRightKeyDown), ("KeyD", i => i.IsRightKeyDown), ("ArrowRight", i => i.IsRightKeyDown),
            ("KeyK", i => i.IsUpKeyDown), ("KeyW", i => i.IsUpKeyDown), ("ArrowUp", i => i.IsUpKeyDown),
            ("KeyN", i => i.IsDownKeyDown), ("KeyS", i => i.IsDownKeyDown), ("ArrowDown", i => i.IsDownKeyDown),
            ("KeyU", i => i.IsJumpKeyDown), ("Space", i => i.IsJumpKeyDown),
            ("KeyI", i => i.IsActionKeyDown), ("KeyY", i => i.IsGearRingKeyDown), ("Tab", i => i.IsGearRingKeyDown),
            ("KeyQ", i => i.IsDropKeyDown),
        })
        {
            var input = new InputState { Preset = preset };
            input.KeyDown(code);
            Assert.IsTrue(test(input), code);
            input.KeyUp(code);
            Assert.IsFalse(test(input), code);
        }
        var retro = new InputState { Preset = Presets()[1] };
        retro.KeyDown("KeyZ");
        Assert.IsTrue(retro.IsJumpKeyDown);
        Assert.IsTrue(retro.IsConfirmKeyDown);
        retro.KeyUp("KeyZ");
        retro.KeyDown("KeyX");
        Assert.IsTrue(retro.IsActionKeyDown);
        Assert.IsTrue(retro.IsConfirmKeyDown);
    }

    [TestMethod]
    public void WorldSelection_CyclesOnFreshPressAndKeepsPresetWhenReturning()
    {
        var presets = Presets();
        var screen = new WorldSelectScreen([], 1, presets);
        var input = new InputState { Preset = presets[0] };
        input.KeyDown("ArrowDown");
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        screen.Update(input, 0.1);
        Assert.AreEqual(0, screen.SelectedPresetIndex);
        input.KeyUp("ArrowDown");
        screen.Update(input, 0.1);
        input.KeyDown("KeyS");
        screen.Update(input, 0.1);
        screen.Update(input, 0.1);
        Assert.AreEqual("Retro", screen.SelectedPreset.Name);
        Assert.AreSame(screen.SelectedPreset, input.Preset);
        screen.ResetConfirmation(input);
        screen.Update(input, 0.1);
        Assert.AreEqual("Retro", screen.SelectedPreset.Name);
        input.KeyUp("KeyS");
        screen.Update(input, 0.1);
        input.KeyDown("ArrowUp");
        screen.Update(input, 0.1);
        Assert.AreEqual("Modern", screen.SelectedPreset.Name);
        input.KeyUp("ArrowUp");
        screen.Update(input, 0.1);
        input.KeyDown("KeyW");
        screen.Update(input, 0.1);
        Assert.AreEqual("Custom", screen.SelectedPreset.Name);
    }

    [TestMethod]
    public void EnterMappedToDirection_ConfirmsMenuButStillMovesDuringPlay()
    {
        var settings = Settings.Replace("MoveUp = ↑, ArrowUp", "MoveUp = Enter, Enter");
        var presets = KeyBindingsPreset.Load(IniDocument.Parse(settings));
        var input = new InputState { Preset = presets[1] };
        var screen = new WorldSelectScreen([], 1, [presets[1]]);
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        input.KeyDown("Enter");
        screen.Update(input, 0.1);
        Assert.IsTrue(input.IsUpKeyDown);
        Assert.IsTrue(screen.Confirmed);
        Assert.AreEqual(0, screen.SelectedPresetIndex);
    }

    [TestMethod]
    public void WorldSelection_ChangingPresetDoesNotConfirmWithNewlyMappedHeldKey()
    {
        var presets = Presets();
        var screen = new WorldSelectScreen([], 1, presets);
        var input = new InputState { Preset = presets[0] };
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        input.KeyDown("KeyX");
        input.KeyDown("ArrowDown");
        screen.Update(input, 0.1);
        screen.Update(input, 0.1);
        Assert.AreEqual("Retro", screen.SelectedPreset.Name);
        Assert.IsFalse(screen.Confirmed);
        input.KeyUp("KeyX");
        input.KeyUp("ArrowDown");
        screen.Update(input, 0.1);
        input.KeyDown("KeyX");
        screen.Update(input, 0.1);
        Assert.IsTrue(screen.Confirmed);
    }

    [TestMethod]
    public void ControlsLines_ShowOnlyAdvertisedLabelsInTwoHighlightedLines()
    {
        var presets = Presets();
        CollectionAssert.AreEqual(new[] { "                 {W}", "Control: Move: {A} {S} {D}   Jump: {Spacebar}   Action: {J}   Gear: {Tab}   Drop: {Q}" }, WorldSelectRenderer.ControlsLines(presets[0]));
        CollectionAssert.AreEqual(new[] { "                 {↑}", "Control: Move: {←} {↓} {→}   Jump: {Z}   Action: {X}   Gear: {Tab}   Drop: {Q}" }, WorldSelectRenderer.ControlsLines(presets[1]));
    }

    [TestMethod]
    public async Task Render_SelectedPresetIsCenteredAndKeysUseDarkTint()
    {
        var presets = Presets();
        var input = new InputState { Preset = presets[0] };
        var screen = new WorldSelectScreen([], 1, presets);
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        input.KeyDown("ArrowDown");
        screen.Update(input, 0.1);
        var colors = await InterfaceColors.LoadAsync(new TestColorsProvider());
        var glyphs = WorldSelectRenderer.BuildFrame(screen, colors, viewportWidthCells: 80, viewportHeightCells: 40,
            cellWidthPixels: 8, cellHeightPixels: 16);
        var row = (40 - WorldSelectRenderer.BlockHeight) / 2.0 + WorldSelectRenderer.BlockHeight;
        var top = glyphs.Where(g => g.PixelY == row * 16).OrderBy(g => g.PixelX).ToArray();
        var bottom = glyphs.Where(g => g.PixelY == (row + 1) * 16).OrderBy(g => g.PixelX).ToArray();
        const string expected = "Control: Move: ← ↓ →   Jump: Z   Action: X   Gear: Tab   Drop: Q";
        Assert.AreEqual(expected, string.Concat(bottom.Select(g => g.Character)));
        Assert.AreEqual((80 - expected.Length) / 2.0 * 8, bottom[0].PixelX);
        var up = top.Single(g => g.Character == '↑');
        var down = bottom.Single(g => g.Character == '↓');
        Assert.AreEqual(down.PixelX, up.PixelX);
        Assert.AreEqual("#123456", up.ForeColor);
        Assert.AreEqual("#123456", down.ForeColor);
        Assert.AreEqual("#abcdef", bottom[0].ForeColor);
        Assert.AreEqual("#123456", bottom.Single(g => g.Character == 'X').ForeColor);
    }

    private sealed class TestColorsProvider : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) => Task.FromResult<string?>(
            "[Defaults]\nForeground = Green\n[Green]\nGreenDark = #123456\nGreenNormal = #abcdef\nGreenLight = #ffffff");
    }

    [TestMethod]
    public async Task ShippedSettings_DefineModernAndRetro()
    {
        var content = await new DiskAssetFileProvider().TryReadTextAsync("Assets/Global/Settings.ini");
        Assert.IsNotNull(content);
        var presets = KeyBindingsPreset.Load(IniDocument.Parse(content));
        CollectionAssert.AreEqual(new[] { "Modern", "Retro" }, presets.Select(p => p.Name).ToArray());
        Assert.AreEqual("KeyJ", presets[0].Action.Code);
        Assert.AreEqual("KeyZ", presets[1].Jump.Code);
        Assert.AreEqual("KeyX", presets[1].Action.Code);
    }
}
