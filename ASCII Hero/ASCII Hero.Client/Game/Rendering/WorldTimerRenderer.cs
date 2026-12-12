using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>Draws the optional countdown in a gear-sized box at the top right.</summary>
public sealed class WorldTimerRenderer
{
    private const double WarningSeconds = 10;
    private static readonly string[] ClockFrames = [" ─┐  ", " ─┘  ", "  └─ ", "  ┌─ "];
    private readonly UIFrame _box = new(col: 0, row: 1, width: 7, height: 4);
    private readonly UILabel _label = new(col: 0, row: 2, width: 5, height: 2);

    public void AddTimer(List<Glyph> glyphs, LightingFrame backdrop, WorldTimer? timer,
        double viewportWidthCells, ColorTints colors, double backdropDarkness,
        double cellWidthPixels, double cellHeightPixels)
    {
        if (timer is null)
        {
            return;
        }

        _box.Col = Math.Floor(viewportWidthCells) - _box.Width - 1;
        _box.ForeColor = timer.RemainingSeconds <= WarningSeconds
            ? UIRenderer.SelectionColor(Math.Min(WarningSeconds, timer.DurationSeconds) - timer.RemainingSeconds,
                colors.Dark, colors.Normal, colors.Light)
            : colors.Normal;
        UIRenderer.AddBackdrop(backdrop, _box.Col, _box.Row, _box.Width, _box.Height,
            backdropDarkness, cellWidthPixels, cellHeightPixels);
        UIRenderer.AddFrame(glyphs, _box, cellWidthPixels, cellHeightPixels);

        var icon = ClockFrames[(int)(timer.ElapsedSeconds / 0.5) % ClockFrames.Length];
        _label.Col = _box.Col + 1;
        _label.ForeColor = colors.Normal;
        _label.HighlightColor = colors.Dark;
        _label.Lines.Clear();
        _label.Lines.Add(icon);
        _label.Lines.Add($"{{{timer.DisplayTime}}}");
        UIRenderer.AddLabel(glyphs, _label, cellWidthPixels, cellHeightPixels);
    }
}
