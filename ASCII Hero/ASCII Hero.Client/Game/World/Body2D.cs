using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;

namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// Base class for anything that lives in the game world at a floating-point position and is
/// backed by a loaded sprite frame (characters/foregroundcolors/backgroundcolors/materials
/// grid). Size and collision shape are both derived once from the frame's actual grid data via
/// <see cref="CollisionShapeBuilder"/>, so every sprite-backed object - the player, static
/// platforms, hazards, collectables - shares one loading/shape-derivation path instead of each
/// subclass repeating it.
/// </summary>
public abstract class Body2D
{
    private IReadOnlyList<Rect> _localCollisionRects = [];
    private double _animationProgress;
    private int _animationFrameIndex;
    private int _animationDirection = 1;
    private int _span;
    private bool _initialMaterialSelected;

    /// <summary>Position of the body's top-left corner, in world cells (not pixels).</summary>
    public Vector2D Position { get; set; }

    /// <summary>Size of the body's bounding box, in world cells.</summary>
    public Vector2D Size { get; set; } = new(1, 1);

    /// <summary>
    /// Whether this body is immune to collision response - <see cref="Physics.CollisionSystem"/>
    /// never corrects its own position/velocity when something collides with it (it only ever
    /// modifies the *other* side of a solid collision). True for <see cref="MotionMode.Static"/>
    /// and <see cref="MotionMode.Kinematic"/>. This is orthogonal to whether the body actually
    /// moves: a kinematic body (see <see cref="KinematicObject2D"/>) drives its own prescribed
    /// motion every frame and other bodies collide against/are carried by it, but it is never
    /// itself pushed, bounced, or halted by anything it touches.
    /// </summary>
    public bool IsImmovable => MotionMode is MotionMode.Static or MotionMode.Kinematic;

    /// <summary>Whether forces and collisions move this body (<see cref="MotionMode.Dynamic"/>).</summary>
    public bool IsDynamic => MotionMode == MotionMode.Dynamic;

    /// <summary>
    /// How this body moves (see <see cref="World.MotionMode"/>). Defaults to <see cref="World.MotionMode.Dynamic"/>;
    /// each concrete type sets its own default in its constructor, and the world loader may
    /// override it for a placement.
    /// </summary>
    public MotionMode MotionMode { get; protected set; } = MotionMode.Dynamic;

    private DrawLayer? _drawLayer;

    /// <summary>
    /// Which draw pass this body belongs to. Unless set explicitly, immovable (static and kinematic)
    /// bodies are <see cref="World.DrawLayer.Behind"/> and dynamic ones <see cref="World.DrawLayer.Normal"/>,
    /// so a body that changes mode keeps its look only if its type sets this explicitly.
    /// </summary>
    public DrawLayer DrawLayer
    {
        get => _drawLayer ?? (IsImmovable ? DrawLayer.Behind : DrawLayer.Normal);
        set => _drawLayer = value;
    }

    /// <summary>Current velocity in cells per second. Only meaningful for a body that moves (any mode but Static).</summary>
    public Vector2D Velocity { get; set; }

    /// <summary>Whether the world's gravity acts on this body (only applies while it is Dynamic).</summary>
    public bool GravityAffected { get; set; } = true;

    /// <summary>Whether a body responds to buoyancy, drag and flow of the medium it is in (only applies while it is Dynamic).</summary>
    public bool MediumAffected { get; set; } = true;

    /// <summary>
    /// Whether this body may be put to sleep at all once it and everything it touches come to
    /// rest (see <see cref="Physics.SleepSystem"/>). False by default; only passive bodies with no
    /// motor or intent of their own opt in, so a body that can start moving by itself never sleeps.
    /// </summary>
    public virtual bool CanSleep => false;

    /// <summary>
    /// Whether this body is currently asleep: excluded from force integration and from collision
    /// resolution against solids and other sleeping bodies, with its velocity held at zero and its
    /// last resolved contacts kept as-is (so it still reports grounded/supported). Set and cleared
    /// only through <see cref="Sleep"/>/<see cref="Wake"/>.
    /// </summary>
    public bool IsSleeping { get; private set; }

    /// <summary>
    /// How long (seconds) this body has continuously stayed near <see cref="RestAnchor"/> while
    /// awake - reset whenever it moves away or is disturbed. See <see cref="Physics.SleepSystem"/>.
    /// </summary>
    public double RestSeconds { get; set; }

    /// <summary>Where this body was when its current rest period (<see cref="RestSeconds"/>) started.</summary>
    public Vector2D RestAnchor { get; set; }

    /// <summary>
    /// Puts this body to sleep: velocity is zeroed (it is at rest by definition) and its measured
    /// step motion cleared, so bodies resting on it are judged against a stationary support.
    /// </summary>
    public void Sleep()
    {
        if (this is IPhysicsBody physicsBody)
        {
            physicsBody.Velocity = Vector2D.Zero;
        }

        LastStepDisplacementX = 0.0;
        IsSleeping = true;
    }

    /// <summary>Wakes this body so it is integrated and collided normally again, restarting its rest timer.</summary>
    public void Wake()
    {
        IsSleeping = false;
        RestSeconds = 0.0;
    }

    /// <summary>
    /// This frame's raw horizontal move/patrol intent (-1 = left, 0 = none/holding position,
    /// +1 = right), owned and set by whatever drives this body's own movement decisions - the
    /// player's input (<see cref="Player2D"/>, from <c>InputState.IsLeftKeyDown</c>/
    /// <c>IsRightKeyDown</c>) or an AI's patrol direction (<see cref="DynamicHazard2D"/>, from its
    /// own patrol-direction flag) - and read generically by <see cref="ResolveHorizontalFacing()"/>.
    /// Deliberately independent of <see cref="IPhysicsBody.Velocity"/>: velocity is downstream of
    /// physics (platform carry, residual momentum, impulses) and is not a reliable proxy for
    /// "which way is this body trying to go" once more than one force can act on it, whereas intent
    /// is simple, always available, and immune to whatever the body happens to be standing on or
    /// drifting through.
    /// </summary>
    public double MoveIntentX { get; set; }

