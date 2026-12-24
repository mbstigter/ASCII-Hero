using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>
/// Draws the modal end-screen message (world complete, game over, exit confirmation) in a
/// centered box on top of the world: a short ripple of shrinking boxes onto the final box (just
/// big enough for its text and any medal sprite), which then glows while its contents are shown. Builds
/// glyphs and an optional final-box backdrop; the caller decides the text, colors and timing.
/// </summary>
public class EndScreenRenderer
{
    /// <summary>Number of shrinking steps from the largest ripple box down to the box that holds the message.</summary>
    private const int RippleSteps = 12;

    /// <summary>How long each ripple step lasts.</summary>
    private const double StepSeconds = 0.06;

    /// <summary>How many boxes are visible at once while the ripple converges.</summary>
    private const int RippleTrail = 4;

    /// <summary>Per step, the box shrinks by this many cells on each axis (1 per side).</summary>
    private const int StepCells = 2;

    /// <summary>Black backdrop percentage inside the border of a box holding a medal, so the medal reads clearly over any world.</summary>
    private const double MedalBackdropDarkness = 80;

    /// <summary>Text inside the final ripple box.</summary>
    private readonly UILabel _label = new(col: 0, row: 0, width: 20, height: 1);

    /// <summary>Border around the end screen message, reused for every ripple box.</summary>
    private readonly UIFrame _frame = new(col: 0, row: 0, width: 0, height: 0);

    /// <summary>Adds a one-line ripple/glow box and settled message.</summary>
    public void AddMessage(
        List<Glyph> glyphs, string text, string darkColor, string color, string lightColor, string? backColor, double elapsedSeconds,
        double viewportWidthCells, double viewportHeightCells, double cellWidthPixels, double cellHeightPixels,
        LightingFrame? backdrop = null, double backdropDarkness = 0) =>
        AddMessage(glyphs, [text], darkColor, color, lightColor, backColor, elapsedSeconds,
            viewportWidthCells, viewportHeightCells, cellWidthPixels, cellHeightPixels, backdrop, backdropDarkness);

