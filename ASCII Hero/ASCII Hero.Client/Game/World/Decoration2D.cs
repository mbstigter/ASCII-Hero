using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// A purely visual placement (<c>Kind = BackgroundDecoration</c> or <c>ForegroundDecoration</c>):
/// drawn, animated, lit and able to give off light, but never part of physics, collision or
/// links. Decorations live in <see cref="World2D.Decorations"/>, not in <see cref="World2D.Objects"/>,
/// so no physics loop ever sees them. The concrete type decides where it is drawn (see
/// <see cref="Rendering.WorldRenderer"/>).
/// </summary>
public abstract class Decoration2D : Body2D
{
    protected Decoration2D()
    {
        MotionMode = MotionMode.Static;
        IsPassable = true;
    }

    /// <summary>Assigns the loaded sprite asset/clip/frame and world position for this instance.</summary>
    public void Spawn(SpriteAsset sprite, string clipName, int frameIndex, Vector2D position, int span = 0)
    {
        SetFrame(sprite, clipName, frameIndex, span);
        Position = position;
    }
}