    /// <summary>
    /// This frame's raw vertical move intent (-1 = up, 0 = none/holding position, +1 = down),
    /// the vertical counterpart to <see cref="MoveIntentX"/> - same rationale: <see cref="IClimberBody.IsClimbing"/>'s
    /// vertical <see cref="IPhysicsBody.Velocity"/>.Y is downstream of the same mass-scaled
    /// motor force convergence as horizontal movement, so it asymptotically approaches (but
    /// essentially never exactly reaches) its zero target while idle on a climbable - reading it
    /// directly for facing (see <see cref="ResolveVerticalFacing(double)"/>) would leave the climb
    /// pose stuck on Up/Down and never resolve to Idle.
    /// <see cref="Physics.PhysicsSystem.Step"/>, exactly like <see cref="MoveIntentX"/>.
    /// </summary>
    public double MoveIntentY { get; set; }

    /// <summary>
    /// Whether a body is passable. Immovable passable bodies do not block the collision solver.
    /// A dynamic passable body that is not a live collectable still collides with terrain but is
    /// ignored by other movers; live dynamic collectables can collide with movers other than collectors.
    /// Passable dynamic bodies do not prevent gates from closing.
    /// </summary>
    public bool IsPassable { get; set; }

    /// <summary>
    /// Whether this static, passable body is a world-authored ambient-medium volume (water and the
    /// like) that <see cref="Physics.PhysicsSystem"/> may resolve into <see cref="CurrentMedium"/>.
    /// Opt-in per placement via the <c>Medium</c> key, so no other kind of passable body (hazard,
    /// collectable, open gate, switch, ladder) can accidentally act as a medium.
    /// </summary>
    public bool IsMediumCandidate { get; set; }

    /// <summary>Optional sound played when this body is collected, from the placement's <c>CollectSound</c> key.</summary>
    public string? CollectSoundName { get; set; }

    /// <summary>Optional sound played when this body is operated, from the placement's <c>OperateSound</c> key.</summary>
    public string? OperateSoundName { get; set; }

    /// <summary>
    /// Whether the player can climb this static body - straight up/down movement,
    /// held by a friction-limited grip (gravity stays on). Checked generically by <see cref="Physics.PhysicsSystem"/>
    /// against the player's current overlap each frame, independent of concrete type or look -
    /// any static placement can opt in via this flag (typically an upright one: a vertical ladder
    /// or pipe, a hanging rope). A climbable body is not automatically passable; set
    /// <see cref="IsPassable"/> too if it shouldn't also block movement (the usual case).
    /// </summary>
    public bool IsClimbable { get; set; }

    /// <summary>
    /// Which climbing pose a climber shows while gripping this <see cref="IsClimbable"/> body
    /// (visual only; physics is identical for every style). See <see cref="World.ClimbStyle"/>.
    /// </summary>
    public ClimbStyle ClimbStyle { get; set; } = ClimbStyle.Climb;

    /// <summary>
    /// Whether the player can hang and move laterally from this static body -
    /// held by a friction-limited grip with hands at its level. Contact is detected by
    /// <see cref="Physics.CollisionSystem"/> from hand-level overlap, with limited reach for
    /// an existing grip, independent of concrete type or look (typically
    /// a lying-flat placement: a horizontal pipe or ladder, a stretched rope). A hangable body is
    /// not automatically passable; set <see cref="IsPassable"/> too if it shouldn't also block
    /// movement (the usual case).
    /// </summary>
    public bool IsHangable { get; set; }

    /// <summary>
    /// Speed (cells/second) at which this body's surface moves while the body itself stays put -
    /// e.g. a running climbable (<see cref="IsClimbable"/>) or hangable (<see cref="IsHangable"/>),
    /// such as moving rungs or a running rope. Zero for an ordinary surface. Loaded from the
    /// placement's <c>ConveyorDirection</c>/<c>ConveyorSpeed</c> keys, which only static bodies
    /// (<see cref="IsImmovable"/>, including kinematic ones) accept - always zero on a movable body.
    /// Combined with the body's own velocity by <see cref="GetCarryVelocity"/>.
    /// </summary>
    public Vector2D ConveyorVelocity { get; set; }

    /// <summary>
    /// The velocity something held onto or riding this body should be carried at: the body's own
    /// <see cref="IPhysicsBody.Velocity"/> if it moves at all (e.g. a patrolling kinematic climbable;
    /// zero for plain static terrain) plus its <see cref="ConveyorVelocity"/> (e.g. a fixed conveyor or running hangable).
    /// </summary>
    public Vector2D GetCarryVelocity()
    {
        var ownVelocity = this is IPhysicsBody moving ? moving.Velocity : default;
        return new Vector2D(ownVelocity.X + ConveyorVelocity.X, ownVelocity.Y + ConveyorVelocity.Y);
    }

    /// <summary>The sprite asset this object was spawned from.</summary>
    public SpriteAsset Sprite { get; private set; } = null!;

    /// <summary>
    /// This body's material name: its placement's <c>Material</c> if set, otherwise its sprite's
    /// <see cref="Assets.SpriteAsset.DefaultMaterial"/>. Set once at spawn (the first
    /// <see cref="SetFrame"/>, then overridden by the placement) and never changed by later
    /// frame, clip or pose switches. Null if neither names a material.
    /// </summary>
    public string? MaterialName { get; set; }

