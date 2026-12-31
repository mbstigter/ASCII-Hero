using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Client.Game.World;

/// <summary>One frame of the parallax tile: characters plus their resolved colors.</summary>
public sealed class ParallaxFrame
{
    public required char[,] Chars { get; init; }

    /// <summary>Resolved foreground color per <see cref="Chars"/> cell.</summary>
    public required string?[,] ForeColors { get; init; }

    /// <summary>Resolved fill color per <see cref="Chars"/> cell, or null for no fill (showing the layer's backdrop).</summary>
    public required string?[,] BackColors { get; init; }
}

/// <summary>
/// A world's optional far-away scenery strip (local or shared parallax art plus the world's
/// <c>[Parallax]</c> settings sections), drawn behind the background layer on the world's top
/// rows. Its tile repeats horizontally and scrolls at <see cref="Speed"/> times the camera's
/// horizontal movement, plus a steady <see cref="Drift"/>; vertically the strip stays on the
/// world's top rows. A multi-frame tile animates like a sprite clip; all available variants are
/// retained and one is selected at load (<see cref="Clip"/>). See <see cref="Rendering.WorldRenderer"/>.
/// </summary>
public sealed class ParallaxLayer
{
    private FrameAnimator? _animator;

    /// <summary>The variant shown: <c>Default</c>, <c>Dawn</c>, <c>Day</c>, <c>Dusk</c> or <c>Night</c>.</summary>
    public required string Clip { get; init; }

    /// <summary>The tile's frames, all the same size, sized by their own file content.</summary>
    public required IReadOnlyList<ParallaxFrame> Frames { get; init; }

    /// <summary>Fill color for the layer's rows across the whole world, behind the tile; null for no fill.</summary>
    public string? BackdropColor { get; init; }

    /// <summary>
    /// Horizontal scroll speed relative to the world: 0 stays fixed on screen, 1 moves with
    /// the world (no parallax).
    /// </summary>
    public double Speed { get; init; }

    /// <summary>Steady sideways movement of the tile, in cells per second; positive moves right.</summary>
    public double Drift { get; init; }

    /// <summary>Seconds per animation frame, or null for no animation (shows <see cref="DefaultFrame"/>).</summary>
    public double? FrameDurationSeconds { get; init; }

    public AnimationMode AnimationMode { get; init; }

    public int DefaultFrame { get; init; }

    public bool Reverse { get; init; }

    /// <summary>How far <see cref="Drift"/> has moved the tile, in cells, kept within one tile width.</summary>
    public double DriftOffset { get; private set; }

    public ParallaxFrame CurrentFrame => Frames[_animator?.FrameIndex ?? DefaultFrame];

    public int Width => Frames[0].Chars.GetLength(1);

    public int Height => Frames[0].Chars.GetLength(0);

    /// <summary>Moves the drift and steps the animation on by <paramref name="deltaSeconds"/>.</summary>
    public void Advance(double deltaSeconds)
    {
        DriftOffset = ((DriftOffset + Drift * deltaSeconds) % Width + Width) % Width;

        if (FrameDurationSeconds is not { } frameDurationSeconds)
        {
            return;
        }

        if (_animator is null)
        {
            _animator = new FrameAnimator();
            _animator.Start(DefaultFrame, Frames.Count, AnimationMode, Reverse);
        }

        _animator.AddProgress(deltaSeconds);
        while (_animator.TryStep(frameDurationSeconds, Frames.Count, AnimationMode))
        {
        }
    }
}
