using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>A screen-space rectangle with a signed percentage, consumed only by canvas compositing.</summary>
public readonly record struct LightingRectangle(double X, double Y, double Width, double Height, double Lighting);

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
        var rectangles = contributions.Areas.Concat(contributions.Lights).Concat(contributions.Daylight).ToList();
        if (rectangles.Count == 0)
        {
            return frame;
        }

        // Split only at contribution edges, preserving partial viewport cells without pixel-sized C# buffers.
        var xs = rectangles.SelectMany(rectangle => new[] { rectangle.X, rectangle.X + rectangle.Width }).Distinct().Order().ToArray();
        var ys = rectangles.SelectMany(rectangle => new[] { rectangle.Y, rectangle.Y + rectangle.Height }).Distinct().Order().ToArray();
        var columns = xs.Length - 1;
        var rows = ys.Length - 1;
        var darkness = new double[rows, columns];
        var brightening = new double[rows, columns];
        var emitted = new double[rows, columns];
        var daylight = new double[rows, columns];
        Accumulate(contributions.Areas);
        Accumulate(contributions.Lights, emitted);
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
                if (value != 0)
                {
                    frame.Rectangles.Add(new LightingRectangle(xs[col], ys[row], xs[col + 1] - xs[col], ys[row + 1] - ys[row], value));
                }
            }
        }
        return frame;

        void Accumulate(IEnumerable<LightingRectangle> values, double[,]? sources = null)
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
    }

    internal static LightingContributions BuildFrame(World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells,
        double cellWidthPixels, double cellHeightPixels)
    {
        var frame = new LightingContributions();
        var lightCells = new Dictionary<(int X, int Y), double>();
        var daylightCells = new Dictionary<(int X, int Y), double>();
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
        foreach (var (cell, lighting) in lightCells)
        {
            AddRectangle(frame.Lights, cell.X, cell.Y, 1, 1, lighting);
        }
        foreach (var (cell, lighting) in daylightCells)
        {
            AddRectangle(frame.Daylight, cell.X, cell.Y, 1, 1, lighting);
        }
        return frame;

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
            AddBeam(startX: startX, startY: startY, sourceWidth: size.X, sourceHeight: size.Y,
                direction: direction, length: gate.LightDepth, strength: gate.LightStrength * gate.OpeningProgress,
                firstAngle: direction.X != 0 ? gate.LightAngleTop : gate.LightAngleLeft,
                secondAngle: direction.X != 0 ? gate.LightAngleBottom : gate.LightAngleRight);
        }

        void AddBeam(double startX, double startY, double sourceWidth, double sourceHeight,
            Vector2D direction, int length, double strength, double firstAngle, double secondAngle)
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
                    AddLightRectangle(daylightCells, x: startX + direction.X * depth, y: startY + firstOffset,
                        width: 1, height: breadth, lighting: -stripStrength);
                }
                else
                {
                    AddLightRectangle(daylightCells, x: startX + firstOffset, y: startY + direction.Y * depth,
                        width: breadth, height: 1, lighting: -stripStrength);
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
            var x = body.Position.X + body.Sprite.LightOffsetX;
            var y = body.Position.Y + body.Sprite.LightOffsetY;
            if (x + light.GetLength(1) <= Math.Floor(camera.Position.X) || x >= Math.Ceiling(camera.Position.X + viewportWidthCells) ||
                y + light.GetLength(0) <= Math.Floor(camera.Position.Y) || y >= Math.Ceiling(camera.Position.Y + viewportHeightCells))
            {
                return;
            }
            for (var row = 0; row < light.GetLength(0); row++)
            {
                for (var col = 0; col < light.GetLength(1); col++)
                {
                    var strength = light[row, col];
                    if (strength != 0)
                    {
                        AddLightRectangle(lightCells, x + col, y + row, 1, 1, -strength * 10 * multiplier);
                    }
                }
            }
        }

        void AddLightRectangle(Dictionary<(int X, int Y), double> cells,
            double x, double y, double width, double height, double lighting)
        {
            var left = Math.Max(0, Math.Max(Math.Floor(camera.Position.X), Math.Floor(x)));
            var top = Math.Max(0, Math.Max(Math.Floor(camera.Position.Y), Math.Floor(y)));
            var right = Math.Min(world.WidthCells, Math.Min(Math.Ceiling(camera.Position.X + viewportWidthCells), Math.Ceiling(x + width)));
            var bottom = Math.Min(world.HeightCells, Math.Min(Math.Ceiling(camera.Position.Y + viewportHeightCells), Math.Ceiling(y + height)));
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
                    var overlapX = Math.Min(col + 1, x + width) - Math.Max(col, x);
                    var cell = (col, row);
                    cells[cell] = cells.GetValueOrDefault(cell) + lighting * overlapX * overlapY;
                }
            }
        }

        void AddRectangle(List<LightingRectangle> rectangles, double x, double y, double width, double height, double lighting)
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
                Lighting: lighting));
        }
    }
}