    /// <summary>
    /// Per-instance color code (see <c>Global/ColorPalette.ini</c>) overriding this body's sprite's own
    /// <see cref="Assets.SpriteAsset.DefaultForeColor"/>/<see cref="Assets.SpriteAsset.DefaultBackColor"/>,
    /// set from this placement's <c>ForegroundColor</c>/<c>BackgroundColor</c> ini key (see
    /// <see cref="World.World2D.LoadAsync"/>). Null if the placement didn't specify one, in which
    /// case the sprite/world/hardcoded fallback chain applies unchanged (see
    /// <see cref="Rendering.WorldRenderer"/>). Mirrors <see cref="MaterialName"/>'s per-instance
    /// <c>Material</c> override - lets one sprite asset (e.g. the one shared <c>Ball</c>) be
    /// placed multiple times with a different color each time, without needing a separate asset
    /// per color.
    /// </summary>
    public char? ForeColorOverride { get; set; }

    /// <summary>
    /// See <see cref="ForeColorOverride"/>. A placement may write <c>BackgroundColor = WorldBackdrop</c>,
    /// which the loader resolves to the world's backdrop color code here, or <c>BackgroundColor = None</c>,
    /// stored as <see cref="Assets.IniValueParser.NoFillColorCode"/> (no fill, see-through).
    /// </summary>
    public char? BackColorOverride { get; set; }

    /// <summary>Percentage removed from this placement's sprite light masks: zero is unchanged, 100 emits no light.</summary>
    public double DimLight { get; set; }

    /// <summary>Resolved palette color for emitted sprite light; null means white.</summary>
    public LightColor? LightColor { get; set; }

    /// <summary>
    /// Temporary foreground color code applied over every visible cell of this body while a
    /// following <see cref="EffectInstance2D"/> with a tint plays (e.g. the player blinking on a
    /// checkpoint). Recomputed every frame by <see cref="Rendering.AnimationSystem.Update"/> and
    /// wins over the whole normal foreground color chain. Null when no tint is active.
    /// </summary>
    public char? TintColor { get; set; }

    /// <summary>
    /// Relative mass per world-cell "volume", resolved from <see cref="MaterialName"/> via
    /// <see cref="World.World2D.Materials"/> once this body is placed into a world (see
    /// <see cref="World.World2D.LoadAsync"/>). Defaults to 0 until resolved, but an object type's
    /// ini section may instead set an explicit <c>Density</c> override to depart from its resolved
    /// material's density outright (e.g. a body whose effective density changes per-instance or at
    /// runtime, like water that's been heated) while still inheriting that material's other
    /// properties. Assigning it also fixes <see cref="Mass"/> from the body's footprint at that
    /// moment (normally its spawn pose), so later pose/frame changes never change its mass.
    /// </summary>
    public double Density
    {
        get => _density;
        set
        {
            _density = value;
            _mass = value * Size.X * Size.Y;
        }
    }

    private double _density;
    private double _mass;

    /// <summary>Coulomb grip coefficient (0 = frictionless, 1 = very grippy, above 1 allowed), resolved the same way as <see cref="Density"/>.</summary>
    public double Friction { get; set; }

    /// <summary>
    /// Drag coefficient applied while immersed in this body's own material as someone else's
    /// ambient medium (see <see cref="CurrentMedium"/> and <c>Assets.Material.Viscosity</c>),
    /// resolved the same way as <see cref="Density"/>. Meaningless for a body's own motion -
    /// only read off whichever <see cref="Assets.Material"/> a passable volume resolves to, when
    /// some other body's <see cref="CurrentMedium"/> is being determined.
    /// </summary>
    public double Viscosity { get; set; }

    /// <summary>
    /// The material this body is currently immersed in - defaults to <c>Air</c>, overridden to a
    /// passable object's own resolved material wherever this body's collision rectangle overlaps
    /// one (see <see cref="Physics.PhysicsSystem"/>'s per-frame resolution). Unlike
    /// <see cref="IsGrounded"/>, this cannot be derived purely from already-stored contact state -
    /// resolving it requires scanning the world's passable volumes - so <see cref="Physics.PhysicsSystem"/>
    /// recomputes and assigns it once per physics step for every non-kinematic moving body,
    /// immediately before integrating that body's forces, rather than it being a stored flag
    /// mutated ad hoc over time. Code that reads it earlier in the same step (e.g. the player
    /// movement logic at the start of <see cref="Physics.PhysicsSystem.Step"/>) sees the value
    /// from the previous step.
    /// </summary>
    public Assets.Material CurrentMedium { get; set; } = Assets.MaterialLibrary.Undefined;

    /// <summary>
    /// Velocity of the medium this body is immersed in (a <see cref="FlowZone2D"/>'s flow, scaled
    /// by how much of the body is inside it; zero in a still medium), assigned together with
    /// <see cref="CurrentMedium"/> once per physics step.
    /// </summary>
    public Vector2D CurrentFlow { get; set; }

    /// <summary>
    /// Bounciness applied on collision (0 = no bounce, 1 = perfectly elastic), resolved the same
    /// way as <see cref="Density"/> unless a placement explicitly overrides it via the
    /// <c>Restitution</c> ini key (see <see cref="World.World2D.LoadAsync"/>).
    /// </summary>
    public double Restitution { get; set; }

    /// <summary>
    /// Relative impact stiffness (see <see cref="Assets.Material.Hardness"/>), resolved the same
    /// way as <see cref="Restitution"/> unless a placement overrides it via the <c>Hardness</c>
    /// ini key. Weights how much this body's own <see cref="Restitution"/> counts in a collision.
    /// </summary>
    public double Hardness { get; set; } = PhysicsConstants.DefaultMaterialHardness;

    /// <summary>
    /// This body's mass, used by <see cref="Physics.CollisionSystem"/>'s impulse resolution and
    /// <see cref="Physics.PhysicsSystem"/>'s force integration. Computed once, when
    /// <see cref="Density"/> is assigned at spawn, as density times the footprint area at that
    /// moment (<see cref="Size"/>'s width times height) - the simplest reasonable 2D proxy for
    /// volume, per docs/Decisions.md. It is deliberately NOT recomputed when the pose/frame
    /// changes the footprint afterwards: crouching or curling up doesn't change a body's real mass,
    /// only its collision shape.
    /// A creature whose real-world mass shouldn't just fall out of its footprint size (e.g. a
    /// snake being much lighter than a human despite a similar bounding box) should instead use a
    /// dedicated, appropriately-calibrated material (see <c>Global/MaterialLibrary.ini</c>)
    /// rather than an ad hoc per-placement override. Static bodies are always treated as
    /// effectively immovable regardless of this value (gated by <see cref="IsImmovable"/>, not by
    /// mass), so a static placement's mass is never actually used in collision math.
    /// </summary>
    public double Mass => _mass;

