using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>A screen-space lighting contribution or resolved canvas mask rectangle.</summary>
public readonly record struct LightingRectangle(double X, double Y, double Width, double Height, double Lighting,
    LightColor? Color = null, double? Opacity = null);

public sealed class LightingFrame
{
    public List<LightingRectangle> Rectangles { get; } = [];
}

internal sealed class LightingContributions
{
    public List<LightingRectangle> Areas { get; } = [];
    public List<LightingRectangle> Lights { get; } = [];
    public List<LightingRectangle> Daylight { get; } = [];
}

/// <summary>Builds the lighting pass independently of glyphs and collision footprints.</summary>
public static class LightingRenderer
{
    private const double MaximumLightBrightening = 50;

    public static LightingFrame BuildOverlay(World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells,
        double cellWidthPixels, double cellHeightPixels) =>
        Resolve(BuildFrame(world, camera, viewportWidthCells, viewportHeightCells, cellWidthPixels, cellHeightPixels));

    internal static LightingFrame Resolve(LightingContributions contributions)
    {
        var frame = new LightingFrame();
        if (contributions.Areas.Count == 0 && contributions.Lights.Count == 0 && contributions.Daylight.Count == 0)
        {
            return frame;
        }

        // Split only at contribution edges, preserving partial viewport cells without pixel-sized C# buffers.
        // Collected directly into sets (instead of via Concat/SelectMany/Distinct/Order) to avoid the LINQ
        // iterator and per-rectangle array allocations that would otherwise run every single frame.
        var xsSet = new HashSet<double>();
        var ysSet = new HashSet<double>();
        CollectEdges(contributions.Areas);
        CollectEdges(contributions.Lights);
        CollectEdges(contributions.Daylight);
        var xs = xsSet.ToArray();
        Array.Sort(xs);
        var ys = ysSet.ToArray();
        Array.Sort(ys);
        var columns = xs.Length - 1;
        var rows = ys.Length - 1;
        var darkness = new double[rows, columns];
        var brightening = new double[rows, columns];
        var emitted = new double[rows, columns];
        var daylight = new double[rows, columns];
        var red = new double[rows, columns];
        var green = new double[rows, columns];
        var blue = new double[rows, columns];
        Accumulate(contributions.Areas);
        Accumulate(contributions.Lights, emitted, colored: true);
        Accumulate(contributions.Daylight, daylight);

        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < columns; col++)
            {
                var area = darkness[row, col] + brightening[row, col];
                var strength = Math.Clamp(-(emitted[row, col] + daylight[row, col]) / 100, 0, 1);
                var glowStrength = Math.Clamp(-emitted[row, col] / 100, 0, 1);
                var value = Math.Clamp(Math.Min(0, area) + Math.Max(0, area) * (1 - strength)
                    - MaximumLightBrightening * glowStrength, -100, 100);
                var rectangle = new LightingRectangle(xs[col], ys[row], xs[col + 1] - xs[col], ys[row + 1] - ys[row], value);
                if (emitted[row, col] < 0)
                {
                    var total = -emitted[row, col] * 255;
                    var r = Math.Clamp(red[row, col] / total, 0, 1);
                    var g = Math.Clamp(green[row, col] / total, 0, 1);
                    var b = Math.Clamp(blue[row, col] / total, 0, 1);
                    var minimum = Math.Min(r, Math.Min(g, b));
                    if (minimum < 1 - 1e-12)
                    {
                        var glow = glowStrength * MaximumLightBrightening / 100;
                        var baseOpacity = Math.Abs(value) / 100;
                        var visibleGlow = Math.Min(glow, Math.Max(-value, 0) / 100);
                        // Retain a chromatic tint when darkness cancels part of the glow.
                        var tintOpacity = (glow - visibleGlow) * (1 - minimum);
                        var opacity = tintOpacity + baseOpacity * (1 - tintOpacity);
                        var white = value < 0 ? baseOpacity - visibleGlow : 0;
                        byte Channel(double channel) => (byte)Math.Clamp(Math.Round(255 *
                            ((white + visibleGlow * channel) * (1 - tintOpacity) +
                             tintOpacity * (channel - minimum) / (1 - minimum)) / opacity), 0, 255);
                        if (opacity > 0)
                        {
                            rectangle = rectangle with { Color = new LightColor(Channel(r), Channel(g), Channel(b)), Opacity = opacity };
                        }
                    }
                }
                if (value != 0 || rectangle.Opacity is > 0)
                {
                    frame.Rectangles.Add(rectangle);
                }
            }
        }
        return frame;

        void Accumulate(IEnumerable<LightingRectangle> values, double[,]? sources = null, bool colored = false)
        {
            foreach (var rectangle in values)
            {
                var left = Array.BinarySearch(xs, rectangle.X);
                var right = Array.BinarySearch(xs, rectangle.X + rectangle.Width);
                var top = Array.BinarySearch(ys, rectangle.Y);
                var bottom = Array.BinarySearch(ys, rectangle.Y + rectangle.Height);
                for (var row = top; row < bottom; row++)
                {
                    for (var col = left; col < right; col++)
                    {
                        if (sources is not null)
                        {
                            sources[row, col] += rectangle.Lighting;
                            if (colored)
                            {
                                var color = rectangle.Color ?? new LightColor(255, 255, 255);
                                red[row, col] -= rectangle.Lighting * color.Red;
                                green[row, col] -= rectangle.Lighting * color.Green;
                                blue[row, col] -= rectangle.Lighting * color.Blue;
                            }
                        }
                        else if (rectangle.Lighting < 0)
                        {
                            brightening[row, col] = Math.Min(brightening[row, col], rectangle.Lighting);
                        }
                        else
                        {
                            darkness[row, col] = Math.Max(darkness[row, col], rectangle.Lighting);
                        }
                    }
                }
            }
        }

        void CollectEdges(List<LightingRectangle> values)
        {
            foreach (var rectangle in values)
            {
                xsSet.Add(rectangle.X);
                xsSet.Add(rectangle.X + rectangle.Width);
                ysSet.Add(rectangle.Y);
                ysSet.Add(rectangle.Y + rectangle.Height);
            }
        }
    }

    internal static LightingContributions BuildFrame(World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells,
        double cellWidthPixels, double cellHeightPixels)
    {
        var frame = new LightingContributions();
        var lightCells = new Dictionary<LightColor, Dictionary<(int X, int Y), double>>();
        var daylightCells = new Dictionary<(int X, int Y), double>();
        // Built on first use: worlds without a visible light never gather their blockers.
        LightOcclusion? occlusion = null;
        foreach (var decoration in world.Decorations)
        {
            AddLight(decoration);
        }
        foreach (var body in world.Objects)
        {
            if (body is LightingArea2D area)
            {
                if (area.IsOn && area.Lighting != 0)
                {
                    AddRectangle(frame.Areas, area.Position.X, area.Position.Y, area.Size.X, area.Size.Y, area.Lighting);
                }
                continue;
            }
            if (body is TwoStateObject2D { IsHidden: true })
            {
                continue;
            }
            if (body is Gate2D gate)
            {
                AddGateLight(gate);
            }
            AddLight(body);
            if (body is Player2D player && player.UpdateAttachedEquipment() is { } equipment)
            {
                AddLight(equipment);
            }
        }
        foreach (var (color, cells) in lightCells)
        {
            foreach (var (cell, lighting) in cells)
            {
                AddRectangle(frame.Lights, cell.X, cell.Y, 1, 1, lighting, color == new LightColor(255, 255, 255) ? null : color);
            }
        }
        foreach (var (cell, lighting) in daylightCells)
        {
            AddRectangle(frame.Daylight, cell.X, cell.Y, 1, 1, lighting);
        }
        return frame;

        LightVisibility? ForSource(Rect reach, double fromX, double fromY, double toX, double toY) =>
            (occlusion ??= new LightOcclusion(world)).ForSource(reach, fromX, fromY, toX, toY);

        void AddGateLight(Gate2D gate)
        {
            if (gate.LightDirection is not { } direction || gate.LightDepth <= 0 || gate.LightStrength <= 0 || gate.OpeningProgress <= 0)
            {
                return;
            }

            var position = gate.ClosedPosition;
            var size = gate.ClosedSize;
            var startX = direction.X > 0 ? position.X + size.X : direction.X < 0 ? position.X - 1 : position.X;
            var startY = direction.Y > 0 ? position.Y + size.Y : direction.Y < 0 ? position.Y - 1 : position.Y;
            // The beam comes out of the opening's open edge; solid objects further out cast shadows.
            var openingX = direction.X > 0 ? position.X + size.X : position.X;
            var openingY = direction.Y > 0 ? position.Y + size.Y : position.Y;
            var visibility = ForSource(
                reach: new Rect(position.X - gate.LightDepth, position.Y - gate.LightDepth,
                    size.X + 2 * gate.LightDepth, size.Y + 2 * gate.LightDepth),
                fromX: openingX, fromY: openingY,
                toX: direction.X != 0 ? openingX : position.X + size.X,
                toY: direction.X != 0 ? position.Y + size.Y : openingY);
            Dictionary<(int X, int Y), double> cells = gate.VerticalSmoothing ? [] : daylightCells;
            AddBeam(startX: startX, startY: startY, sourceWidth: size.X, sourceHeight: size.Y,
                direction: direction, length: gate.LightDepth, strength: gate.LightStrength * gate.OpeningProgress,
                firstAngle: direction.X != 0 ? gate.LightAngleTop : gate.LightAngleLeft,
                secondAngle: direction.X != 0 ? gate.LightAngleBottom : gate.LightAngleRight,
                cells: cells, verticalMargin: gate.VerticalSmoothing ? 1 : 0, visibility: visibility);
            if (gate.VerticalSmoothing)
            {
                AddSmoothedCells(frame.Daylight, cells);
            }
        }

        void AddBeam(double startX, double startY, double sourceWidth, double sourceHeight,
            Vector2D direction, int length, double strength, double firstAngle, double secondAngle,
            Dictionary<(int X, int Y), double> cells, int verticalMargin, LightVisibility? visibility)
        {
            // Angles assume cells are twice as tall as they are wide.
            var firstSlope = -Math.Tan(firstAngle * Math.PI / 180);
            var secondSlope = Math.Tan(secondAngle * Math.PI / 180);
            for (var depth = 0; depth < length; depth++)
            {
                var stripStrength = strength * (1 - depth / (double)length);
                var horizontal = direction.X != 0;
                var firstOffset = depth * firstSlope * (horizontal ? 0.5 : 2);
                var secondOffset = depth * secondSlope * (horizontal ? 0.5 : 2);
                var breadth = (horizontal ? sourceHeight : sourceWidth) + secondOffset - firstOffset;
                if (breadth <= 0)
                {
                    break;
                }
                if (horizontal)
                {
                    AddLightRectangle(cells, x: startX + direction.X * depth, y: startY + firstOffset,
                        width: 1, height: breadth, lighting: -stripStrength, verticalMargin: verticalMargin, visibility: visibility);
                }
                else
                {
                    AddLightRectangle(cells, x: startX + firstOffset, y: startY + direction.Y * depth,
                        width: breadth, height: 1, lighting: -stripStrength, verticalMargin: verticalMargin, visibility: visibility);
                }
            }
        }

        void AddLight(Body2D body)
        {
            if (body.DimLight >= 100 || body.Frame.Light is not { } light)
            {
                return;
            }
            var multiplier = 1 - body.DimLight / 100;
            var offsetX = body.Sprite.LightOffsetXFor(body.Clip);
            var offsetY = body.Sprite.LightOffsetYFor(body.Clip);
            var x = body.Position.X + offsetX;
            var y = body.Position.Y + offsetY;
            var verticalSmoothing = body.Clip.VerticalSmoothing;
            var verticalMargin = verticalSmoothing ? 1 : 0;
            if (x + light.GetLength(1) <= Math.Floor(camera.Position.X) || x >= Math.Ceiling(camera.Position.X + viewportWidthCells) ||
                y + light.GetLength(0) <= Math.Floor(camera.Position.Y) - verticalMargin ||
                y >= Math.Ceiling(camera.Position.Y + viewportHeightCells) + verticalMargin)
            {
                return;
            }
            var color = body.LightColor ?? new LightColor(255, 255, 255);
            var originX = body.Position.X + (body.Sprite.LightOriginXFor(body.Clip) ?? offsetX + light.GetLength(1) / 2.0);
            var originY = body.Position.Y + (body.Sprite.LightOriginYFor(body.Clip) ?? offsetY + light.GetLength(0) / 2.0);
            // A tiled bar shines along its whole length, like a gate's opening, so shadows under it run straight.
            var tileAxis = body.Clip.TileAxis;
            var visibility = ForSource(
                reach: new Rect(x, y, light.GetLength(1), light.GetLength(0)),
                fromX: tileAxis == TileAxis.Horizontal ? body.Position.X + 0.5 : originX,
                fromY: tileAxis == TileAxis.Vertical ? body.Position.Y + 0.5 : originY,
                toX: tileAxis == TileAxis.Horizontal ? body.Position.X + body.Frame.Width - 0.5 : originX,
                toY: tileAxis == TileAxis.Vertical ? body.Position.Y + body.Frame.Height - 0.5 : originY);
            Dictionary<(int X, int Y), double> cells;
            if (verticalSmoothing)
            {
                cells = [];
            }
            else if (lightCells.TryGetValue(color, out var sharedCells))
            {
                cells = sharedCells;
            }
            else
            {
                cells = [];
                lightCells.Add(color, cells);
            }
            for (var row = 0; row < light.GetLength(0); row++)
            {
                for (var col = 0; col < light.GetLength(1); col++)
                {
                    var strength = light[row, col];
                    if (strength != 0)
                    {
                        AddLightRectangle(cells, x: x + col, y: y + row, width: 1, height: 1,
                            lighting: -strength * 10 * multiplier, verticalMargin: verticalMargin, visibility: visibility);
                    }
                }
            }
            if (verticalSmoothing)
            {
                AddSmoothedCells(frame.Lights, cells, color == new LightColor(255, 255, 255) ? null : color);
            }
        }

        void AddSmoothedCells(List<LightingRectangle> rectangles, Dictionary<(int X, int Y), double> cells,
            LightColor? color = null)
        {
            var halves = new Dictionary<(int X, int Y), double>();
            // Scatter each sample into its own halves and the adjacent halves; missing neighbors contribute zero.
            foreach (var (cell, lighting) in cells)
            {
                AddHalf(cell.X, cell.Y * 2 - 1, lighting * 0.25);
                AddHalf(cell.X, cell.Y * 2, lighting * 0.75);
                AddHalf(cell.X, cell.Y * 2 + 1, lighting * 0.75);
                AddHalf(cell.X, cell.Y * 2 + 2, lighting * 0.25);
            }
            foreach (var (cell, lighting) in halves)
            {
                AddRectangle(rectangles, cell.X, cell.Y * 0.5, 1, 0.5, lighting, color);
            }

            void AddHalf(int x, int y, double lighting)
            {
                var cell = (x, y);
                halves[cell] = halves.GetValueOrDefault(cell) + lighting;
            }
        }

        void AddLightRectangle(Dictionary<(int X, int Y), double> cells,
            double x, double y, double width, double height, double lighting, int verticalMargin = 0,
            LightVisibility? visibility = null)
        {
            var left = Math.Max(0, Math.Max(Math.Floor(camera.Position.X), Math.Floor(x)));
            var top = Math.Max(0, Math.Max(Math.Floor(camera.Position.Y) - verticalMargin, Math.Floor(y)));
            var right = Math.Min(world.WidthCells, Math.Min(Math.Ceiling(camera.Position.X + viewportWidthCells), Math.Ceiling(x + width)));
            var bottom = Math.Min(world.HeightCells, Math.Min(Math.Ceiling(camera.Position.Y + viewportHeightCells) + verticalMargin, Math.Ceiling(y + height)));
            if (right <= left || bottom <= top)
            {
                return;
            }
            // Measure against whole world cells, not the visible portion of a cell at the viewport edge.
            for (var row = (int)top; row < (int)bottom; row++)
            {
                var overlapY = Math.Min(row + 1, y + height) - Math.Max(row, y);
                for (var col = (int)left; col < (int)right; col++)
                {
                    if (visibility is not null && !visibility.CanReach(col, row))
                    {
                        continue;
                    }
                    var overlapX = Math.Min(col + 1, x + width) - Math.Max(col, x);
                    var cell = (col, row);
                    cells[cell] = cells.GetValueOrDefault(cell) + lighting * overlapX * overlapY;
                }
            }
        }

        void AddRectangle(List<LightingRectangle> rectangles, double x, double y, double width, double height, double lighting, LightColor? color = null)
        {
            var left = Math.Max(0, Math.Max(camera.Position.X, x));
            var top = Math.Max(0, Math.Max(camera.Position.Y, y));
            var right = Math.Min(world.WidthCells, Math.Min(camera.Position.X + viewportWidthCells, x + width));
            var bottom = Math.Min(world.HeightCells, Math.Min(camera.Position.Y + viewportHeightCells, y + height));
            if (right <= left || bottom <= top)
            {
                return;
            }
            rectangles.Add(new LightingRectangle(
                X: (left - camera.Position.X) * cellWidthPixels,
                Y: (top - camera.Position.Y) * cellHeightPixels,
                Width: (right - left) * cellWidthPixels,
                Height: (bottom - top) * cellHeightPixels,
                Lighting: lighting,
                Color: color));
        }
    }
}
