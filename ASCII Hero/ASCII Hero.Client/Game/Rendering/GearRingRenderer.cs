using ASCII_Hero.Client.Game.Menu;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>
/// Draws the gear ring (<see cref="GearRingScreen"/>) on top of the paused world: one small box per
/// gear slot, spaced evenly around a circle and snapped to whole cells, with the highlighted slot lit
/// up and its name, count and configured resource display in the middle. While opening (and closing)
/// the circle grows out of (and shrinks back into) the HUD's gear box; once the
/// highlight stands still on the open ring its border glows. Builds glyphs and optional
/// backdrop rectangles; state and timing come from <see cref="GearRingScreen"/>.
/// </summary>
public class GearRingRenderer
{
    /// <summary>Radius of the fully open ring, in cell widths; the vertical radius is scaled by the cell aspect so the ring is round on screen.</summary>
    private const double RingRadiusCellWidths = 11.0;

    /// <summary>How many rows below the viewport's middle the fully open ring is centered, leaving room above it for the HUD.</summary>
    private const double CenterOffsetRows = 1.0;

    /// <summary>Size of each slot's box, including its border; two-row icons may share the top border.</summary>
    private const int TileWidth = 5;
    private const int TileHeight = 3;
    private const int CenterBackdropWidth = 7;
    private const int CenterBackdropHeight = 4;

    private readonly UIFrame _tile = new(col: 0, row: 0, width: TileWidth, height: TileHeight);

    /// <summary>The single fallback-text icon row inside a slot's box.</summary>
    private readonly UILabel _icon = new(col: 0, row: 0, width: TileWidth - 2, height: 1);

    /// <summary>The highlighted slot's name and count, with an optional resource amount, centered in the ring.</summary>
    private readonly UILabel _caption = new(col: 0, row: 0, width: 0, height: 1);

    /// <summary>
    /// Adds the ring for <paramref name="ring"/>'s current state. <paramref name="originCol"/>/<paramref name="originRow"/>
    /// is the point (in viewport cells) the ring grows out of - the middle of the HUD's gear box.
    /// <paramref name="backColor"/> is an optional glyph background. When provided, <paramref name="backdrop"/>
    /// receives translucent rectangles behind each slot, the center and the selected name.
    /// </summary>
    public void AddRing(
        List<Glyph> glyphs, GearRingScreen ring, double originCol, double originRow,
        string darkColor, string color, string lightColor,
        string interfaceForegroundColor, string interfaceBackgroundColor, string? backColor,
        double viewportWidthCells, double viewportHeightCells, double cellWidthPixels, double cellHeightPixels,
        LightingFrame? backdrop = null, double backdropDarkness = 0)
    {
        var openness = ring.Openness;
        if (openness <= 0)
        {
            return;
        }

        var centerCol = originCol + ((viewportWidthCells / 2) - originCol) * openness;
        var centerRow = originRow + ((viewportHeightCells / 2) + CenterOffsetRows - originRow) * openness;
        var radiusCols = RingRadiusCellWidths * openness;
        var radiusRows = radiusCols * cellWidthPixels / cellHeightPixels;
        var selectedColor = UIRenderer.SelectionColor(ring.StillSeconds, darkColor, color, lightColor);

        _tile.BackColor = backColor;
        _icon.BackColor = backColor;
        for (var i = 0; i < ring.Slots.Count; i++)
        {
            var slot = ring.Slots[i];
            var isSelected = i == ring.SelectedIndex;
            var angle = (-90.0 + (i * 360.0 / ring.Slots.Count)) * Math.PI / 180.0;

            _tile.Col = Snap(centerCol + (radiusCols * Math.Cos(angle)) - (TileWidth / 2.0));
            _tile.Row = Snap(centerRow + (radiusRows * Math.Sin(angle)) - (TileHeight / 2.0));
            _tile.ForeColor = isSelected ? selectedColor : darkColor;
            if (backdrop is not null)
            {
                UIRenderer.AddBackdrop(backdrop, _tile.Col, _tile.Row, _tile.Width, _tile.Height,
                    backdropDarkness, cellWidthPixels, cellHeightPixels);
            }
            UIRenderer.AddFrame(glyphs, _tile, cellWidthPixels, cellHeightPixels);

            _icon.Col = _tile.Col + 1;
            _icon.Row = _tile.Row + 1;
            _icon.ForeColor = isSelected ? lightColor : slot.Count > 0 ? color : darkColor;
            if (slot.IconFrame is { } iconFrame)
            {
                UIRenderer.AddMonochromeIcon(
                    glyphs, iconFrame, slot.IconEmptyChar,
                    _icon.Col, _tile.Row, _icon.Width, 2,
                    interfaceForegroundColor, interfaceBackgroundColor, backColor,
                    cellWidthPixels, cellHeightPixels);
            }
            else
            {
                _icon.Lines.Clear();
                _icon.Lines.Add(CenterIn(slot.Icon, _icon.Width));
                UIRenderer.AddLabel(glyphs, _icon, cellWidthPixels, cellHeightPixels);
            }
        }

        if (!ring.IsFullyOpen)
        {
            return;
        }

        _caption.BackColor = backColor;
        var nameRow = Snap(centerRow - 1);
        AddCaptionLine(glyphs, $" {ring.SelectedSlot.Name} ", centerCol, nameRow, color, cellWidthPixels, cellHeightPixels);
        var resource = UIRenderer.FormatGearResource(ring.SelectedSlot);
        var count = $"x{ring.SelectedSlot.Count}";
        var caption = resource is null ? count : $"{count} ({resource})";
        AddCaptionLine(glyphs, $" {caption} ", centerCol, nameRow + 1, darkColor, cellWidthPixels, cellHeightPixels);
        if (backdrop is not null)
        {
            var nameWidth = ring.SelectedSlot.Name.Length + 2;
            var countWidth = caption.Length + 2;
            UIRenderer.AddBackdrop(backdrop, Snap(centerCol - CenterBackdropWidth / 2.0), Snap(centerRow - CenterBackdropHeight / 2.0),
                CenterBackdropWidth, CenterBackdropHeight, backdropDarkness, cellWidthPixels, cellHeightPixels);
            UIRenderer.AddBackdrop(backdrop, Snap(centerCol - nameWidth / 2.0), nameRow, nameWidth, 1,
                backdropDarkness, cellWidthPixels, cellHeightPixels);
            if (countWidth > CenterBackdropWidth)
            {
                UIRenderer.AddBackdrop(backdrop, Snap(centerCol - countWidth / 2.0), nameRow + 1, countWidth, 1,
                    backdropDarkness, cellWidthPixels, cellHeightPixels);
            }
        }
    }

    /// <summary>Rounds to the nearest whole cell, halves always up, so the ring stays symmetric.</summary>
    private static double Snap(double cells) => Math.Floor(cells + 0.5);

    /// <summary>Pads <paramref name="text"/> to <paramref name="width"/>, centered (an odd spare cell goes right).</summary>
    private static string CenterIn(string text, int width) => text.PadLeft((width + text.Length) / 2).PadRight(width);

    private void AddCaptionLine(List<Glyph> glyphs, string text, double centerCol, double row, string foreColor, double cellWidthPixels, double cellHeightPixels)
    {
        _caption.Col = Snap(centerCol - (text.Length / 2.0));
        _caption.Row = row;
        _caption.Width = text.Length;
        _caption.ForeColor = foreColor;
        _caption.Lines.Clear();
        _caption.Lines.Add(text);
        UIRenderer.AddLabel(glyphs, _caption, cellWidthPixels, cellHeightPixels);
    }
}
