using System.Reflection;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>
/// Builds the glyph list for the world-selection screen: logo, a row of world thumbnails with
/// titles, a selector box around the current selection, scroll arrows and a controls hint.
/// Lays out directly in viewport cell coordinates (no camera). See docs/AssetFormat.md §3.2.
/// </summary>
public static class WorldSelectRenderer
{
    // ---------------------------------------------------------------------------------------
    // Layout
    // ---------------------------------------------------------------------------------------

    // One cell of padding on each side of a slot's thumbnail; holds the selector box border.
    private const int SlotHorizontalPadding = 1;
    internal const int SlotPitch = WorldCatalog.ThumbnailWidth + SlotHorizontalPadding * 2;

    private const int TitleRowCount = 1;
    private const int SlotVerticalPadding = 1;
    internal const int BlockHeight = TitleRowCount + SlotVerticalPadding + WorldCatalog.ThumbnailHeight + SlotVerticalPadding;

    // A selected title too long for its slot slides back and forth, pausing equally at each end.
    private const double TitleScrollCharsPerSecond = 4.0;
    private const double TitleScrollPauseSeconds = 1.0;

    private const double MedalFrameSeconds = 0.2;

    internal static readonly string VersionLabel = FormatVersionLabel(
        typeof(WorldSelectRenderer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? throw new InvalidOperationException("The client assembly has no informational version."));

    internal static string FormatVersionLabel(string informationalVersion)
    {
        var parts = informationalVersion.Split('+', 2);
        var label = $"v{parts[0]}";
        return parts.Length == 2 && parts[1].Length > 0
            ? $"{label} build {parts[1][..Math.Min(7, parts[1].Length)]}"
            : label;
    }

    // ---------------------------------------------------------------------------------------
    // Logo and controls hint
    // ---------------------------------------------------------------------------------------

    private static readonly string[] LogoLines =
    [
        @"    ___   _____ ______________   __  __              ",
        @"   /   | / ___// ____/  _/  _/  / / / /__  _________ ",
        @"  / /| | \__ \/ /    / / / /   / /_/ / _ \/ ___/ __ \",
        @" / ___ |___/ / /____/ /_/ /   / __  /  __/ /  / /_/ /",
        @"/_/  |_/____/\____/___/___/  /_/ /_/\___/_/   \____/ ",
    ];
    private static readonly int LogoWidth = LogoLines.Max(line => line.Length);
    private const int LogoHeight = 5;
    private const int LogoGapRows = 1;

    // Per logo row, the column where "Hero" starts; everything left of it is "ASCII". The two
    // halves slide in from opposite sides during the opening animation.
    private static readonly int[] LogoSplitColumns = [33, 32, 31, 30, 29];

    // Keys wrapped in {} are drawn one tint darker than the rest of the text.
    internal static string[] ControlsLines(KeyBindingsPreset preset)
    {
        var movement = preset.MovementBindings;
        var separator = movement.All(binding => binding.Label.Length == 1) ? "" : " ";
        var movementLabels = string.Join(separator, movement.Select(binding => $"{{{binding.Label}}}"));
        var bottom = $"Move: {movementLabels}   Jump: {{{preset.Jump.Label}}}   Action1: {{{preset.Action1.Label}}}   Action2: {{{preset.Action2.Label}}}   Gear: {{{preset.GearWheel.Label}}}";
        return ["", bottom];
    }

    // ---------------------------------------------------------------------------------------
    // Scroll arrows
    // ---------------------------------------------------------------------------------------

    // Chevrons drawn outside the outermost visible thumbnail when more worlds lie in that direction.
    private static readonly string[] LeftScrollArrow =
    [
        " / / ",
        "/ /  ",
        "\\ \\  ",
        " \\ \\ ",
    ];
    private static readonly string[] RightScrollArrow =
    [
        " \\ \\ ",
        "  \\ \\",
        "  / /",
        " / / ",
    ];
    private static readonly int ScrollArrowWidth = LeftScrollArrow.Max(line => line.Length);
    private static readonly int ScrollArrowHeight = LeftScrollArrow.Length;
    private const int ScrollArrowGap = 1;

    // ---------------------------------------------------------------------------------------
    // Public API
    // ---------------------------------------------------------------------------------------

    /// <summary>
    /// Picks 5, 3 or 1 visible slots: the largest odd count that fits the viewport width and
    /// does not exceed the number of worlds.
    /// </summary>
    public static int ComputeVisibleSlotCount(double viewportWidthCells, int worldCount)
    {
        var maxByWorldCount = worldCount <= 0 ? 1 : (worldCount % 2 == 1 ? worldCount : worldCount - 1);

        foreach (var candidate in new[] { 5, 3, 1 })
        {
            if (candidate * SlotPitch <= viewportWidthCells)
            {
                return Math.Min(candidate, maxByWorldCount);
            }
        }

        return Math.Min(1, maxByWorldCount);
    }

    public static List<Glyph> BuildFrame(
        WorldSelectScreen screen, InterfaceColors colors, double viewportWidthCells, double viewportHeightCells,
        double cellWidthPixels, double cellHeightPixels)
    {
        var glyphs = new List<Glyph>();

        var totalRowWidth = screen.VisibleSlotCount * SlotPitch;
        var startCol = (viewportWidthCells - totalRowWidth) / 2;
        var startRow = (viewportHeightCells - BlockHeight) / 2;

        AddLogo(glyphs, colors, screen.IntroSeconds, viewportWidthCells, startRow, cellWidthPixels, cellHeightPixels);
        if (!screen.IsIntroComplete)
        {
            return glyphs;
        }

        AddControls(glyphs, colors, screen.SelectedPreset, viewportWidthCells, startRow + BlockHeight + 1, cellWidthPixels, cellHeightPixels);

        for (var slot = 0; slot < screen.VisibleSlotCount; slot++)
        {
            var worldIndex = screen.ScrollOffset + slot;
            if (worldIndex < 0 || worldIndex >= screen.Worlds.Count)
            {
                continue;
            }

            var world = screen.Worlds[worldIndex];
            var slotOriginCol = startCol + slot * SlotPitch;
            var thumbCol = slotOriginCol + SlotHorizontalPadding;
            var titleRow = startRow;
            var thumbRow = startRow + TitleRowCount + SlotVerticalPadding;

            var selected = worldIndex == screen.SelectedIndex;
            var (completed, highScore, bestMedal) = screen.GetProgress(world.WorldName);
            var titleScrollSeconds = selected ? screen.TitleScrollSeconds : (double?)null;
            AddTitle(glyphs, colors, world, titleScrollSeconds, thumbCol, titleRow, cellWidthPixels, cellHeightPixels);

            if (selected)
            {
                AddSelectionBox(glyphs, colors, screen.TitleScrollSeconds, slotOriginCol, thumbRow, cellWidthPixels, cellHeightPixels);
                if (highScore > 0 || bestMedal != WorldCompletionRating.None)
                {
                    var text = $"High score: {{{highScore}}}";
                    var width = UIRenderer.GetVisibleLength(text);
                    var scoreCol = Math.Min(thumbCol, Math.Max(0, viewportWidthCells - width));
                    var row = startRow + BlockHeight;
                    var label = new UILabel(scoreCol, row, width: width, height: 1, foreColor: colors.Interface.Normal)
                    {
                        HighlightColor = colors.Interface.Dark,
                    };
                    label.Lines.Add(text);
                    UIRenderer.AddLabel(glyphs, label, cellWidthPixels, cellHeightPixels);
                }
            }

            AddThumbnail(glyphs, world, thumbCol, thumbRow, cellWidthPixels, cellHeightPixels);
            if (completed)
            {
                var (character, color) = bestMedal == WorldCompletionRating.None
                    ? ('✓', colors.Interface.Normal)
                    : GetMedalFrame(world.Palette, bestMedal, screen.MedalAnimationSeconds);
                glyphs.Add(GlyphBuilder.BuildGlyph((thumbCol + WorldCatalog.ThumbnailWidth - 1) * cellWidthPixels,
                    thumbRow * cellHeightPixels, character, color, null));
            }

            if (slot == 0 && screen.ScrollOffset > 0)
            {
                AddScrollArrow(glyphs, colors, LeftScrollArrow, thumbCol - ScrollArrowGap - ScrollArrowWidth, thumbRow, cellWidthPixels, cellHeightPixels);
            }

            if (slot == screen.VisibleSlotCount - 1 && screen.ScrollOffset + screen.VisibleSlotCount < screen.Worlds.Count)
            {
                AddScrollArrow(glyphs, colors, RightScrollArrow, thumbCol + WorldCatalog.ThumbnailWidth + ScrollArrowGap, thumbRow, cellWidthPixels, cellHeightPixels);
            }
        }

        var version = new UILabel(viewportWidthCells - VersionLabel.Length, viewportHeightCells - 1,
            width: VersionLabel.Length, height: 1, foreColor: colors.Interface.Dark);
        version.Lines.Add(VersionLabel);
        UIRenderer.AddLabel(glyphs, version, cellWidthPixels, cellHeightPixels);

        return glyphs;
    }

    // ---------------------------------------------------------------------------------------
    // Drawing helpers
    // ---------------------------------------------------------------------------------------

    /// <summary>
    /// Adds the logo, centered horizontally and placed above the thumbnail block, shaded with a
    /// vertical gradient (light top two rows, normal middle two, dark bottom row). During the
    /// opening animation "ASCII" slides in from the left and "Hero" from the right, easing out
    /// into place.
    /// </summary>
    private static void AddLogo(
        List<Glyph> glyphs, InterfaceColors colors, double introSeconds, double viewportWidthCells, double blockStartRow,
        double cellWidthPixels, double cellHeightPixels)
    {
        var remaining = 1 - Math.Clamp(introSeconds / WorldSelectScreen.IntroDurationSeconds, 0, 1);
        var slideCells = remaining * remaining * (viewportWidthCells + LogoWidth) / 2;

        var logoCol = (viewportWidthCells - LogoWidth) / 2;
        var logoRow = blockStartRow - LogoGapRows - LogoHeight;

        for (var row = 0; row < LogoLines.Length; row++)
        {
            var line = LogoLines[row];
            var color = row < 2 ? colors.Interface.Light : row < 4 ? colors.Interface.Normal : colors.Interface.Dark;
            for (var col = 0; col < line.Length; col++)
            {
                var character = line[col];
                if (character == ' ')
                {
                    continue;
                }

                var offset = col < LogoSplitColumns[row] ? -slideCells : slideCells;
                glyphs.Add(GlyphBuilder.BuildGlyph(
                    (logoCol + col + offset) * cellWidthPixels, (logoRow + row) * cellHeightPixels, character, color, null));
            }
        }
    }

    /// <summary>
    /// Adds the controls hint, centered horizontally at the given row. Keys wrapped in {} are
    /// highlighted one tint darker.
    /// </summary>
    private static void AddControls(
        List<Glyph> glyphs, InterfaceColors colors, KeyBindingsPreset preset, double viewportWidthCells, double row,
        double cellWidthPixels, double cellHeightPixels)
    {
        var lines = ControlsLines(preset);
        var width = lines.Max(UIRenderer.GetVisibleLength);
        var label = new UILabel((viewportWidthCells - width) / 2, row, width: width, height: lines.Length, foreColor: colors.Interface.Normal)
        {
            HighlightColor = colors.Interface.Dark,
        };
        label.Lines.AddRange(lines);
        UIRenderer.AddLabel(glyphs, label, cellWidthPixels, cellHeightPixels);
    }

    /// <summary>Adds a scroll chevron outside a thumbnail's edge, vertically centered on it.</summary>
    private static void AddScrollArrow(
        List<Glyph> glyphs, InterfaceColors colors, string[] arrowLines, double arrowCol, double thumbRow,
        double cellWidthPixels, double cellHeightPixels)
    {
        var arrowRow = thumbRow + (WorldCatalog.ThumbnailHeight - ScrollArrowHeight) / 2.0;

        for (var row = 0; row < arrowLines.Length; row++)
        {
            var line = arrowLines[row];
            // Light top row, normal middle rows, dark bottom row.
            var color = row == 0 ? colors.Interface.Light : row == arrowLines.Length - 1 ? colors.Interface.Dark : colors.Interface.Normal;
            for (var col = 0; col < line.Length; col++)
            {
                var character = line[col];
                if (character == ' ')
                {
                    continue;
                }

                glyphs.Add(GlyphBuilder.BuildGlyph(
                    (arrowCol + col) * cellWidthPixels, (arrowRow + row) * cellHeightPixels, character, color, null));
            }
        }
    }

    /// <summary>
    /// Adds a world's title centered above its thumbnail. A title wider than the thumbnail is
    /// truncated, unless <paramref name="scrollSeconds"/> is given (the selected world), in which
    /// case a thumbnail-wide window slides back and forth along it.
    /// </summary>
    private static void AddTitle(
        List<Glyph> glyphs, InterfaceColors colors, WorldSummary world, double? scrollSeconds, double thumbCol, double titleRow,
        double cellWidthPixels, double cellHeightPixels)
    {
        var overflow = world.Title.Length - WorldCatalog.ThumbnailWidth;
        var offset = overflow > 0 && scrollSeconds is { } seconds ? GetTitleScrollOffset(overflow, seconds) : 0;
        var title = overflow > 0
            ? world.Title.Substring(offset, WorldCatalog.ThumbnailWidth)
            : world.Title;
        var titleStartCol = thumbCol + (WorldCatalog.ThumbnailWidth - title.Length) / 2.0;

        var label = new UILabel(titleStartCol, titleRow, width: title.Length, height: 1, foreColor: colors.Interface.Normal);
        label.Lines.Add(title);
        UIRenderer.AddLabel(glyphs, label, cellWidthPixels, cellHeightPixels);
    }

    /// <summary>
    /// Character offset into an over-long title at the given time: pause at the start, slide to the
    /// end, pause there for the same time, slide back, repeat. Whole characters only, so the text
    /// stays on the cell grid.
    /// </summary>
    private static int GetTitleScrollOffset(int overflow, double seconds)
    {
        var slideSeconds = overflow / TitleScrollCharsPerSecond;
        var cycleSeconds = 2 * (TitleScrollPauseSeconds + slideSeconds);
        var t = seconds % cycleSeconds;

        double position;
        if (t < TitleScrollPauseSeconds)
        {
            position = 0;
        }
        else if ((t -= TitleScrollPauseSeconds) < slideSeconds)
        {
            position = t * TitleScrollCharsPerSecond;
        }
        else if ((t -= slideSeconds) < TitleScrollPauseSeconds)
        {
            position = overflow;
        }
        else
        {
            position = overflow - (t - TitleScrollPauseSeconds) * TitleScrollCharsPerSecond;
        }

        return Math.Clamp((int)Math.Round(position), 0, overflow);
    }

    /// <summary>
    /// Adds the selector box around a slot's thumbnail, lit right after the selection moves and then
    /// glowing (<see cref="UIRenderer.SelectionColor"/>, the same as the gear ring's selection).
    /// </summary>
    private static void AddSelectionBox(
        List<Glyph> glyphs, InterfaceColors colors, double selectedSeconds, double slotOriginCol, double thumbRow,
        double cellWidthPixels, double cellHeightPixels)
    {
        var top = thumbRow - SlotVerticalPadding;
        var color = UIRenderer.SelectionColor(selectedSeconds, colors.Interface.Dark, colors.Interface.Normal, colors.Interface.Light);
        var frame = new UIFrame(slotOriginCol, top, SlotPitch, WorldCatalog.ThumbnailHeight + SlotVerticalPadding + 1, foreColor: color);
        UIRenderer.AddFrame(glyphs, frame, cellWidthPixels, cellHeightPixels);
    }

    private static (char Character, string Color) GetMedalFrame(ColorPalette palette, WorldCompletionRating medal, double elapsedSeconds)
    {
        var (normal, light) = medal switch
        {
            WorldCompletionRating.Bronze => ('A', 'B'),
            WorldCompletionRating.Silver => ('V', '3'),
            WorldCompletionRating.Gold => ('Y', 'Z'),
            _ => throw new ArgumentOutOfRangeException(nameof(medal)),
        };
        var edgeOn = elapsedSeconds % (2 * MedalFrameSeconds) >= MedalFrameSeconds;
        return (edgeOn ? '|' : '⊙', palette.TryGetColor(edgeOn ? normal : light) ?? GlyphBuilder.DefaultForeColor);
    }

    /// <summary>Adds a world's current thumbnail animation frame. Empty cells show the world's backdrop color, if any.</summary>
    private static void AddThumbnail(
        List<Glyph> glyphs, WorldSummary world, double thumbCol, double thumbRow,
        double cellWidthPixels, double cellHeightPixels)
    {
        var frame = world.CurrentThumbnailFrame;
        var backdropColor = GlyphBuilder.ResolveColor(world.Palette, null, world.WorldBackdrop);

        for (var row = 0; row < WorldCatalog.ThumbnailHeight; row++)
        {
            for (var col = 0; col < WorldCatalog.ThumbnailWidth; col++)
            {
                var pixelX = (thumbCol + col) * cellWidthPixels;
                var pixelY = (thumbRow + row) * cellHeightPixels;
                var character = frame.Chars[row, col];
                if (character == world.EmptyChar)
                {
                    if (backdropColor is not null)
                    {
                        glyphs.Add(GlyphBuilder.BuildGlyph(pixelX, pixelY, ' ', null, backdropColor));
                    }
                    continue;
                }

                var foreColor = GlyphBuilder.ResolveColor(world.Palette, GlyphBuilder.DefaultForeColor, GlyphBuilder.NullIfEmpty(frame.Fore[row, col], world.EmptyChar));
                var backColor = GlyphBuilder.ResolveColor(world.Palette, backdropColor, GlyphBuilder.NullIfEmpty(frame.Back[row, col], world.EmptyChar), world.DefaultBackColor);
                glyphs.Add(GlyphBuilder.BuildGlyph(pixelX, pixelY, character, foreColor, backColor));
            }
        }
    }
}
