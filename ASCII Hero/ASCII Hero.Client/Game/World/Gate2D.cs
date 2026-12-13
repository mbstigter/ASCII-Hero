using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;

namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// A door, hatch or similar passage that is solid while closed and passable while open. It is
/// opened in one of two ways: with a key (<see cref="LockName"/> set - the player presses the
/// action key next to it with the key gear selected and holding the matching <see cref="Key2D"/>, see
/// <see cref="World2D.TryOperateGate"/>; the same press closes it again, unless something solid is in
/// the way), or by a <see cref="Switch2D"/>
/// (<see cref="LinkName"/> set - it follows that switch's state and can close again). A gate has
/// at most one of the two.
/// </summary>
public class Gate2D : TwoStateObject2D, ILinkTarget
{
    private Vector2D _closedPosition;
    private bool _closing;

    /// <summary>Name of the key that opens this gate, from the placement's <c>Lock</c> key. Null if it is not key-operated.</summary>
    public string? LockName { get; set; }

    /// <summary>Name of the switch that drives this gate, from the placement's <c>Link</c> key. Null if it is not switch-operated.</summary>
    public string? LinkName { get; set; }

    /// <summary>Optional direction in which the gate artwork expands. Omitted keeps the authored top-left corner fixed.</summary>
    public Vector2D? OpenDirection { get; set; }

    /// <summary>Direction in which this gate admits daylight, removing darkness without adding glow.</summary>
    public Vector2D? LightDirection { get; set; }

    /// <summary>Maximum axial depth in cells of the optional beam; narrowing may end it sooner.</summary>
    public int LightDepth { get; set; }

    /// <summary>Source strength at the closed opening, from 0 to 100, before opening progress and depth fade.</summary>
    public double LightStrength { get; set; }

    public bool VerticalSmoothing { get; set; }

    /// <summary>Horizontal beam's upper edge angle in degrees: positive outward (up), negative inward (down).</summary>
    public double LightAngleTop { get; set; }

    /// <summary>Horizontal beam's lower edge angle in degrees: positive outward (down), negative inward (up).</summary>
    public double LightAngleBottom { get; set; }

    /// <summary>Vertical beam's left edge angle in degrees: positive outward (left), negative inward (right).</summary>
    public double LightAngleLeft { get; set; }

    /// <summary>Vertical beam's right edge angle in degrees: positive outward (right), negative inward (left).</summary>
    public double LightAngleRight { get; set; }

    /// <summary>The authored position of the closed doorway, unchanged as the artwork animates.</summary>
    public Vector2D ClosedPosition => _closedPosition;

    /// <summary>Closed doorway dimensions used to anchor the opening and optional light.</summary>
    public Vector2D ClosedSize => new(ClosedFrame.Width, ClosedFrame.Height);

    /// <summary>Fraction of the gate's opening animation currently displayed, from 0 (closed) to 1 (open).</summary>
    public double OpeningProgress
    {
        get
        {
            if (UsesSingleMotionClip)
            {
                return FrameProgress(Clip);
            }
            if (OnClipName is not null && string.Equals(Clip.Name, OnClipName, StringComparison.OrdinalIgnoreCase)
                && IsTimedOneShot(Clip))
            {
                return FrameProgress(Clip);
            }
            return IsOn ? 1 : 0;
        }
    }

    private bool UsesSingleMotionClip => OnClipName is null && IsTimedOneShot(Clip);

    protected override Vector2D CollisionPosition => IsOn ? Position : _closedPosition;

    public override void SpawnTwoState(SpriteAsset sprite, string? offClipName, string? onClipName, bool initialOn, Vector2D position, int span = 0)
    {
        base.SpawnTwoState(sprite, offClipName, onClipName, initialOn, position, span);
        _closedPosition = position;
        if (UsesSingleMotionClip)
        {
            SetFrame(sprite, Clip.Name, initialOn ? Clip.Frames.Count - 1 : 0, span, reverse: !initialOn);
        }
        else if (initialOn && onClipName is not null && IsTimedOneShot(sprite.GetClip(onClipName)))
        {
            var openClip = sprite.GetClip(onClipName);
            SetFrame(sprite, onClipName, openClip.Frames.Count - 1, span, reverse: false);
        }
        UpdatePosition();
    }