    /// <summary>The clip currently being displayed/collided against (e.g. "idle").</summary>
    public SpriteClip Clip { get; private set; } = null!;

    /// <summary>The specific frame within <see cref="Clip"/> currently active.</summary>
    public SpriteFrame Frame { get; private set; } = null!;

    /// <summary>The frame used to derive and verify collision geometry.</summary>
    public SpriteFrame CollisionFrame { get; private set; } = null!;

    /// <summary>
    /// Collision shape, as one or more rectangles in local cell coordinates (relative to the
    /// body's collision anchor, not world space). Derived from the active frame's actual grid
    /// data via <see cref="CollisionShapeBuilder"/>, excluding blank/empty cells from physics.
    /// </summary>
    public IReadOnlyList<Rect> LocalCollisionRects => _localCollisionRects;

    protected virtual Vector2D CollisionPosition => Position;

    /// <summary>
    /// The body's collision shape translated into world-space rectangles. Cached until its
    /// collision anchor or shape changes; a fresh array is built on change, so a list obtained
    /// earlier keeps describing the position it was read at.
    /// </summary>
    public IReadOnlyList<Rect> CollisionRects
    {
        get
        {
            var position = CollisionPosition;
            if (_worldCollisionRects is null
                || !ReferenceEquals(_worldCollisionRectsSource, _localCollisionRects)
                || _worldCollisionRectsPosition.X != position.X
                || _worldCollisionRectsPosition.Y != position.Y)
            {
                var rects = new Rect[_localCollisionRects.Count];
                for (var i = 0; i < rects.Length; i++)
                {
                    rects[i] = _localCollisionRects[i].Translate(position);
                }

                _worldCollisionRects = rects;
                _worldCollisionRectsSource = _localCollisionRects;
                _worldCollisionRectsPosition = position;
            }

            return _worldCollisionRects;
        }
    }

    private Rect[]? _worldCollisionRects;
    private IReadOnlyList<Rect>? _worldCollisionRectsSource;
    private Vector2D _worldCollisionRectsPosition;

    /// <summary>Edges of the body's <see cref="Position"/>/<see cref="Size"/> box in world space (not derived from the individual collision rectangles).</summary>
    public double Left => Position.X;
    public double Right => Position.X + Size.X;
    public double Top => Position.Y;
    public double Bottom => Position.Y + Size.Y;

    /// <summary>
    /// Assigns the sprite/clip/frame this object renders and collides as, deriving Size and
    /// collision rectangles from the frame's char grid. Called once at spawn time; for a
    /// non-animating object (a static shape variant) this is the only call needed. Animated
    /// objects can call this again later to switch frames/clips. When the sprite declares a
    /// <see cref="Assets.TileAxis"/> and <paramref name="span"/> (cells) is greater than 0, the
    /// frame's authored unit is repeated along that axis to exactly that length first (see
    /// <see cref="SpriteFrameTiler"/>), letting one small tileable unit build up an
    /// arbitrary-length platform/wall.
    /// </summary>
    protected void SetFrame(SpriteAsset sprite, string clipName, int frameIndex = 0, int span = 0, bool? reverse = null)
    {
        Sprite = sprite;
        Clip = sprite.GetClip(clipName);
        if (!_initialMaterialSelected)
        {
            MaterialName ??= Clip.DefaultMaterial ?? sprite.DefaultMaterial;
            _initialMaterialSelected = true;
        }
        _animationFrameIndex = frameIndex;
        _span = span;
        _animationProgress = 0;
        _animationDirection = (reverse ?? Clip.Reverse) ? -1 : 1;
        if (Clip.AnimationMode == AnimationMode.PingPong)
        {
            if (_animationFrameIndex == 0)
            {
                _animationDirection = 1;
            }
            else if (_animationFrameIndex == Clip.Frames.Count - 1)
            {
                _animationDirection = -1;
            }
        }

        ApplyFrame(Clip.Frames[_animationFrameIndex]);
    }

    protected int AnimationFrameIndex => _animationFrameIndex;

    /// <summary>Changes the displayed clip without restarting an unchanged animation.</summary>
    public void SetClip(string clipName)
    {
        if (!string.Equals(Clip.Name, clipName, StringComparison.OrdinalIgnoreCase))
        {
            SetFrame(Sprite, clipName, Sprite.GetClip(clipName).DefaultFrame);
        }
    }

    /// <summary>
    /// Turns this body into passable remains showing <paramref name="clipName"/>: its own motion stops
    /// (a kinematic body becomes static where it is; a dynamic one keeps only its vertical speed, so it
    /// still falls and settles).
    /// </summary>
    protected void BecomeRemains(string clipName)
    {
        IsPassable = true;
        if (MotionMode == MotionMode.Kinematic)
        {
            MotionMode = MotionMode.Static;
            Velocity = default;
        }
        else
        {
            Velocity = new Vector2D(0, Velocity.Y);
        }

        SetFrame(Sprite, clipName);
    }

