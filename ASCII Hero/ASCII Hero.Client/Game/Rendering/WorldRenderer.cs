using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>
/// Translates the floating-point game world into a list of ASCII glyphs positioned in pixel
/// space, based on the camera's current view. The world itself is not restricted to a grid;
/// this mapping is purely a visual concept applied at render time. Compare
/// <see cref="WorldSelectRenderer"/>, which lays out glyphs directly in screen space with no
/// camera, for the world-selection screen instead.
/// </summary>
public class WorldRenderer
{
    /// <summary>Size of one world cell in pixels.</summary>
    public double CellWidthPixels { get; set; } = RenderConstants.DefaultCellWidthPixels;
    public double CellHeightPixels { get; set; } = RenderConstants.DefaultCellHeightPixels;

    private const int DrawRankCount = 8;

    /// <summary>Per-frame visible bodies grouped by <see cref="DrawRank"/>, reused between frames.</summary>
    private readonly List<Body2D>[] _rankBuckets = [.. Enumerable.Range(0, DrawRankCount).Select(_ => new List<Body2D>())];

    public List<Glyph> BuildFrame(World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells)
    {
        var glyphs = new List<Glyph>();

        AddParallaxGlyphs(glyphs, world, camera, viewportWidthCells, viewportHeightCells);
        AddBackgroundGlyphs(glyphs, world, camera, viewportWidthCells, viewportHeightCells);

        var viewLeft = camera.Position.X;
        var viewTop = camera.Position.Y;
        var viewRight = camera.Position.X + viewportWidthCells;
        var viewBottom = camera.Position.Y + viewportHeightCells;

        foreach (var bucket in _rankBuckets)
        {
            bucket.Clear();
        }

        foreach (var decoration in world.Decorations)
        {
            AddIfVisible(decoration);
        }

        foreach (var body in world.Objects)
        {
            AddIfVisible(body);
        }

        // One pass over the ranks; a later rank paints over an earlier one, and within a rank the
        // list order (world.Decorations, then world.Objects) is kept.
        foreach (var bucket in _rankBuckets)
        {
            foreach (var body in bucket)
            {
                var attachedEquipment = (body as Player2D)?.UpdateAttachedEquipment();
                var equipmentInFront = body is Player2D { IsEquipmentInFront: true };
                if (attachedEquipment is not null && !equipmentInFront)
                {
                    AddGameObjectGlyphs(glyphs, attachedEquipment, world, camera);
                }
                AddGameObjectGlyphs(glyphs, body, world, camera);
                if (attachedEquipment is not null && equipmentInFront)
                {
                    AddGameObjectGlyphs(glyphs, attachedEquipment, world, camera);
                }
            }
        }

        AddForegroundGlyphs(glyphs, world, camera, viewportWidthCells, viewportHeightCells);

        return glyphs;

        // Skips any object whose bounding box doesn't intersect the visible viewport at all, before
        // touching its (possibly much larger) sprite frame grid.
        void AddIfVisible(Body2D body)
        {
            if (body.Position.X + body.Size.X <= viewLeft || body.Position.X >= viewRight ||
                body.Position.Y + body.Size.Y <= viewTop || body.Position.Y >= viewBottom)
            {
                return;
            }

            _rankBuckets[DrawRank(body)].Add(body);
        }
    }

    /// <summary>
    /// The draw rank of a world object, derived purely from its type (a higher rank is drawn on top):
    /// background decorations; static things (terrain, gates, switches, collectables, portals,
    /// used markers, static hazards); kinematic objects and hazards; dynamic objects and hazards;
    /// throwables (lying or flying); the player; effects; foreground decorations. A body that
    /// changes mode (a dropped item, a defeated hazard) keeps its rank.
    /// </summary>
    internal static int DrawRank(Body2D body) => body switch
    {
        BackgroundDecoration2D => 0,
        StaticObject2D or Collectable2D or Portal2D or LightingArea2D => 1,
        KinematicObject2D => 2,
        // Listed before DynamicObject2D, its base type.
        ThrowableObject2D => 4,
        DynamicObject2D => 3,
        Player2D => 5,
        EffectInstance2D => 6,
        ForegroundDecoration2D => 7,
        _ => throw new InvalidOperationException($"No draw rank for '{body.GetType().Name}'."),
    };