    /// <summary>Adds the ripple/glow box and settled message, with an optional medal, footer and translucent backdrop.</summary>
    public void AddMessage(
        List<Glyph> glyphs, IReadOnlyList<string> lines, string darkColor, string color, string lightColor, string? backColor, double elapsedSeconds,
        double viewportWidthCells, double viewportHeightCells, double cellWidthPixels, double cellHeightPixels,
        LightingFrame? backdrop = null, double backdropDarkness = 0,
        SpriteAsset? medalSprite = null, SpriteFrame? medalFrame = null, ColorPalette? medalPalette = null, string? footer = null)
    {
        if (lines.Count == 0)
        {
            throw new ArgumentException("An end-screen message must contain at least one line.", nameof(lines));
        }
        if (medalFrame is not null && (medalSprite is null || medalPalette is null))
        {
            throw new ArgumentException("Rendering a medal frame requires its sprite asset and color palette.", nameof(medalFrame));
        }

        _label.BackColor = backColor;
        var longestLine = Math.Max(lines.Max(line => line.Length), footer?.Length ?? 0);
        var hasMedal = medalFrame is not null;
        var finalWidth = Math.Max(longestLine + 4, medalFrame?.Width ?? 0);
        // A medal sits one blank row below the text; the footer follows a blank row after the content.
        var finalHeight = lines.Count + 2 + (hasMedal ? medalFrame!.Height + 2 : 0)
            + (footer is null ? 0 : hasMedal ? 1 : 2);

        // Level 0 is the final box; each level above it is StepCells larger on each axis.
        var level = Math.Max(0, RippleSteps - (int)(elapsedSeconds / StepSeconds));
        var outermostLevel = level == 0 ? 0 : Math.Min(level + RippleTrail - 1, RippleSteps);

        for (var frameLevel = outermostLevel; frameLevel >= level; frameLevel--)
        {
            // While rippling, the leading box is bright and the trail behind it dim; once settled, the box glows dark -> normal -> light -> normal.
            _frame.ForeColor = level > 0
                ? (frameLevel == level ? lightColor : darkColor)
                : UIRenderer.GlowColor(elapsedSeconds, darkColor, color, lightColor);
            _frame.BackColor = frameLevel == 0 ? backColor : null;
            _frame.Width = finalWidth + StepCells * frameLevel;
            _frame.Height = finalHeight + StepCells * frameLevel;
            _frame.Col = Math.Floor((viewportWidthCells - _frame.Width) / 2);
            _frame.Row = Math.Floor((viewportHeightCells - _frame.Height) / 2);
            UIRenderer.AddFrame(glyphs, _frame, cellWidthPixels, cellHeightPixels);
        }

        if (level > 0)
        {
            return;
        }

        if (backdrop is not null)
        {
            UIRenderer.AddBackdrop(backdrop, _frame.Col, _frame.Row, _frame.Width, _frame.Height,
                backdropDarkness, cellWidthPixels, cellHeightPixels);
            if (hasMedal)
            {
                // Later rectangles replace earlier ones, so the border keeps the world's darkness.
                UIRenderer.AddBackdrop(backdrop, _frame.Col + 1, _frame.Row + 1, _frame.Width - 2, _frame.Height - 2,
                    Math.Max(backdropDarkness, MedalBackdropDarkness), cellWidthPixels, cellHeightPixels);
            }
        }
        _label.Col = _frame.Col + 1;
        _label.Row = _frame.Row + 1;
        _label.Width = longestLine + 2;
        _label.Height = lines.Count;
        _label.ForeColor = color;
        _label.Lines.Clear();
        foreach (var line in lines)
        {
            var centeredLine = line.PadLeft((longestLine + line.Length) / 2).PadRight(longestLine);
            _label.Lines.Add($" {centeredLine} ");
        }
        UIRenderer.AddLabel(glyphs, _label, cellWidthPixels, cellHeightPixels);

        if (medalFrame is not null)
        {
            var medalTopRow = _label.Row + lines.Count + 1;
            AddSpriteFrame(glyphs, medalSprite!, medalFrame, medalPalette!,
                Math.Floor((viewportWidthCells - medalFrame.Width) / 2), medalTopRow,
                cellWidthPixels, cellHeightPixels);
        }

        if (footer is not null)
        {
            _label.Row = _frame.Row + _frame.Height - 2;
            _label.Height = 1;
            _label.Lines.Clear();
            _label.Lines.Add($" {footer.PadLeft((longestLine + footer.Length) / 2).PadRight(longestLine)} ");
            UIRenderer.AddLabel(glyphs, _label, cellWidthPixels, cellHeightPixels);
        }
    }

    private static void AddSpriteFrame(List<Glyph> glyphs, SpriteAsset sprite, SpriteFrame frame, ColorPalette palette,
        double left, double top, double cellWidthPixels, double cellHeightPixels)
    {
        for (var row = 0; row < frame.Height; row++)
        {
            for (var col = 0; col < frame.Width; col++)
            {
                var character = frame.Chars[row, col];
                if (character == sprite.EmptyChar)
                {
                    continue;
                }

                var foreColor = GlyphBuilder.ResolveColor(palette, GlyphBuilder.DefaultForeColor,
                    GlyphBuilder.NullIfEmpty(frame.Fore[row, col], sprite.EmptyChar), sprite.DefaultForeColor);
                var backColor = GlyphBuilder.ResolveColor(palette, null,
                    GlyphBuilder.NullIfEmpty(frame.Back[row, col], sprite.EmptyChar), sprite.DefaultBackColor);
                glyphs.Add(GlyphBuilder.BuildGlyph(
                    (left + col) * cellWidthPixels, (top + row) * cellHeightPixels,
                    character, foreColor, backColor));
            }
        }
    }
}
