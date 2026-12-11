namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// A world's optional far-away scenery strip (<c>{WorldName}_parallax_*</c> files plus the
/// <c>[Parallax]</c> settings section), drawn behind the background layer on the world's top
/// rows. Its characters repeat horizontally and scroll at <see cref="Speed"/> times the
/// camera's horizontal movement; vertically the strip stays on the world's top rows.
/// See <see cref="Rendering.WorldRenderer"/>.
/// </summary>
public sealed class ParallaxLayer
{
    /// <summary>One repeating tile of the layer, sized by its own file content.</summary>
    public required char[,] Chars { get; init; }

    /// <summary>Resolved foreground color per <see cref="Chars"/> cell.</summary>
    public required string?[,] ForeColors { get; init; }

    /// <summary>Resolved fill color per <see cref="Chars"/> cell, or null to show <see cref="BackdropColor"/>.</summary>
    public required string?[,] BackColors { get; init; }

    /// <summary>
    /// Fill color for every cell of the layer's rows across the whole world, behind its
    /// characters; null for no fill.
    /// </summary>
    public string? BackdropColor { get; init; }

    /// <summary>
    /// Horizontal scroll speed relative to the world: 0 stays fixed on screen, 1 moves with
    /// the world (no parallax).
    /// </summary>
    public double Speed { get; init; }

    public int Width => Chars.GetLength(1);

    public int Height => Chars.GetLength(0);
}