    /// <summary>
    /// Draws the optional parallax layer (see <see cref="World2D.Parallax"/>) first, behind the
    /// background layer: its backdrop color fills its rows across the world, then the current
    /// frame of its tile repeats horizontally. On screen the tile moves <see cref="ParallaxLayer.Speed"/>
    /// times as far as the world does, shifted by its <see cref="ParallaxLayer.DriftOffset"/>;
    /// vertically it stays on the world's top rows. Nothing is drawn past a world edge that is on screen.
    /// </summary>
    private void AddParallaxGlyphs(List<Glyph> glyphs, World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells)
    {
        if (world.Parallax is not { } layer)
        {
            return;
        }

        var startRow = Math.Max(0, (int)Math.Floor(camera.Position.Y));
        var endRow = Math.Min(layer.Height, (int)Math.Ceiling(camera.Position.Y + viewportHeightCells));
        var viewLeft = Math.Max(0, camera.Position.X);
        var viewRight = Math.Min(world.WidthCells, camera.Position.X + viewportWidthCells);

        if (layer.BackdropColor is { } backdropColor)
        {
            for (var row = startRow; row < endRow; row++)
            {
                for (var col = (int)Math.Floor(viewLeft); col < (int)Math.Ceiling(viewRight); col++)
                {
                    glyphs.Add(ToGlyph(new Vector2D(col, row), ' ', null, backdropColor, camera));
                }
            }
        }

        // World X where tile column 0 of tile 0 sits. Shifting it by (1 - Speed) of the camera's
        // position leaves the tile moving Speed times as far as the world on screen.
        var origin = camera.Position.X * (1 - layer.Speed) + layer.DriftOffset;
        var frame = layer.CurrentFrame;
        var firstCell = (int)Math.Floor(viewLeft - origin) - 1;
        var lastCell = (int)Math.Ceiling(viewRight - origin);
        for (var row = startRow; row < endRow; row++)
        {
            for (var cell = firstCell; cell <= lastCell; cell++)
            {
                var x = origin + cell;
                var offScreen = x + 1 <= viewLeft || x >= viewRight;
                var pastVisibleWorldEdge = (x < 0 && camera.Position.X < 0)
                    || (x + 1 > world.WidthCells && camera.Position.X + viewportWidthCells > world.WidthCells);
                if (offScreen || pastVisibleWorldEdge)
                {
                    continue;
                }

                var col = (cell % layer.Width + layer.Width) % layer.Width;
                var character = frame.Chars[row, col];
                if (character == world.EmptyChar)
                {
                    continue;
                }

                glyphs.Add(ToGlyph(new Vector2D(x, row), character, frame.ForeColors[row, col], frame.BackColors[row, col], camera));
            }
        }
    }

    private void AddBackgroundGlyphs(List<Glyph> glyphs, World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells)
    {
        var chars = world.BackgroundChars;
        var height = chars.GetLength(0);
        var width = chars.GetLength(1);

        // Only the rows/columns actually visible through the camera's current viewport need to
        // become glyphs; a world larger than the viewport would otherwise have every off-screen
        // cell built (and later clipped by the canvas) every single frame regardless.
        var startRow = Math.Max(0, (int)Math.Floor(camera.Position.Y));
        var endRow = Math.Min(height, (int)Math.Ceiling(camera.Position.Y + viewportHeightCells));
        var startCol = Math.Max(0, (int)Math.Floor(camera.Position.X));
        var endCol = Math.Min(width, (int)Math.Ceiling(camera.Position.X + viewportWidthCells));

        for (var row = startRow; row < endRow; row++)
        {
            for (var col = startCol; col < endCol; col++)
            {
                var character = chars[row, col];
                if (character == world.EmptyChar)
                {
                    continue;
                }

                var foreColor = world.BackgroundForeColors[row, col];
                var backColor = world.BackgroundBackColors[row, col];
                var cellPosition = new Vector2D(col, row);
                glyphs.Add(ToGlyph(cellPosition, character, foreColor, backColor, camera));
            }
        }
    }

