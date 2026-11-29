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

    public List<Glyph> BuildFrame(World2D world, Camera camera, double viewportWidthCells, double viewportHeightCells)
    {
        var glyphs = new List<Glyph>();

        AddBackgroundGlyphs(glyphs, world, camera, viewportWidthCells, viewportHeightCells);

        var viewLeft = camera.Position.X;
        var viewTop = camera.Position.Y;
        var viewRight = camera.Position.X + viewportWidthCells;
        var viewBottom = camera.Position.Y + viewportHeightCells;

        // Draw every Behind body (terrain, water, platforms, collectables, spent items, ...) before any
        // Normal one (the player, balls, hazards, ...), regardless of each one's order in world.Objects
        // (itself just the placement grid's row-by-row scan order) - otherwise a static body
        // placed later in the grid than a mover it overlaps (e.g. a passable body of water
        // beneath balls dropped above it) would paint over that mover's glyphs every frame,
        // even though Passable only ever affects collision, never draw order.
        foreach (var body in world.Objects)
        {
            if (body.DrawLayer != DrawLayer.Behind)
            {
                continue;
            }

            // Skip any game object whose bounding box doesn't intersect the visible viewport at
            // all, before touching its (possibly much larger) sprite frame grid - avoids doing
            // per-cell work for objects that are nowhere near the camera.
            if (body.Position.X + body.Size.X <= viewLeft || body.Position.X >= viewRight ||
                body.Position.Y + body.Size.Y <= viewTop || body.Position.Y >= viewBottom)
            {
                continue;
            }

            AddGameObjectGlyphs(glyphs, body, world, camera);
        }

        foreach (var body in world.Objects)
        {
            if (body.DrawLayer != DrawLayer.Normal)
            {
                continue;
            }

            if (body.Position.X + body.Size.X <= viewLeft || body.Position.X >= viewRight ||
                body.Position.Y + body.Size.Y <= viewTop || body.Position.Y >= viewBottom)
            {
                continue;
            }

            var attachedEquipment = (body as Player2D)?.UpdateAttachedEquipment();
            var equipmentInFront = (body as Player2D)?.IsEquipmentInFront == true;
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

        AddForegroundGlyphs(glyphs, world, camera, viewportWidthCells, viewportHeightCells);

        return glyphs;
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
    /// top of every static and non-static game object drawn above - so a world can place purely
    /// visual decoration (prison bars, foliage overhang, ...) that always reads as being in front
    /// of the player and everything else, without a full per-object z-order system. A world with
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
