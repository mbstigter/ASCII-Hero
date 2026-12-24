using System.Text.RegularExpressions;
using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Client.Game.Browser;

public sealed record KeyBinding(string Label, string Code);

/// <summary>One advertised binding per function; the standard supplementary keys are applied by InputState.</summary>
public sealed partial record KeyBindingsPreset(
    string Name, KeyBinding MoveLeft, KeyBinding MoveRight, KeyBinding MoveUp, KeyBinding MoveDown,
    KeyBinding Jump, KeyBinding Action1, KeyBinding Action2, KeyBinding GearWheel)
{
    // InputState can also be used independently of asset loading, e.g. by physics tests.
    public static KeyBindingsPreset Modern { get; } = new(
        "Modern", new("A", "KeyA"), new("D", "KeyD"), new("W", "KeyW"), new("S", "KeyS"),
        new("Spacebar", "Space"), new("J", "KeyJ"), new("K", "KeyK"), new("Tab", "Tab"));

    /// <summary>Stable settings identifier, independent of the displayed name and list order.</summary>
    public string Id { get; init; } = Name;

    private enum MovementDirection { Left, Right, Up, Down }

    private IReadOnlyList<MovementDirection> MovementOrder { get; init; } =
        [MovementDirection.Up, MovementDirection.Left, MovementDirection.Down, MovementDirection.Right];

    /// <summary>Movement bindings in their configured display order.</summary>
    public IReadOnlyList<KeyBinding> MovementBindings => [.. MovementOrder.Select(direction => direction switch
    {
        MovementDirection.Left => MoveLeft,
        MovementDirection.Right => MoveRight,
        MovementDirection.Up => MoveUp,
        MovementDirection.Down => MoveDown,
        _ => throw new InvalidOperationException($"Unknown movement direction: {direction}."),
    })];

    public static IReadOnlyList<KeyBindingsPreset> Load(IniDocument settings)
    {
        var entries = settings.Section("KeyBindingsPresets");
        if (entries.Count == 0)
        {
            throw new InvalidOperationException("Global/Settings.ini must list at least one [KeyBindingsPresets] entry.");
        }

        var presets = new List<KeyBindingsPreset>();
        foreach (var (id, name) in entries)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException("Preset identifiers and names must not be empty.");
            }

            var section = $"KeyBindings.{id}";
            KeyBinding Read(string key)
            {
                var value = settings.TryGetValue(section, key);
                var parts = value?.Split(',');
                if (parts is null || parts.Length != 2)
                {
                    throw new InvalidOperationException($"[{section}] {key} must contain a label and key code separated by a comma.");
                }
                var label = parts[0].Trim();
                var code = parts[1].Trim();
                if (code == "Escape")
                {
                    throw new InvalidOperationException($"[{section}] {key} cannot use Escape, which is reserved for cancel/exit.");
                }
                if (label.Length == 0 || label.Any(c => char.IsControl(c) || char.IsSurrogate(c) || c is '{' or '}') || !IsSupportedCode(code))
                {
                    throw new InvalidOperationException($"[{section}] {key} has an invalid label or unsupported keyboard code '{code}'.");
                }
                return new KeyBinding(label, code);
            }

            var movementNames = new Dictionary<string, MovementDirection>(StringComparer.OrdinalIgnoreCase)
            {
                [nameof(MoveLeft)] = MovementDirection.Left,
                [nameof(MoveRight)] = MovementDirection.Right,
                [nameof(MoveUp)] = MovementDirection.Up,
                [nameof(MoveDown)] = MovementDirection.Down,
            };
            var preset = new KeyBindingsPreset(name, Read("MoveLeft"), Read("MoveRight"), Read("MoveUp"), Read("MoveDown"),
                Read("Jump"), Read("Action1"), Read("Action2"), Read("GearWheel"))
            {
                Id = id,
                MovementOrder = [.. settings.Section(section).Keys.Where(movementNames.ContainsKey).Select(key => movementNames[key])],
            };
            Validate(preset, section);
            presets.Add(preset);
        }
        return presets;
    }

    [GeneratedRegex(@"^(Key[A-Z]|Digit[0-9]|Numpad[0-9]|F([1-9]|1[0-9]|2[0-4]))$")]
    private static partial Regex SupportedCodePattern();

    private static bool IsSupportedCode(string code) =>
        SupportedCodePattern().IsMatch(code) ||
        code is "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "Space" or "Tab" or "Enter" or "NumpadEnter"
            or "ControlLeft" or "ControlRight" or "ShiftLeft" or "ShiftRight" or "AltLeft" or "AltRight" or "MetaLeft" or "MetaRight"
            or "CapsLock" or "NumLock" or "ScrollLock" or "Pause" or "PrintScreen" or "Backspace" or "ContextMenu"
            or "Backquote" or "Minus" or "Equal" or "BracketLeft" or "BracketRight" or "Backslash"
            or "Semicolon" or "Quote" or "Comma" or "Period" or "Slash" or "IntlBackslash" or "IntlRo" or "IntlYen"
            or "Insert" or "Delete" or "Home" or "End" or "PageUp" or "PageDown"
            or "NumpadAdd" or "NumpadSubtract" or "NumpadMultiply" or "NumpadDivide" or "NumpadDecimal";

    private static void Validate(KeyBindingsPreset preset, string section)
    {
        var functions = new (string Name, string[] Codes)[]
        {
            ("MoveLeft", ["ArrowLeft", "KeyA", preset.MoveLeft.Code]),
            ("MoveRight", ["ArrowRight", "KeyD", preset.MoveRight.Code]),
            ("MoveUp", ["ArrowUp", "KeyW", preset.MoveUp.Code]),
            ("MoveDown", ["ArrowDown", "KeyS", preset.MoveDown.Code]),
            ("Jump", ["Space", preset.Jump.Code]),
            ("Action1", [preset.Action1.Code]),
            ("Action2", [preset.Action2.Code]),
            ("GearWheel", ["Tab", preset.GearWheel.Code]),
        };
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, codes) in functions)
        {
            foreach (var code in codes.Distinct(StringComparer.Ordinal))
            {
                if (owners.TryGetValue(code, out var owner))
                {
                    throw new InvalidOperationException($"[{section}] {name} conflicts with {owner} on {code}.");
                }
                owners.Add(code, name);
            }
        }
    }
}
