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
        MoveUp = W, KeyW
        MoveLeft = A, KeyA
        MoveDown = S, KeyS
        MoveRight = D, KeyD
        Jump = Spacebar, Space
        Action1 = J, KeyJ
        Action2 = K, KeyK
        GearWheel = Tab, Tab
        [KeyBindings.Retro]
        MoveLeft = ←, ArrowLeft
        MoveRight = →, ArrowRight
        MoveUp = ↑, ArrowUp
        MoveDown = ↓, ArrowDown
        Jump = Z, KeyZ
        Action1 = X, KeyX
        Action2 = C, KeyC
        GearWheel = Tab, Tab
        [KeyBindings.Custom]
        MoveLeft = H, KeyH
        MoveRight = L, KeyL
        MoveUp = K, KeyK
        MoveDown = N, KeyN
        Jump = U, KeyU
        Action1 = I, KeyI
        Action2 = B, KeyB
        GearWheel = Y, KeyY
        """;

    private static readonly string[] ExpectedPresetNames = ["Modern", "Retro", "Custom"];
    private static readonly string[] ExpectedShippedPresetNames = ["Retro", "Modern", "GTA"];
    private static readonly string[] ModernControls = ["", "Move: {W}{A}{S}{D}   Jump: {Spacebar}   Action1: {J}   Action2: {K}   Gear: {Tab}"];
    private static readonly string[] RetroControls = ["", "Move: {←}{→}{↑}{↓}   Jump: {Z}   Action1: {X}   Action2: {C}   Gear: {Tab}"];
    private static readonly string[] GtaControls = ["", "Move: {W}{A}{S}{D}   Jump: {Spacebar}   Action1: {E}   Action2: {Q}   Gear: {Tab}"];

    private static IReadOnlyList<KeyBindingsPreset> Presets() => KeyBindingsPreset.Load(IniDocument.Parse(Settings));

    [TestMethod]
    public void Load_PreservesOrderAndLabelsAndAllowsThirdPreset()
    {
        var presets = Presets();
        CollectionAssert.AreEqual(ExpectedPresetNames, presets.Select(p => p.Name).ToArray());
        Assert.AreEqual(new KeyBinding("↑", "ArrowUp"), presets[1].MoveUp);
        Assert.AreEqual(new KeyBinding("C", "KeyC"), presets[1].Action2);
        Assert.AreEqual(new KeyBinding("I", "KeyI"), presets[2].Action1);
        Assert.AreEqual(new KeyBinding("B", "KeyB"), presets[2].Action2);
    }

    [TestMethod]
    public void WorldSelection_RestoresPresetByIdAcrossRenameAndReordering()
    {
        var settings = Settings.Replace("Custom = Custom", "Custom = Renamed");
        var presets = KeyBindingsPreset.Load(IniDocument.Parse(settings));
        var screen = new WorldSelectScreen([], 1, [presets[2], presets[0], presets[1]]);
        Assert.IsTrue(screen.SelectPreset("CUSTOM"));
        Assert.AreEqual("Custom", screen.SelectedPreset.Id);
        Assert.AreEqual("Renamed", screen.SelectedPreset.Name);
        Assert.AreEqual("KeyI", screen.SelectedPreset.Action1.Code);
        Assert.IsFalse(screen.SelectPreset("removed"));
        Assert.AreEqual("Custom", screen.SelectedPreset.Id);
    }

    [TestMethod]
    [DataRow("Action1 = X, KeyX", "Action1 = X, Escape")]
    [DataRow("Action1 = X, KeyX", "Action1 = X, Space")]
    [DataRow("Action1 = X, KeyX", "Action1 = X, KeyW")]
    [DataRow("Action1 = X, KeyX", "Action1 = X, KeyZ")]
    [DataRow("Action1 = X, KeyX", "Action1 = X, NotAKey")]
    [DataRow("Action1 = X, KeyX", "Action1 = X")]
    [DataRow("Action1 = X, KeyX", "Action1 = {X}, KeyX")]
    [DataRow("Action2 = C, KeyC", "Action2 = X, KeyX")]
    public void Load_RejectsInvalidOrConflictingBindings(string original, string replacement)
    {
        var error = Assert.ThrowsExactly<InvalidOperationException>(
            () => KeyBindingsPreset.Load(IniDocument.Parse(Settings.Replace(original, replacement))));
        Assert.Contains("KeyBindings.Retro", error.Message);
    }

    [TestMethod]
    public void Load_RejectsMissingPresetsAndMissingBinding()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => KeyBindingsPreset.Load(IniDocument.Parse("")));
        var action1Error = Assert.ThrowsExactly<InvalidOperationException>(() =>
            KeyBindingsPreset.Load(IniDocument.Parse(Settings.Replace("Action1 = X, KeyX", ""))));
        Assert.Contains("Action1", action1Error.Message);
        var action2Error = Assert.ThrowsExactly<InvalidOperationException>(() =>
            KeyBindingsPreset.Load(IniDocument.Parse(Settings.Replace("Action2 = C, KeyC", ""))));
        Assert.Contains("Action2", action2Error.Message);
    }

    [TestMethod]
    public void Load_AllowsDebugKeysForGameplay()
    {
        var settings = Settings.Replace("Action1 = X, KeyX", "Action1 = F, KeyF")
            .Replace("Jump = Z, KeyZ", "Jump = O, KeyO");
        var input = new InputState { Preset = KeyBindingsPreset.Load(IniDocument.Parse(settings))[1] };
        input.KeyDown("KeyF", "F");
        input.KeyDown("KeyO", "O");
        Assert.IsTrue(input.IsAction1KeyDown);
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
            ("KeyI", i => i.IsAction1KeyDown), ("KeyB", i => i.IsAction2KeyDown),
            ("KeyY", i => i.IsGearRingKeyDown), ("Tab", i => i.IsGearRingKeyDown),
        })
        {
            var input = new InputState { Preset = preset };
            input.KeyDown(code);
            Assert.IsTrue(test(input), code);
            input.KeyUp(code);
            Assert.IsFalse(test(input), code);
        }
        var q = new InputState { Preset = preset };
        q.KeyDown("KeyQ");
        Assert.IsFalse(q.IsAction1KeyDown);
        Assert.IsFalse(q.IsAction2KeyDown);
        var retro = new InputState { Preset = Presets()[1] };
        retro.KeyDown("KeyZ");
        Assert.IsTrue(retro.IsJumpKeyDown);
        Assert.IsTrue(retro.IsConfirmKeyDown);
        retro.KeyUp("KeyZ");
        retro.KeyDown("KeyX");
        Assert.IsTrue(retro.IsAction1KeyDown);
        Assert.IsTrue(retro.IsConfirmKeyDown);
        retro.KeyUp("KeyX");
        retro.KeyDown("KeyC");
        Assert.IsTrue(retro.IsAction2KeyDown);
        Assert.IsFalse(retro.IsConfirmKeyDown);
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
    public void WorldSelection_PageKeysCycleOnlyOnFreshPressAndDoNotTriggerBindings()
    {
        var settings = Settings.Replace("MoveUp = ↑, ArrowUp", "MoveUp = PgUp, PageUp")
            .Replace("Jump = Z, KeyZ", "Jump = PgDn, PageDown");
        var preset = KeyBindingsPreset.Load(IniDocument.Parse(settings))[1];
        var input = new InputState { Preset = preset };
        var screen = new WorldSelectScreen([], 1, [preset]);
        input.KeyDown("PageUp");
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        screen.Update(input, 0.1);
        Assert.AreEqual(0, screen.ColorCycleDirection);
        input.KeyUp("PageUp");
        screen.Update(input, 0.1);
        input.KeyDown("PageUp");
        screen.Update(input, 0.1);
        Assert.AreEqual(-1, screen.ColorCycleDirection);
        Assert.AreEqual(0, screen.SelectedPresetIndex);
        Assert.IsTrue(input.IsUpKeyDown);
        screen.Update(input, 0.1);
        Assert.AreEqual(0, screen.ColorCycleDirection);
        input.KeyUp("PageUp");
        input.KeyDown("PageDown");
        screen.Update(input, 0.1);
        Assert.AreEqual(1, screen.ColorCycleDirection);
        Assert.IsFalse(screen.Confirmed);
        Assert.IsTrue(input.IsJumpKeyDown);
        screen.ResetConfirmation(input);
        screen.Update(input, 0.1);
        Assert.AreEqual(0, screen.ColorCycleDirection);
        Assert.IsFalse(screen.Confirmed);
    }

    [TestMethod]
    public void WorldSelection_PageKeyMappedToActionCyclesInsteadOfConfirming()
    {
        var settings = Settings.Replace("Action1 = X, KeyX", "Action1 = PgDn, PageDown");
        var preset = KeyBindingsPreset.Load(IniDocument.Parse(settings))[1];
        var input = new InputState { Preset = preset };
        var screen = new WorldSelectScreen([], 1, [preset]);
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);

        input.KeyDown("PageDown");
        screen.Update(input, 0.1);

        Assert.AreEqual(1, screen.ColorCycleDirection);
        Assert.IsFalse(screen.Confirmed);
        Assert.IsTrue(input.IsAction1KeyDown);
        Assert.IsTrue(input.IsConfirmKeyDown);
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
    public void ControlsLines_ShowAdvertisedLabelsInConfiguredOrderAfterBlankLine()
    {
        var presets = Presets();
        CollectionAssert.AreEqual(ModernControls, WorldSelectRenderer.ControlsLines(presets[0]));
        CollectionAssert.AreEqual(RetroControls, WorldSelectRenderer.ControlsLines(presets[1]));
        Assert.AreEqual("Move: {H}{L}{K}{N}   Jump: {U}   Action1: {I}   Action2: {B}   Gear: {Y}",
            WorldSelectRenderer.ControlsLines(presets[2])[1]);
        Assert.IsTrue(presets.All(preset => WorldSelectRenderer.ControlsLines(preset).Max(UIRenderer.GetVisibleLength) <= 80));
    }

    [TestMethod]
    public void ControlsLines_SeparatesLongLabelsAndReflectsCopiedBindings()
    {
        var settings = Settings.Replace("MoveLeft = H, KeyH", "moveleft = Left, KeyH");
        var preset = KeyBindingsPreset.Load(IniDocument.Parse(settings))[2] with { MoveUp = new KeyBinding("Up", "KeyK") };
        Assert.AreEqual("Move: {Left} {L} {Up} {N}   Jump: {U}   Action1: {I}   Action2: {B}   Gear: {Y}",
            WorldSelectRenderer.ControlsLines(preset)[1]);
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
        var row = (40 - WorldSelectRenderer.BlockHeight) / 2.0 + WorldSelectRenderer.BlockHeight + 1;
        var top = glyphs.Where(g => g.PixelY == row * 16).OrderBy(g => g.PixelX).ToArray();
        var bottom = glyphs.Where(g => g.PixelY == (row + 1) * 16).OrderBy(g => g.PixelX).ToArray();
        const string expected = "Move: ←→↑↓   Jump: Z   Action1: X   Action2: C   Gear: Tab";
        Assert.AreEqual(expected, string.Concat(bottom.Select(g => g.Character)));
        Assert.AreEqual((80 - expected.Length) / 2.0 * 8, bottom[0].PixelX);
        Assert.IsEmpty(top);
        Assert.AreEqual("#123456", bottom.Single(g => g.Character == '↑').ForeColor);
        Assert.AreEqual("#123456", bottom.Single(g => g.Character == '↓').ForeColor);
        Assert.AreEqual("#abcdef", bottom[0].ForeColor);
        Assert.AreEqual("#123456", bottom.Single(g => g.Character == 'X').ForeColor);
    }

    private sealed class TestColorsProvider : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) => Task.FromResult<string?>(
            "[Defaults]\nForeground = Green\n[Green]\nGreenDark = #123456\nGreenNormal = #abcdef\nGreenLight = #ffffff");
    }

    [TestMethod]
    public async Task ShippedSettings_DefineRetroAsDefaultAndIncludeModernAndGta()
    {
        var content = await new DiskAssetFileProvider().TryReadTextAsync("Assets/Global/Settings.ini");
        Assert.IsNotNull(content);
        var presets = KeyBindingsPreset.Load(IniDocument.Parse(content));
        CollectionAssert.AreEqual(ExpectedShippedPresetNames, presets.Select(p => p.Name).ToArray());
        Assert.AreEqual("Retro", new WorldSelectScreen([], 1, presets).SelectedPreset.Name);
        Assert.AreEqual("KeyZ", presets[0].Jump.Code);
        Assert.AreEqual("KeyX", presets[0].Action1.Code);
        Assert.AreEqual("KeyC", presets[0].Action2.Code);
        Assert.AreEqual("KeyJ", presets[1].Action1.Code);
        Assert.AreEqual("KeyK", presets[1].Action2.Code);
        Assert.AreEqual("KeyW", presets[2].MoveUp.Code);
        Assert.AreEqual("Space", presets[2].Jump.Code);
        Assert.AreEqual("KeyE", presets[2].Action1.Code);
        Assert.AreEqual("KeyQ", presets[2].Action2.Code);
        Assert.AreEqual("Tab", presets[2].GearWheel.Code);
        CollectionAssert.AreEqual(RetroControls, WorldSelectRenderer.ControlsLines(presets[0]));
        CollectionAssert.AreEqual(ModernControls, WorldSelectRenderer.ControlsLines(presets[1]));
        CollectionAssert.AreEqual(GtaControls, WorldSelectRenderer.ControlsLines(presets[2]));
        Assert.IsLessThanOrEqualTo(80, WorldSelectRenderer.ControlsLines(presets[2]).Max(UIRenderer.GetVisibleLength));
    }
}
