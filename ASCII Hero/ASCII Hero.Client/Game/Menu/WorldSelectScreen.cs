using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;

namespace ASCII_Hero.Client.Game.Menu;

/// <summary>
/// State and input handling for the world-selection screen: a row of world thumbnails with a
/// selector box. Left/Right moves the selection; confirm keys confirm it.
/// See docs/AssetFormat.md §3.2.
/// </summary>
public class WorldSelectScreen(IReadOnlyList<WorldSummary> worlds, int visibleSlotCount, IReadOnlyList<KeyBindingsPreset>? presets = null)
{
    private readonly IReadOnlyList<KeyBindingsPreset> _presets = presets is null
        ? [KeyBindingsPreset.Modern]
        : presets.Count > 0 ? presets : throw new ArgumentException("At least one control preset is required.", nameof(presets));

    public IReadOnlyList<WorldSummary> Worlds { get; } = worlds;

    public int SelectedPresetIndex { get; private set; }
    public KeyBindingsPreset SelectedPreset => _presets[SelectedPresetIndex];

    /// <summary>How many thumbnail slots are shown at once (always odd).</summary>
    public int VisibleSlotCount { get; } = visibleSlotCount;

    /// <summary>Index into <see cref="Worlds"/> of the highlighted world. Starts on the first world.</summary>
    public int SelectedIndex { get; private set; }

    /// <summary>
    /// Index into <see cref="Worlds"/> of the leftmost visible slot. Scrolls only as far as needed
    /// to keep <see cref="SelectedIndex"/> in view.
    /// </summary>
    public int ScrollOffset { get; private set; }

    /// <summary>True once the player has confirmed <see cref="SelectedWorld"/>.</summary>
    public bool Confirmed { get; private set; }

    public WorldSummary SelectedWorld => Worlds[SelectedIndex];

    /// <summary>
    /// Seconds since the current selection was made; drives the back-and-forth scroll of a selected
    /// title too long to fit above its thumbnail. Restarts whenever the selection changes.
    /// </summary>
    public double TitleScrollSeconds { get; private set; }

    /// <summary>How long the opening logo animation lasts before the rest of the menu appears.</summary>
    public const double IntroDurationSeconds = 1.2;

    /// <summary>Seconds since the menu first opened; drives the opening logo animation.</summary>
    public double IntroSeconds { get; private set; }

    /// <summary>True once the opening logo animation has finished.</summary>
    public bool IsIntroComplete => IntroSeconds >= IntroDurationSeconds;

    private bool _wasLeftPressed;
    private bool _wasRightPressed;
    private bool _wasUpPressed;
    private bool _wasDownPressed;
    private bool _wasConfirmPressed;

    /// <summary>Returns to the menu without treating keys already held as new presses.</summary>
    public void ResetConfirmation(InputState input)
    {
        Confirmed = false;
        _wasLeftPressed = input.IsMenuLeftKeyDown;
        _wasRightPressed = input.IsMenuRightKeyDown;
        _wasUpPressed = input.IsMenuUpKeyDown;
        _wasDownPressed = input.IsMenuDownKeyDown;
        _wasConfirmPressed = input.IsConfirmKeyDown;
    }

    /// <summary>
    /// Handles fresh Left/Right and confirm presses, updates the scroll position, and advances
    /// every world's thumbnail animation.
    /// </summary>
    public void Update(InputState input, double deltaSeconds)
    {
        var leftPressed = input.IsMenuLeftKeyDown;
        var rightPressed = input.IsMenuRightKeyDown;
        var upPressed = input.IsMenuUpKeyDown;
        var downPressed = input.IsMenuDownKeyDown;
        var confirmPressed = input.IsConfirmKeyDown;
        var previousIndex = SelectedIndex;

        // During the opening logo animation input is ignored, so the hidden menu can't be operated.
        if (!IsIntroComplete)
        {
            IntroSeconds += deltaSeconds;
            _wasLeftPressed = leftPressed;
            _wasRightPressed = rightPressed;
            _wasUpPressed = upPressed;
            _wasDownPressed = downPressed;
            _wasConfirmPressed = confirmPressed;
            return;
        }

        var presetChanged = false;
        if (upPressed && !_wasUpPressed)
        {
            SelectedPresetIndex = (SelectedPresetIndex + _presets.Count - 1) % _presets.Count;
            presetChanged = true;
        }
        else if (downPressed && !_wasDownPressed)
        {
            SelectedPresetIndex = (SelectedPresetIndex + 1) % _presets.Count;
            presetChanged = true;
        }
        if (presetChanged)
        {
            input.Preset = SelectedPreset;
        }

        if (rightPressed && !_wasRightPressed)
        {
            SelectedIndex = Math.Min(SelectedIndex + 1, Worlds.Count - 1);
        }
        else if (leftPressed && !_wasLeftPressed)
        {
            SelectedIndex = Math.Max(SelectedIndex - 1, 0);
        }

        TitleScrollSeconds = SelectedIndex == previousIndex ? TitleScrollSeconds + deltaSeconds : 0;

        var maxOffset = Math.Max(0, Worlds.Count - VisibleSlotCount);
        ScrollOffset = Math.Clamp(ScrollOffset, SelectedIndex - (VisibleSlotCount - 1), SelectedIndex);
        ScrollOffset = Math.Clamp(ScrollOffset, 0, maxOffset);

        if (!presetChanged && confirmPressed && !_wasConfirmPressed)
        {
            Confirmed = true;
        }

        // A newly selected preset may map a held key to a different function.
        _wasLeftPressed = input.IsMenuLeftKeyDown;
        _wasRightPressed = input.IsMenuRightKeyDown;
        _wasUpPressed = input.IsMenuUpKeyDown;
        _wasDownPressed = input.IsMenuDownKeyDown;
        _wasConfirmPressed = input.IsConfirmKeyDown;

        foreach (var world in Worlds)
        {
            world.AdvanceThumbnailAnimation(deltaSeconds);
        }
    }
}