    /// <summary>
    /// Advances the animation and cycles to the next frame once enough progress has built up:
    /// time for an ordinary clip (<see cref="SpriteClip.FrameDurationSeconds"/>), or distance
    /// travelled for a travel-driven clip (<see cref="SpriteClip.CellsPerFrame"/>) - see
    /// <see cref="GetAnimationTravelVelocity"/>. A travel-driven clip on a body with no travel to
    /// measure falls back to its time-based timing. No-ops immediately if the clip has neither
    /// setting, only one frame, or the clip's <see cref="AnimationMode"/> is
    /// <see cref="AnimationMode.Off"/> (holds forever on the frame set at spawn, e.g. a
    /// dead/inanimate variant of an otherwise-animated asset).
    /// Returns true if at least one frame step was taken this call (used to time per-frame
    /// sounds, e.g. footsteps).
    /// </summary>
    public virtual bool AdvanceAnimation(double deltaSeconds)
    {
        if (Clip.Frames.Count <= 1 || Clip.AnimationMode == AnimationMode.Off)
        {
            return false;
        }

        double progressPerFrame;
        if (Clip.CellsPerFrame is { } cellsPerFrame && GetAnimationTravelVelocity() is { } travelVelocity)
        {
            _animationProgress += GetTravelSpeedAlongClip(travelVelocity) * deltaSeconds;
            progressPerFrame = cellsPerFrame;
        }
        else if (Clip.FrameDurationSeconds is { } frameDurationSeconds && frameDurationSeconds > 0)
        {
            _animationProgress += deltaSeconds;
            progressPerFrame = frameDurationSeconds;
        }
        else
        {
            return false;
        }

        var advanced = false;
        while (_animationProgress >= progressPerFrame)
        {
            _animationProgress -= progressPerFrame;
            advanced = true;

            if (Clip.AnimationMode == AnimationMode.Loop)
            {
                _animationFrameIndex = (_animationFrameIndex + _animationDirection + Clip.Frames.Count) % Clip.Frames.Count;
            }
            else if (Clip.AnimationMode == AnimationMode.Once)
            {
                _animationFrameIndex = Math.Clamp(_animationFrameIndex + _animationDirection, 0, Clip.Frames.Count - 1);
            }
            else // PingPong (Off already returned above)
            {
                _animationFrameIndex += _animationDirection;

                // Bounce at the ends.
                if (_animationFrameIndex >= Clip.Frames.Count - 1)
                {
                    _animationFrameIndex = Clip.Frames.Count - 1;
                    _animationDirection = -1;
                }
                else if (_animationFrameIndex <= 0)
                {
                    _animationFrameIndex = 0;
                    _animationDirection = 1;
                }
            }

            ApplyFrame(Clip.Frames[_animationFrameIndex]);
        }

        return advanced;
    }

    /// <summary>
    /// The velocity a travel-driven clip (<see cref="SpriteClip.CellsPerFrame"/>) keeps pace
    /// with, or null when this body has no travel to measure (the clip then falls back to its
    /// <see cref="SpriteClip.FrameDurationSeconds"/>). A body that stays put reports its moving
    /// surface (<see cref="ConveyorVelocity"/>, e.g. a running rope or conveyor belt), or null if it
    /// has none; a moving body reports its own velocity relative to what it moves against (see
    /// <see cref="GetLocomotionReferenceVelocity"/>), so feet keep pace with the ground they
    /// step on rather than with the world.
    /// </summary>
    public virtual Vector2D? GetAnimationTravelVelocity()
    {
        if (IsImmovable || this is not IPhysicsBody moving)
        {
            return ConveyorVelocity.X != 0.0 || ConveyorVelocity.Y != 0.0 ? ConveyorVelocity : null;
        }

        return moving.Velocity - GetLocomotionReferenceVelocity();
    }

    /// <summary>
    /// The velocity of whatever this moving body's own locomotion pushes against: the solid it
    /// stands on (see <see cref="GetSurfaceVelocityX"/>) while grounded, otherwise the medium it is
    /// immersed in (<see cref="CurrentFlow"/>, zero in still air or water).
    /// </summary>
    protected virtual Vector2D GetLocomotionReferenceVelocity() =>
        IsGrounded ? new Vector2D(GetSurfaceVelocityX(), 0.0) : CurrentFlow;

    /// <summary>
    /// The travel speed along the active clip's own axis: horizontal for a <c>_left</c>/<c>_right</c>
    /// clip, vertical for an <c>_up</c>/<c>_down</c> clip, and the full speed for any other clip.
    /// </summary>
    private double GetTravelSpeedAlongClip(Vector2D travelVelocity) => Clip.Facing switch
    {
        Facing.Left or Facing.Right => Math.Abs(travelVelocity.X),
        Facing.Up or Facing.Down => Math.Abs(travelVelocity.Y),
        _ => Math.Sqrt(travelVelocity.X * travelVelocity.X + travelVelocity.Y * travelVelocity.Y),
    };

