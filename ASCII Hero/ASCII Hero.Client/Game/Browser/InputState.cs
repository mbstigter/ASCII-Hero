namespace ASCII_Hero.Client.Game.Browser;

/// <summary>Tracks which keyboard keys are currently held down, keyed by JS KeyboardEvent.code.</summary>
public class InputState
{
    private readonly HashSet<string> _pressedKeys = [];

    public KeyBindingsPreset Preset { get; set; } = KeyBindingsPreset.Modern;

    public void KeyDown(string code) => _pressedKeys.Add(code);

    public void KeyUp(string code) => _pressedKeys.Remove(code);

    public bool IsKeyDown(string code) => _pressedKeys.Contains(code);

    public bool IsLeftKeyDown => IsKeyDown("ArrowLeft") || IsKeyDown("KeyA") || IsKeyDown(Preset.MoveLeft.Code);

    public bool IsRightKeyDown => IsKeyDown("ArrowRight") || IsKeyDown("KeyD") || IsKeyDown(Preset.MoveRight.Code);

    /// <summary>Directional up remains separate from jump, including when climbing or hanging.</summary>
    public bool IsUpKeyDown => IsKeyDown("ArrowUp") || IsKeyDown("KeyW") || IsKeyDown(Preset.MoveUp.Code);

    public bool IsDownKeyDown => IsKeyDown("ArrowDown") || IsKeyDown("KeyS") || IsKeyDown(Preset.MoveDown.Code);

    public bool IsJumpKeyDown => IsKeyDown("Space") || IsKeyDown(Preset.Jump.Code);

    // Enter always confirms menus, even if a preset uses it for a gameplay direction.
    public bool IsMenuLeftKeyDown => IsKeyDown("ArrowLeft") || IsKeyDown("KeyA") || (Preset.MoveLeft.Code != "Enter" && IsKeyDown(Preset.MoveLeft.Code));
    public bool IsMenuRightKeyDown => IsKeyDown("ArrowRight") || IsKeyDown("KeyD") || (Preset.MoveRight.Code != "Enter" && IsKeyDown(Preset.MoveRight.Code));
    public bool IsMenuUpKeyDown => IsKeyDown("ArrowUp") || IsKeyDown("KeyW") || (Preset.MoveUp.Code != "Enter" && IsKeyDown(Preset.MoveUp.Code));
    public bool IsMenuDownKeyDown => IsKeyDown("ArrowDown") || IsKeyDown("KeyS") || (Preset.MoveDown.Code != "Enter" && IsKeyDown(Preset.MoveDown.Code));

    /// <summary>Escape - asks to exit the current world (confirm with a confirm key, cancel with Escape
    /// again). See docs/Decisions.md.</summary>
    public bool IsEscapeKeyDown => IsKeyDown("Escape");

    /// <summary>Action is separate from movement and jump.</summary>
    public bool IsActionKeyDown => IsKeyDown(Preset.Action.Code);

    /// <summary>Enter and the active action and jump keys confirm menus and prompts.</summary>
    public bool IsConfirmKeyDown => IsKeyDown("Enter") || IsActionKeyDown || IsJumpKeyDown;

    /// <summary>Hold to open the gear ring; releasing all gear keys selects the highlighted item.</summary>
    public bool IsGearRingKeyDown => IsKeyDown("Tab") || IsKeyDown(Preset.GearWheel.Code);

    /// <summary>Drop the selected refillable container.</summary>
    public bool IsDropKeyDown => IsKeyDown("KeyQ");

    /// <summary>Dev/testing shortcut - toggles the FPS debug overlay (see
    /// <see cref="GameLoop.OnFrame"/>). "F" is otherwise unused by any gameplay input.</summary>
    public bool IsFpsToggleKeyDown => IsKeyDown("KeyF");

    /// <summary>Dev/testing shortcut - toggles the world object-count debug overlay (see
    /// <see cref="GameLoop.OnFrame"/>). "O" is otherwise unused by any gameplay input.</summary>
    public bool IsObjectCounterToggleKeyDown => IsKeyDown("KeyO");
}
