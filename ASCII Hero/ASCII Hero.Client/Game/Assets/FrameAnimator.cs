namespace ASCII_Hero.Client.Game.Assets;

/// <summary>
/// Which frame a multi-frame clip shows and how it steps to the next one: the single frame
/// stepping rule shared by sprite bodies (<see cref="World.Body2D.AdvanceAnimation"/>), world
/// thumbnails (<see cref="WorldSummary"/>) and the parallax layer (<see cref="World.ParallaxLayer"/>).
/// The owner adds progress (time, or distance for a travel-driven clip) and takes steps while
/// enough has built up.
/// </summary>
public sealed class FrameAnimator
{
    private int _direction = 1;
    private double _progress;

    public int FrameIndex { get; private set; }

    /// <summary>
    /// Restarts at <paramref name="frameIndex"/> with no progress, stepping toward lower frames when
    /// <paramref name="reverse"/> is set. A PingPong clip starting on its first or last frame always
    /// heads into the clip.
    /// </summary>
    public void Start(int frameIndex, int frameCount, AnimationMode mode, bool reverse)
    {
        FrameIndex = frameIndex;
        _progress = 0;
        _direction = reverse ? -1 : 1;
        if (mode == AnimationMode.PingPong)
        {
            if (frameIndex == 0)
            {
                _direction = 1;
            }
            else if (frameIndex == frameCount - 1)
            {
                _direction = -1;
            }
        }
    }

    public void AddProgress(double amount) => _progress += amount;

    /// <summary>
    /// Takes one frame step if at least <paramref name="progressPerFrame"/> progress has built up,
    /// returning false otherwise. Loop wraps around, Once holds on the end frame, PingPong bounces;
    /// Off, a single frame or a non-positive <paramref name="progressPerFrame"/> never steps.
    /// </summary>
    public bool TryStep(double progressPerFrame, int frameCount, AnimationMode mode)
    {
        if (frameCount <= 1 || mode == AnimationMode.Off || !(progressPerFrame > 0) || _progress < progressPerFrame)
        {
            return false;
        }

        _progress -= progressPerFrame;
        if (mode == AnimationMode.Loop)
        {
            FrameIndex = (FrameIndex + _direction + frameCount) % frameCount;
        }
        else if (mode == AnimationMode.Once)
        {
            FrameIndex = Math.Clamp(FrameIndex + _direction, 0, frameCount - 1);
        }
        else
        {
            FrameIndex += _direction;
            if (FrameIndex >= frameCount - 1)
            {
                FrameIndex = frameCount - 1;
                _direction = -1;
            }
            else if (FrameIndex <= 0)
            {
                FrameIndex = 0;
                _direction = 1;
            }
        }

        return true;
    }
}
