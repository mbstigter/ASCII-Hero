using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>
/// Builds glyphs for the UI primitives - <see cref="UIFrame"/>, <see cref="UILabel"/>, and
/// <see cref="UIBar"/> - laid out directly in viewport cell coordinates, unaffected by any camera.
/// Used by any screen that draws in screen space rather than world space. Meant to be drawn after
/// <see cref="WorldRenderer.BuildFrame"/>'s glyphs when overlaying the world, so screen-space
/// elements sit on top.
/// </summary>
public static class UIRenderer
{
    /// <summary>Character used for a <see cref="UIBar"/>'s filled cells.</summary>
    private const char FilledChar = '█';

    /// <summary>Character used for a <see cref="UIBar"/>'s empty cells.</summary>
    private const char EmptyChar = '░';

    /// <summary>How long a glowing border (<see cref="GlowColor"/>) shows each tint of its cycle.</summary>
    public const double GlowStepSeconds = 0.2;

    /// <summary>
    /// The tint of a glowing border <paramref name="elapsedSeconds"/> into its glow, cycling
    /// dark -> normal -> light -> normal every <see cref="GlowStepSeconds"/>.
    /// </summary>
    public static string GlowColor(double elapsedSeconds, string darkColor, string color, string lightColor) =>
        ((int)(elapsedSeconds / GlowStepSeconds) % 4) switch { 0 => darkColor, 2 => lightColor, _ => color };

    /// <summary>
    /// The border tint of a selected item (world-select thumbnail, gear ring slot)
    /// <paramref name="selectedSeconds"/> after it was selected: light at first, then glowing from
    /// light down and back up, so a selection that has just moved is always bright.
    /// </summary>
    public static string SelectionColor(double selectedSeconds, string darkColor, string color, string lightColor) =>
        GlowColor(selectedSeconds + (2 * GlowStepSeconds), darkColor, color, lightColor);

    /// <summary>Formats the selected item's resource for the gear UI, or null when the slot displays count instead.</summary>
    public static string? FormatGearResource(Gear2D gear)
    {
        if (!gear.TryPeek(out var item) || item is not Collectable2D { Resource: { } resource }
            || item.Sprite.Resource is not { } definition)
        {
            return null;
        }

        return definition.Display switch
        {
            ResourceDisplay.Percent => $"{Math.Ceiling(resource.Remaining / resource.Capacity * 100)}%",
            ResourceDisplay.Amount => resource.Remaining.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            _ => null
        };
    }

    public static void AddFrame(List<Glyph> glyphs, UIFrame frame, double cellWidthPixels, double cellHeightPixels)
    {
        GlyphBuilder.AddBox(
            glyphs, frame.Col, frame.Row, frame.Col + frame.Width - 1, frame.Row + frame.Height - 1,
            frame.ForeColor, frame.BackColor, cellWidthPixels, cellHeightPixels);
    }

    public static void AddBackdrop(LightingFrame backdrop, double col, double row, double width, double height,
        double darkness, double cellWidthPixels, double cellHeightPixels)
    {
        if (darkness > 0)
        {
            backdrop.Rectangles.Add(new LightingRectangle(col * cellWidthPixels, row * cellHeightPixels,
                width * cellWidthPixels, height * cellHeightPixels, darkness));
        }
    }

    public static void AddMonochromeIcon(
        List<Glyph> glyphs, SpriteFrame frame, char emptyChar,
        double col, double row, int width, int height,
        string interfaceForegroundColor, string interfaceBackgroundColor, string? backColor,
        double cellWidthPixels, double cellHeightPixels)
    {
        var iconCol = col + Math.Max(0, Math.Floor((width - frame.Width) / 2.0));
        var iconRow = row + Math.Max(0, height - frame.Height);
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                var character = frame.Chars[y, x];
                var foreCode = frame.Fore[y, x];
                var backCode = frame.Back[y, x];
                if (character == emptyChar && backCode != '^')
                {
                    continue;
                }

                var foreColor = foreCode == '^' ? interfaceForegroundColor : interfaceBackgroundColor;
                var cellBackColor = backCode == '^' ? interfaceForegroundColor : backColor;
                glyphs.Add(GlyphBuilder.BuildGlyph(
                    (iconCol + x) * cellWidthPixels,
                    (iconRow + y) * cellHeightPixels,
                    character == emptyChar ? ' ' : character,
                    foreColor,
                    cellBackColor));
            }
        }
    }

    public static void AddLabel(List<Glyph> glyphs, UILabel label, double cellWidthPixels, double cellHeightPixels)
    {
        var lineCount = Math.Min(label.Lines.Count, label.Height);
        for (var i = 0; i < lineCount; i++)
        {
            var col = 0;
            var isHighlighted = false;
            foreach (var character in label.Lines[i])
            {
                // With a HighlightColor set, {} toggle highlighting and are not drawn themselves.
                if (label.HighlightColor is not null && character is '{' or '}')
                {
                    isHighlighted = character == '{';
                    continue;
                }
                if (col >= label.Width)
                {
                    break;
                }

                var pixelX = (label.Col + col) * cellWidthPixels;
                var pixelY = (label.Row + i) * cellHeightPixels;
                var foreColor = isHighlighted ? label.HighlightColor : label.ForeColor;
                glyphs.Add(GlyphBuilder.BuildGlyph(pixelX, pixelY, character, foreColor, label.BackColor));
                col++;
            }
        }
    }

    /// <summary>Visible width of a line once any {} highlight markers are left out.</summary>
    public static int GetVisibleLength(string line) => line.Count(character => character is not ('{' or '}'));

    public static void AddBar(List<Glyph> glyphs, UIBar bar, double cellWidthPixels, double cellHeightPixels)
    {
        var range = bar.MaxValue - bar.MinValue;
        var ratio = range > 0 ? Math.Clamp((bar.CurrentValue - bar.MinValue) / range, 0, 1) : 0;

        if (bar.Orientation == UIBarOrientation.Horizontal)
        {
            var length = (int)bar.Width;
            var filledCount = (int)Math.Round(ratio * length);

            // Horizontal bars fill left to right, so the left-most column is the first to fill.
            for (var col = 0; col < length; col++)
            {
                var character = col < filledCount ? FilledChar : EmptyChar;
                var pixelX = (bar.Col + col) * cellWidthPixels;
                var pixelY = bar.Row * cellHeightPixels;
                glyphs.Add(GlyphBuilder.BuildGlyph(pixelX, pixelY, character, bar.ForeColor, bar.BackColor));
            }
        }
        else
        {
            var length = (int)bar.Height;
            var filledCount = (int)Math.Round(ratio * length);

            // Vertical bars fill bottom to top, so the bottom-most row is the first to fill.
            for (var row = 0; row < length; row++)
            {
                var isFilled = row >= length - filledCount;
                var character = isFilled ? FilledChar : EmptyChar;
                var pixelX = bar.Col * cellWidthPixels;
                var pixelY = (bar.Row + row) * cellHeightPixels;
                glyphs.Add(GlyphBuilder.BuildGlyph(pixelX, pixelY, character, bar.ForeColor, bar.BackColor));
            }
        }
    }
}
