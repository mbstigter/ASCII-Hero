namespace ASCII_Hero.Client.Game.Browser;

/// <summary>Tracks held keys by physical code and their character values for case-sensitive shortcuts.</summary>
public class InputState
{
    private readonly HashSet<string> _pressedKeys = [];
    private readonly Dictionary<string, string> _uppercaseKeysByCode = [];

    public KeyBindingsPreset Preset { get; set; } = KeyBindingsPreset.Modern;

    public void KeyDown(string code, string? key = null)
    {
        _pressedKeys.Add(code);
        if (key is { Length: 1 } && key[0] is >= 'A' and <= 'Z')
        {
            _uppercaseKeysByCode[code] = key;
        }
        else
        {
            _uppercaseKeysByCode.Remove(code);
        }
    }

    public void KeyUp(string code)
    {
        _pressedKeys.Remove(code);
        _uppercaseKeysByCode.Remove(code);
    }

    public bool IsKeyDown(string code) => _pressedKeys.Contains(code);

    private bool IsUppercaseKeyDown(char key) => _uppercaseKeysByCode.Values.Contains(key.ToString());

    public bool IsLeftKeyDown => IsKeyDown("ArrowLeft") || IsKeyDown("KeyA") || IsKeyDown(Preset.MoveLeft.Code);

    public bool IsRightKeyDown => IsKeyDown("ArrowRight") || IsKeyDown("KeyD") || IsKeyDown(Preset.MoveRight.Code);

    /// <summary>Directional up remains separate from jump, including when climbing or hanging.</summary>
    public bool IsUpKeyDown => IsKeyDown("ArrowUp") || IsKeyDown("KeyW") || IsKeyDown(Preset.MoveUp.Code);

    public bool IsDownKeyDown => IsKeyDown("ArrowDown") || IsKeyDown("KeyS") || IsKeyDown(Preset.MoveDown.Code);

    public bool IsJumpKeyDown => IsKeyDown("Space") || IsKeyDown(Preset.Jump.Code);

    // Enter confirms menus; Page Up/Down select interface colors on the world-selection screen.
    private bool IsWorldSelectBindingDown(string code) => code is not ("Enter" or "PageUp" or "PageDown") && IsKeyDown(code);
    public bool IsMenuLeftKeyDown => IsKeyDown("ArrowLeft") || IsKeyDown("KeyA") || IsWorldSelectBindingDown(Preset.MoveLeft.Code);
    public bool IsMenuRightKeyDown => IsKeyDown("ArrowRight") || IsKeyDown("KeyD") || IsWorldSelectBindingDown(Preset.MoveRight.Code);
    public bool IsMenuUpKeyDown => IsKeyDown("ArrowUp") || IsKeyDown("KeyW") || IsWorldSelectBindingDown(Preset.MoveUp.Code);
    public bool IsMenuDownKeyDown => IsKeyDown("ArrowDown") || IsKeyDown("KeyS") || IsWorldSelectBindingDown(Preset.MoveDown.Code);
    public bool IsWorldSelectConfirmKeyDown => IsKeyDown("Enter") || IsKeyDown("Space")
        || IsWorldSelectBindingDown(Preset.Jump.Code) || IsWorldSelectBindingDown(Preset.Action1.Code);

    public bool IsMenuDirectionKey(string code) =>
        code is "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "KeyA" or "KeyD" or "KeyW" or "KeyS"
        || (code != "Enter" && (code == Preset.MoveLeft.Code || code == Preset.MoveRight.Code
            || code == Preset.MoveUp.Code || code == Preset.MoveDown.Code));

    /// <summary>Escape - asks to exit the current world (confirm with a confirm key, cancel with Escape
    /// again). See docs/Decisions.md.</summary>
    public bool IsEscapeKeyDown => IsKeyDown("Escape");

    /// <summary>Primary action: operate, use or throw selected gear; hold to fire equipped thrust equipment.</summary>
    public bool IsAction1KeyDown => IsKeyDown(Preset.Action1.Code);

    /// <summary>Secondary action: drop the selected resource container.</summary>
    public bool IsAction2KeyDown => IsKeyDown(Preset.Action2.Code);

    /// <summary>Enter and the active primary action and jump keys confirm menus and prompts.</summary>
    public bool IsConfirmKeyDown => IsKeyDown("Enter") || IsAction1KeyDown || IsJumpKeyDown;

    /// <summary>Hold to open the gear ring; releasing all gear keys selects the highlighted item.</summary>
    public bool IsGearRingKeyDown => IsKeyDown("Tab") || IsKeyDown(Preset.GearWheel.Code);

    /// <summary>Dev/testing shortcut - toggles the FPS overlay only when uppercase F is pressed.</summary>
    public bool IsFpsToggleKeyDown => IsUppercaseKeyDown('F');

    /// <summary>Dev/testing shortcut - toggles the object-count overlay only when uppercase O is pressed.</summary>
    public bool IsObjectCounterToggleKeyDown => IsUppercaseKeyDown('O');

    /// <summary>Temporary dev/testing shortcut - cycles parallax only when uppercase P is pressed.</summary>
    public bool IsParallaxCycleKeyDown => IsUppercaseKeyDown('P');
}