    private SpriteFrame ClosedFrame
    {
        get
        {
            var clip = Sprite.GetClip(OffClipName!);
            return SpriteFrameTiler.Tile(clip.Frames[UsesSingleMotionClip ? 0 : clip.DefaultFrame], clip.TileAxis, Span,
                clip.SectionLayout, Sprite.LightOffsetXFor(clip), Sprite.LightOffsetYFor(clip));
        }
    }

    /// <summary>The gate's closed collision shape in world coordinates, even while it is open.</summary>
    public IReadOnlyList<Rect> ClosedCollisionRects => [.. CollisionShapeBuilder
        .DeriveRectangles(ClosedFrame.Chars, Sprite.EmptyChar)
        .Select(rect => rect.Translate(_closedPosition))];

    internal void InitializeLinkedState(bool on)
    {
        SetState(on);
        if (UsesSingleMotionClip)
        {
            SetFrame(Sprite, Clip.Name, on ? Clip.Frames.Count - 1 : 0, Span, reverse: !on);
        }
        else if (on && OnClipName is not null && IsTimedOneShot(Sprite.GetClip(OnClipName)))
        {
            var openClip = Sprite.GetClip(OnClipName);
            SetFrame(Sprite, OnClipName, openClip.Frames.Count - 1, Span, reverse: false);
        }
        UpdatePosition();
    }

    public override void SetState(bool on)
    {
        if (IsOn == on)
        {
            return;
        }

        var singleMotionClip = UsesSingleMotionClip;
        var wasClosing = _closing;
        var previousFrame = AnimationFrameIndex;
        var previousClipName = Clip.Name;
        _closing = false;
        base.SetState(on);

        if (singleMotionClip)
        {
            SetFrame(Sprite, previousClipName, previousFrame, Span, reverse: !on);
            UpdatePosition();
            return;
        }

        if (OnClipName is null)
        {
            UpdatePosition();
            return;
        }

        var openClip = Sprite.GetClip(OnClipName);
        if (!IsTimedOneShot(openClip))
        {
            UpdatePosition();
            return;
        }

        if (on)
        {
            var startFrame = wasClosing ? previousFrame : AnimationFrameIndex;
            SetFrame(Sprite, OnClipName, startFrame, Span, reverse: false);
        }
        else
        {
            var startFrame = string.Equals(previousClipName, OnClipName, StringComparison.OrdinalIgnoreCase)
                ? previousFrame : openClip.Frames.Count - 1;
            if (startFrame > 0)
            {
                _closing = true;
                SetFrame(Sprite, OnClipName, startFrame, Span, reverse: true);
            }
        }
        UpdatePosition();
    }

    public override bool AdvanceAnimation(double deltaSeconds)
    {
        var advanced = base.AdvanceAnimation(deltaSeconds);
        if (_closing && AnimationFrameIndex == 0)
        {
            _closing = false;
            var closedClip = Sprite.GetClip(OffClipName!);
            SetFrame(Sprite, OffClipName!, closedClip.DefaultFrame, Span);
        }
        UpdatePosition();
        return advanced;
    }

    protected override SpriteFrame GetCollisionFrame(SpriteFrame displayedFrame) => IsOn ? displayedFrame : ClosedFrame;

    protected override void OnStateChanged() => IsPassable = IsOn;

    private void UpdatePosition()
    {
        var closedSize = ClosedSize;
        var x = OpenDirection is { } direction && direction.Equals(new Vector2D(-1, 0))
            ? _closedPosition.X + closedSize.X - Frame.Width : _closedPosition.X;
        var y = OpenDirection is { } verticalDirection && verticalDirection.Equals(new Vector2D(0, -1))
            ? _closedPosition.Y + closedSize.Y - Frame.Height : _closedPosition.Y;
        Position = new Vector2D(x, y);
    }

    private double FrameProgress(SpriteClip clip) => clip.Frames.Count <= 1 ? 1 : AnimationFrameIndex / (double)(clip.Frames.Count - 1);

    private static bool IsTimedOneShot(SpriteClip clip) => clip.AnimationMode == AnimationMode.Once
        && clip.FrameDurationSeconds is > 0 && clip.Frames.Count > 1;
}