    /// <summary>
    /// Switches this body to display/collide as the clip for the given pose/facing pair (see
    /// docs/AssetFormat.md §2.6), re-deriving Size and collision rectangles from that clip's
    /// active frame exactly like <see cref="SetFrame"/> - a pose with a different silhouette
    /// (e.g. a shorter "Crawl" pose) is picked up automatically, with no separate pre-transition
    /// collision check required. No-ops if <paramref name="sprite"/> has no <c>[Poses]</c> at all
    /// (preserving single-clip behavior), or if the resolved clip is already active (avoiding
    /// resetting that clip's own animation timer every call). Throws if the sprite has poses but
    /// not the requested one.
    /// </summary>
    public void SetPose(SpriteAsset sprite, string pose, Facing facing)
    {
        if (sprite.Poses is null)
        {
            return;
        }

        if (!sprite.Poses.TryGetValue(pose, out var poseDef))
        {
            throw new InvalidOperationException($"Sprite '{sprite.Name}' declares no '{pose}' pose.");
        }

        var clipName = poseDef.GetClipName(facing);
        if (Sprite == sprite && Clip is not null && string.Equals(Clip.Name, clipName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // DefaultFrame is tuned per-clip (e.g. to center a 3-frame Left/Idle/Right head-turn so
        // PingPong bounces symmetrically), but different clips of the same asset can have fewer
        // frames (e.g. a 2-frame walk cycle). Clamp so switching to a shorter clip never starts
        // out-of-range - and, critically, never starts a PingPong clip already pinned at its last
        // frame, which would otherwise waste its first bounce tick returning to that same frame.
        var targetClip = sprite.GetClip(clipName);
        var startFrame = Math.Min(targetClip.DefaultFrame, targetClip.Frames.Count - 1);

        SetFrame(sprite, clipName, startFrame);
    }

    /// <summary>
    /// Resolves a left/right <see cref="Facing"/> from a raw horizontal velocity value. Prefer the
    /// parameterless <see cref="ResolveHorizontalFacing()"/> overload (reads <see cref="MoveIntentX"/>)
    /// for anything that decides its own on-screen facing - this overload remains only for
    /// <see cref="ResolveVerticalFacing"/>'s equivalent vertical case (climbing has no separate
    /// "intent" concept of its own; its vertical velocity IS its intent, set directly from
    /// up/down input) and any other genuinely velocity-derived facing need.
    /// </summary>
    public static Facing ResolveHorizontalFacing(double velocityX) =>
        velocityX < 0 ? Facing.Left : velocityX > 0 ? Facing.Right : Facing.Idle;

    /// <summary>
    /// Resolves a left/right <see cref="Facing"/> from this body's own <see cref="MoveIntentX"/> -
    /// the shared rule used by every horizontally-facing body (<see cref="Player2D"/> while
    /// walking/crawling/hanging, and any <see cref="IPosedBody"/> moving body such as
    /// <see cref="DynamicHazard2D"/>) so this mapping is defined exactly once rather than
    /// re-implemented per body type. Deliberately intent-based rather than velocity-based - see
    /// <see cref="MoveIntentX"/>'s own doc comment for why.
    /// </summary>
    public Facing ResolveHorizontalFacing() => ResolveHorizontalFacing(MoveIntentX);

    /// <summary>
    /// The horizontal velocity of whichever solid this body currently rests on top of (see
    /// <see cref="Physics.ContactType.SurfaceBottom"/>), or 0 if not grounded or resting on
    /// stationary terrain. This is the reference frame a resting/patrolling/walking body's own
    /// *intent* (its target speed, or whether it is holding still) should be judged relative to -
    /// a body standing still with zero walk/patrol intent while carried along by a fast-moving
    /// platform has an absolute <see cref="Velocity"/>.X matching the platform's own speed, which
    /// would otherwise misreport as "walking"/"patrolling" in that direction (see
    /// <see cref="ResolveHorizontalFacing"/>) or fight the platform's carry as if it were an
    /// unwanted push (see <see cref="DynamicObject2D.UpdatePatrolDirection"/>). Picks the first
    /// grounded contact that is itself an <see cref="IPhysicsBody"/> - a static one (e.g.
    /// <see cref="KinematicObject2D"/>) reports its prescribed velocity, a finite-mass one its
    /// actual movement (<see cref="ReferenceVelocityX"/>); ordinary stationary terrain has none, so this falls back
    /// to 0 exactly as it would without a moving platform involved at all. A support's
    /// <see cref="ConveyorVelocity"/> (a conveyor belt) is added on top, the same way
    /// <see cref="GetCarryVelocity"/> does for gripped climbables/hangables.
    /// </summary>
    public double GetSurfaceVelocityX()
    {
        foreach (var solid in GetContactingBodies(Physics.ContactType.SurfaceBottom))
        {
            if (solid is IPhysicsBody)
            {
                // Static solids (kinematic platforms) prescribe their motion, so Velocity is exact.
                // Finite-mass supports have Velocity altered by contact friction with this rider,
                // so their actual displacement over the last step is the real carry speed.
                return solid.IsImmovable ? solid.GetCarryVelocity().X : solid.ReferenceVelocityX;
            }

            if (solid.ConveyorVelocity.X != 0.0)
            {
                return solid.ConveyorVelocity.X;
            }
        }

        return 0.0;
    }

    /// <summary>
    /// Resolves an up/down <see cref="Facing"/> from a vertical velocity - the vertical
    /// counterpart to <see cref="ResolveHorizontalFacing"/>, used by any body whose pose faces
    /// along the Y axis instead of X (e.g. the player's "Climb" pose, whose idle-vs-arm-over-arm
    /// distinction is a movement direction read from velocity, not a sideways-facing one).
    /// </summary>
    public static Facing ResolveVerticalFacing(double velocityY) =>
        velocityY < 0 ? Facing.Up : velocityY > 0 ? Facing.Down : Facing.Idle;

    /// <summary>
    /// Resolves an up/down <see cref="Facing"/> from this body's own <see cref="MoveIntentY"/> -
    /// the vertical counterpart to <see cref="ResolveHorizontalFacing()"/>, used by
    /// <see cref="Player2D"/> while climbing so its idle-vs-arm-over-arm pose reflects actual
    /// up/down key intent rather than the climb motor's asymptotically-never-quite-zero
    /// <see cref="IPhysicsBody.Velocity"/>.Y (see <see cref="MoveIntentY"/>'s own doc comment).
    /// </summary>
    public Facing ResolveVerticalFacing() => ResolveVerticalFacing(MoveIntentY);

    /// <summary>
    /// Applies a specific frame (with optional tiling) to this body, updating Frame, Size, and
    /// collision rectangles. Used by both SetFrame (at spawn) and AdvanceAnimation (each frame
    /// advance during playback). A sleeping body whose collision shape changes is woken, since its
    /// kept contacts no longer describe how it rests.
    /// </summary>
    private void ApplyFrame(SpriteFrame sourceFrame)
    {
        Frame = SpriteFrameTiler.Tile(sourceFrame, Clip.TileAxis, _span);
        CollisionFrame = GetCollisionFrame(Frame);
        Size = new Vector2D(Math.Max(Frame.Width, CollisionFrame.Width), Math.Max(Frame.Height, CollisionFrame.Height));
        var previousRects = _localCollisionRects;
        _localCollisionRects = CollisionShapeBuilder.DeriveRectangles(CollisionFrame.Chars, Sprite.EmptyChar);
        if (IsSleeping && !previousRects.SequenceEqual(_localCollisionRects))
        {
            Wake();
        }
    }

    /// <summary>Returns the frame used for collision; normally this is the displayed frame.</summary>
    protected virtual SpriteFrame GetCollisionFrame(SpriteFrame displayedFrame) => displayedFrame;

    /// <summary>
    /// This frame's resolved contacts, keyed by <see cref="Physics.ContactType"/> flag with the
    /// set of other bodies contacted for that flag (e.g. <see cref="Physics.ContactType.SurfaceBottom"/>
    /// maps to whichever solid(s) this body is currently resting on). Rebuilt from scratch every
    /// frame by <see cref="Physics.CollisionSystem"/> as contacts are resolved, and never carried
    /// forward as "still true until told otherwise" - except while this body sleeps, when its last
    /// contacts are deliberately kept (see <see cref="IsSleeping"/>). The only other edit is an explicit
    /// <see cref="RemoveContact"/> (e.g. a jump dropping its ground contact for the rest of the frame).
    /// See docs/Decisions.md for why contacts are recorded per side rather than inferred from
    /// overlap depth alone, and why <see cref="IPhysicsBody.IsGrounded"/> is derived from them.
    /// </summary>
    private readonly Dictionary<Physics.ContactType, List<Body2D>> _contacts = [];

    /// <summary>
    /// This step's impact speed per contact: the closing speed along the contact normal between
    /// this body and the
    /// contacted body, in cells/second, measured before the collision response. Keyed by side so a
    /// hard side impact can never be read back as a bottom (landing) impact. Cleared together with
    /// <see cref="_contacts"/>; see <see cref="GetContactImpactSpeed"/>.
    /// </summary>
    private readonly Dictionary<(Physics.ContactType Type, Body2D Other), double> _contactImpactSpeeds = [];

    /// <summary>The contact sides produced by the collision solver - grip contacts (climb/hang) are not physical surface contacts.</summary>
    private const Physics.ContactType SurfaceContacts =
        Physics.ContactType.SurfaceTop | Physics.ContactType.SurfaceBottom | Physics.ContactType.SurfaceLeft | Physics.ContactType.SurfaceRight;

    /// <summary>
    /// Whether this body's current-frame contacts include the given <paramref name="type"/> with
    /// any other body at all (an OR across every set flag if <paramref name="type"/> is a
    /// combination). The single source of truth other systems should query instead of reading a
    /// separately maintained flag - e.g. <see cref="IPhysicsBody.IsGrounded"/> is simply
    /// <c>HasContact(ContactType.SurfaceBottom)</c>.
    /// </summary>
    public bool HasContact(Physics.ContactType type)
    {
        foreach (var flag in EnumerateFlags(type))
        {
            if (_contacts.TryGetValue(flag, out var bodies) && bodies.Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The other bodies currently contacted on the given (single-flag) <paramref name="type"/> side.</summary>
    public IReadOnlyList<Body2D> GetContactingBodies(Physics.ContactType type) =>
        _contacts.TryGetValue(type, out var bodies) ? bodies : [];

    /// <summary>The first body contacted on the given (single-flag) <paramref name="type"/> side, or null if there is none.</summary>
    public Body2D? GetFirstContactingBody(Physics.ContactType type) =>
        GetContactingBodies(type) is [var first, ..] ? first : null;

    /// <summary>
    /// Removes a recorded contact for the given (single-flag) <paramref name="type"/> - either
    /// just with <paramref name="other"/>, or every body recorded for that flag if
    /// <paramref name="other"/> is null. Used sparingly, only when a system needs this frame's
    /// derived state (e.g. <see cref="IsGrounded"/>) to reflect a change immediately rather than
    /// waiting for the next frame's contact resolution - e.g. <see cref="Physics.PhysicsSystem"/>
    /// clearing a just-jumped player's <see cref="Physics.ContactType.SurfaceBottom"/> contact so
    /// its pose immediately shows airborne instead of grounded for the one frame before collision
    /// re-resolves. This is still just editing this frame's contact set, not reintroducing a
    /// separately mutable flag.
    /// </summary>
    public void RemoveContact(Physics.ContactType type, Body2D? other = null)
    {
        if (!_contacts.TryGetValue(type, out var bodies))
        {
            return;
        }

        if (other is null)
        {
            foreach (var body in bodies)
            {
                _contactImpactSpeeds.Remove((type, body));
            }

            bodies.Clear();
        }
        else
        {
            bodies.Remove(other);
            _contactImpactSpeeds.Remove((type, other));
        }
    }

    /// <summary>
    /// Records that <paramref name="other"/> is contacted for the given (single-flag)
    /// <paramref name="type"/> this frame, at the given closing <paramref name="impactSpeed"/>
    /// (see <see cref="GetContactImpactSpeed"/>). Called by <see cref="Physics.CollisionSystem"/> as
    /// contacts are resolved each frame - never by a body on itself.
    /// </summary>
    public void AddContact(Physics.ContactType type, Body2D other, double impactSpeed = 0.0)
    {
        if (impactSpeed > GetContactImpactSpeed(type, other))
        {
            _contactImpactSpeeds[(type, other)] = impactSpeed;
        }

        if (!_contacts.TryGetValue(type, out var bodies))
        {
            bodies = [];
            _contacts[type] = bodies;
        }

        if (!bodies.Contains(other))
        {
            bodies.Add(other);
        }
    }

    /// <summary>
    /// The highest speed (cells/second) at which this body and <paramref name="other"/> were
    /// closing in on each other along the contact normal when a contact on this body's
    /// <paramref name="type"/> side (a single flag) was resolved this frame - 0 for a resting or
    /// separating contact, or no such contact at all.
    /// </summary>
    public double GetContactImpactSpeed(Physics.ContactType type, Body2D other) =>
        _contactImpactSpeeds.GetValueOrDefault((type, other));

    /// <summary>
    /// Whether the collision solver resolved a physical surface contact (top, bottom, left or
    /// right) between this body and <paramref name="other"/> this frame. Climb/hang grip
    /// contacts do not count: gripping is not touching a surface.
    /// </summary>
    public bool HasSurfaceContactWith(Body2D other)
    {
        foreach (var flag in EnumerateFlags(SurfaceContacts))
        {
            if (_contacts.TryGetValue(flag, out var bodies) && bodies.Contains(other))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Clears every recorded contact, ready for this step's contacts to be resolved fresh.
    /// Called once per body at the start of <see cref="Physics.CollisionSystem.Resolve"/>,
    /// before any contact for the new frame is resolved/recorded. <paramref name="stepSeconds"/> is
    /// the length of the (sub)step just integrated, used to turn displacement into
    /// <see cref="ReferenceVelocityX"/> and friction velocity changes into distance.
    /// </summary>
    public void ClearContactsForNewStep(double stepSeconds)
    {
        // The lists are emptied and reused rather than reallocated every step.
        foreach (var bodies in _contacts.Values)
        {
            bodies.Clear();
        }
        _contactImpactSpeeds.Clear();

        // Measured from the position at the end of the previous collision resolution (see
        // MarkResolvedPosition), so it is this body's own motion over the physics step only -
        // positional pushes from collision corrections are not mistaken for movement.
        LastStepDisplacementX = _hasSnapshotPosition ? Position.X - _positionAtLastSnapshotX : 0.0;
        _lastStepSeconds = stepSeconds > 0 ? stepSeconds : PhysicsConstants.FixedPhysicsStepSeconds;
    }

    /// <summary>
    /// Records this body's position after the collision pass, as the starting point for measuring
    /// the next step's <see cref="LastStepDisplacementX"/>.
    /// </summary>
    public void MarkResolvedPosition()
    {
        _positionAtLastSnapshotX = Position.X;
        _hasSnapshotPosition = true;
    }

    private double _positionAtLastSnapshotX;
    private bool _hasSnapshotPosition;
    private double _lastStepSeconds = PhysicsConstants.FixedPhysicsStepSeconds;

    /// <summary>
    /// Horizontal distance this body travelled during this step's force integration that contact
    /// friction may still take back. Set by <see cref="Physics.PhysicsSystem"/> after integrating;
    /// friction removes velocity after the body has already moved, so without undoing the matching
    /// distance a body held by sufficient grip would still creep by one step's worth whenever it is
    /// pushed.
    /// </summary>
    public double FrictionUndoBudgetX { get; set; }

    /// <summary>
    /// Takes back the distance travelled with velocity that friction just removed
    /// (<paramref name="velocityChangeX"/>), limited to what was actually travelled this step.
    /// The taken-back distance also comes off <see cref="LastStepDisplacementX"/>, so a driven
    /// body held in place by friction (e.g. a stalled patroller) does not report movement it
    /// never kept to the bodies riding on it.
    /// </summary>
    public void UndoFrictionDisplacement(double velocityChangeX)
    {
        var correction = velocityChangeX * _lastStepSeconds;
        if (correction == 0 || Math.Sign(correction) == Math.Sign(FrictionUndoBudgetX))
        {
            return;
        }

        correction = Math.Sign(correction) * Math.Min(Math.Abs(correction), Math.Abs(FrictionUndoBudgetX));
        Position = new Vector2D(Position.X + correction, Position.Y);
        FrictionUndoBudgetX += correction;
        LastStepDisplacementX += correction;
    }

    /// <summary>How far this body moved horizontally under its own motion over the last physics step, excluding collision position corrections.</summary>
    public double LastStepDisplacementX { get; private set; }

    /// <summary>
    /// The horizontal speed other bodies in contact with this one should be judged against (for
    /// carry and surface friction): its actual movement over the last step, which - unlike a
    /// finite-mass body's <see cref="IPhysicsBody.Velocity"/> - is not cancelled by the contact
    /// response itself.
    /// </summary>
    public double ReferenceVelocityX => LastStepDisplacementX / _lastStepSeconds;

    /// <summary>
    /// Whether this body currently rests on something solid, be it a platform's top surface, the
    /// world's own floor, or the top of another moving body. Derived fresh from this frame's
    /// resolved contacts (<c>HasContact(ContactType.SurfaceBottom)</c>) rather than a stored,
    /// mutable flag - there is nothing to reset each frame and no risk of stale state from a
    /// missed reset/set ordering (see docs/Decisions.md). Any future hysteresis/game-feel exception (e.g. coyote-time jump
    /// forgiveness) must be its own separately named field - never reusing this property's name
    /// or storage.
    /// </summary>
    public bool IsGrounded => HasContact(Physics.ContactType.SurfaceBottom);

    /// <summary>
    /// Sideways acceleration (cells/second², signed) pulling this body off a ledge it overhangs:
    /// non-zero while its center of mass lies outside the span it stands on (see
    /// <see cref="Physics.TipSystem"/>). Set at the end of each collision pass and applied by
    /// <see cref="Physics.PhysicsSystem"/> on the next step.
    /// </summary>
    public double TipAccelerationX { get; set; }

    /// <summary>Whether this body is tipping off a ledge: its ground contact applies no friction and it never sleeps.</summary>
    public bool IsTipping => TipAccelerationX != 0.0;

    /// <summary>
    /// How far (cells) this body's center of mass may lie past the edge of what it stands on
    /// before it tips (see <see cref="Physics.TipSystem"/>). 0 by default: strict balance.
    /// </summary>
    public virtual double LedgeToleranceCells => 0.0;

    private static IEnumerable<Physics.ContactType> EnumerateFlags(Physics.ContactType type)
    {
        foreach (Physics.ContactType flag in Enum.GetValues<Physics.ContactType>())
        {
            if (flag != Physics.ContactType.None && type.HasFlag(flag))
            {
                yield return flag;
            }
        }
    }
}
