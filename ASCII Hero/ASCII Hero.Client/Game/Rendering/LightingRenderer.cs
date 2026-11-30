using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>A screen-space rectangle with a signed percentage, consumed only by canvas compositing.</summary>
public readonly record struct LightingRectangle(double X, double Y, double Width, double Height, double Lighting);

public sealed class LightingFrame
{
    public List<LightingRectangle> Areas { get; } = [];
    public List<LightingRectangle> Lights { get; } = [];
}

/// <summary>Builds the lighting pass independently of glyphs and collision footprints.</summary>
public static class LightingRenderer
{
    public static LightingFrame BuildFrame(World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells,
        double cellWidthPixels, double cellHeightPixels)
    {
        var frame = new LightingFrame();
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
        return frame;

        void AddGateLight(Gate2D gate)
        {
            if (gate.LightDirection is not { } direction || gate.LightDepth <= 0 || gate.LightStrength <= 0 || gate.OpeningProgress <= 0)
            {
                return;
            }

            var closedSize = gate.ClosedSize;
            var strengthAtDoor = gate.LightStrength * gate.OpeningProgress;
            for (var depth = 0; depth < gate.LightDepth; depth++)
            {
                var strength = strengthAtDoor * (1 - depth / (double)gate.LightDepth);
                if (direction.X > 0)
                {
                    AddRectangle(frame.Lights, x: gate.ClosedPosition.X + closedSize.X + depth, y: gate.ClosedPosition.Y,
                        width: 1, height: closedSize.Y, lighting: -strength);
                }
                else if (direction.X < 0)
                {
                    AddRectangle(frame.Lights, x: gate.ClosedPosition.X - depth - 1, y: gate.ClosedPosition.Y,
                        width: 1, height: closedSize.Y, lighting: -strength);
                }
                else if (direction.Y > 0)
                {
                    AddRectangle(frame.Lights, x: gate.ClosedPosition.X, y: gate.ClosedPosition.Y + closedSize.Y + depth,
                        width: closedSize.X, height: 1, lighting: -strength);
                }
                else if (direction.Y < 0)
                {
                    AddRectangle(frame.Lights, x: gate.ClosedPosition.X, y: gate.ClosedPosition.Y - depth - 1,
                        width: closedSize.X, height: 1, lighting: -strength);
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
            if (x + light.GetLength(1) <= camera.Position.X || x >= camera.Position.X + viewportWidthCells ||
                y + light.GetLength(0) <= camera.Position.Y || y >= camera.Position.Y + viewportHeightCells)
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
                        AddRectangle(frame.Lights, x + col, y + row, 1, 1, -strength * 10 * multiplier);
                    }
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