    /// <summary>
    /// Draws the optional foreground layer (see <see cref="World2D.ForegroundChars"/>) last, on
    /// top of every world object including foreground decorations - drawn, static visual
    /// decoration (prison bars, foliage overhang, ...) that always reads as being in front of the
    /// player and everything else. A world with
    /// no foreground file simply has an all-empty grid here, so this draws nothing.
    /// </summary>
    private void AddForegroundGlyphs(List<Glyph> glyphs, World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells)
    {
        var chars = world.ForegroundChars;
        var height = chars.GetLength(0);
        var width = chars.GetLength(1);

        var startRow = Math.Max(0, (int)Math.Floor(camera.Position.Y));
        var endRow = Math.Min(height, (int)Math.Ceiling(camera.Position.Y + viewportHeightCells));
        var startCol = Math.Max(0, (int)Math.Floor(camera.Position.X));
        var endCol = Math.Min(width, (int)Math.Ceiling(camera.Position.X + viewportWidthCells));

        for (var row = startRow; row < endRow; row++)
        {
            for (var col = startCol; col < endCol; col++)
            {
                var character = chars[row, col];
                if (character == world.EmptyChar)
                {
                    continue;
                }

                var foreColor = world.ForegroundForeColors[row, col];
                var backColor = world.ForegroundBackColors[row, col];
                var cellPosition = new Vector2D(col, row);
                glyphs.Add(ToGlyph(cellPosition, character, foreColor, backColor, camera));
            }
        }
    }

    private void AddGameObjectGlyphs(List<Glyph> glyphs, Body2D gameObject, World2D world, Camera camera)
    {
        if (gameObject is TwoStateObject2D { IsHidden: true })
        {
            return;
        }

        var frame = gameObject.Frame;
        var emptyChar = gameObject.Sprite.EmptyChar;
        var palette = world.Palette;

        for (var row = 0; row < frame.Height; row++)
        {
            for (var col = 0; col < frame.Width; col++)
            {
                var character = frame.Chars[row, col];
                if (character == emptyChar)
                {
                    continue;
                }

                var cellPosition = new Vector2D(gameObject.Position.X + col, gameObject.Position.Y + row);

                // A sprite's anchor (its Position) doesn't have to be its top-left-most solid
                // cell, so a sprite placed near an edge can otherwise have cells that fall
                // outside the world's cell grid entirely; skip those rather than draw them.
                if (cellPosition.X < 0 || cellPosition.X >= world.WidthCells ||
                    cellPosition.Y < 0 || cellPosition.Y >= world.HeightCells)
                {
                    continue;
                }

                var cellForeCode = GlyphBuilder.NullIfEmpty(frame.Fore[row, col], emptyChar);
                var cellBackCode = GlyphBuilder.NullIfEmpty(frame.Back[row, col], emptyChar);
                var material = world.Materials.Get(gameObject.MaterialName);
                if (character == gameObject.Sprite.MaterialChar && material.Character is { } materialCharacter)
                {
                    character = materialCharacter;
                }

                var foreColor = GlyphBuilder.ResolveColor(palette, GlyphBuilder.DefaultForeColor, gameObject.TintColor, cellForeCode, gameObject.ForeColorOverride, gameObject.Sprite.DefaultForeColor, material.ForegroundColor, world.DefaultForeColor);
                var backColor = GlyphBuilder.ResolveColor(palette, null, cellBackCode, gameObject.BackColorOverride, gameObject.Sprite.DefaultBackColor, material.BackgroundColor, world.DefaultBackColor);
                glyphs.Add(ToGlyph(cellPosition, character, foreColor, backColor, camera));
            }
        }
    }

    private Glyph ToGlyph(Vector2D worldPosition, char character, string? foreColor, string? backColor, Camera camera)
    {
        var relative = worldPosition - camera.Position;
        var pixelX = relative.X * CellWidthPixels;
        var pixelY = relative.Y * CellHeightPixels;
        return GlyphBuilder.BuildGlyph(pixelX, pixelY, character, foreColor, backColor);
    }
}
