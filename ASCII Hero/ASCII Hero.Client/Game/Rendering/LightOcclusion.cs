using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>
/// Collects the bodies that stop light: the level's solid structure, meaning immovable bodies that are
/// not passable (so never the player, crates or other dynamic bodies, which light passes in front of and
/// behind), unless a placement's <see cref="Body2D.LightPassable"/> says otherwise. Lighting stays
/// cell-based: a world cell is blocked when its centre lies inside a blocker's collision rectangle, so
/// shadows move in whole-cell steps.
/// </summary>
internal sealed class LightOcclusion
{
    private readonly List<Rect> _blockers = [];

    public LightOcclusion(World2D world)
    {
        foreach (var body in world.Objects)
        {
            if (body is TwoStateObject2D { IsHidden: true } || !BlocksLight(body))
            {
                continue;
            }
            _blockers.AddRange(body.CollisionRects);
        }
    }

    // A placement's LightPassable decides; otherwise only solid, immovable structure blocks.
    private static bool BlocksLight(Body2D body) =>
        body.LightPassable is { } lightPasses ? !lightPasses : body.IsImmovable && !body.IsPassable;

    /// <summary>
    /// The visibility of one light, or null when nothing within <paramref name="reach"/> can block it. The light
    /// shines from the axis-aligned segment between the two points: a single point for a lamp, a gate's
    /// opening for daylight.
    /// </summary>
    public LightVisibility? ForSource(Rect reach, double fromX, double fromY, double toX, double toY)
    {
        List<Rect>? blockers = null;
        foreach (var rect in _blockers)
        {
            if (rect.Overlaps(reach))
            {
                (blockers ??= []).Add(rect);
            }
        }
        return blockers is null ? null : new LightVisibility(blockers, fromX, fromY, toX, toY);
    }
}

/// <summary>Whether a light reaches a world cell: its line to the cell's centre crosses no solid cell before the cell itself.</summary>
internal sealed class LightVisibility(List<Rect> blockers, double fromX, double fromY, double toX, double toY)
{
    public bool CanReach(int cellX, int cellY)
    {
        var targetX = cellX + 0.5;
        var targetY = cellY + 0.5;
        // A wide opening shines straight out of its nearest point, so its shadows do not converge on one spot.
        var originX = Math.Clamp(targetX, Math.Min(fromX, toX), Math.Max(fromX, toX));
        var originY = Math.Clamp(targetY, Math.Min(fromY, toY), Math.Max(fromY, toY));
        var x = (int)Math.Floor(originX);
        var y = (int)Math.Floor(originY);
        var deltaX = targetX - originX;
        var deltaY = targetY - originY;
        var stepX = Math.Sign(deltaX);
        var stepY = Math.Sign(deltaY);
        var nextCrossX = stepX == 0 ? double.PositiveInfinity : ((stepX > 0 ? x + 1 : x) - originX) / deltaX;
        var nextCrossY = stepY == 0 ? double.PositiveInfinity : ((stepY > 0 ? y + 1 : y) - originY) / deltaY;
        var crossSpacingX = stepX == 0 ? double.PositiveInfinity : Math.Abs(1 / deltaX);
        var crossSpacingY = stepY == 0 ? double.PositiveInfinity : Math.Abs(1 / deltaY);

        // Walk the cells the line crosses; the cell holding the origin itself never blocks.
        var steps = Math.Abs(cellX - x) + Math.Abs(cellY - y);
        for (var step = 1; step <= steps; step++)
        {
            if (nextCrossX < nextCrossY)
            {
                x += stepX;
                nextCrossX += crossSpacingX;
            }
            else
            {
                y += stepY;
                nextCrossY += crossSpacingY;
            }
            if (IsBlocked(x, y))
            {
                // The first solid cell on a ray is the surface facing the light and stays lit; the rest is shadow.
                return step == steps;
            }
        }
        return true;
    }

    private bool IsBlocked(int cellX, int cellY)
    {
        var centerX = cellX + 0.5;
        var centerY = cellY + 0.5;
        foreach (var rect in blockers)
        {
            if (centerX >= rect.Left && centerX < rect.Right && centerY >= rect.Top && centerY < rect.Bottom)
            {
                return true;
            }
        }
        return false;
    }
}
