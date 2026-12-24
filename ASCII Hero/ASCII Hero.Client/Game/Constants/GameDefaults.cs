namespace ASCII_Hero.Client.Game.Constants;

/// <summary>
/// Centralized gameplay-facing tuning and defaults, grouped by function, as opposed to
/// <see cref="PhysicsConstants"/>'s low-level engine tuning. See each constant's documentation
/// for its override path, if any.
/// </summary>
public static class GameDefaults
{
    /// <summary>Default duration of a timed power-up pickup, in seconds.</summary>
    public const double PowerUpDurationSeconds = 8.0;

    /// <summary>Multiplier for sustained, player-controlled locomotion during a speed boost.</summary>
    public const double SpeedBoostMultiplier = 2.0;

    /// <summary>Launch-speed multiplier for approximately twice the jump height at constant gravity.</summary>
    public const double HighJumpMultiplier = 1.4;

    // --- Locomotion speeds (ground/climb/hang/clamber/swim), in world cells/second ---

    /// <summary>
    /// Default target ground speed while standing/walking - see <see cref="World.Player2D.WalkSpeed"/>.
    /// Overridable per-placement via the <c>WalkSpeed</c> ini key in a world's <c>objects.ini</c>.
    /// The walk animation needs no retuning when this changes: its clips are travel-driven
    /// (<c>CellsPerFrame</c> in <c>Player_settings.ini</c>), so they keep pace with the actual speed.
    /// </summary>
    public const double WalkSpeed = 12.0;

    /// <summary>
    /// Default target ground speed while crouched/crawling - see <see cref="World.Player2D.CrawlSpeed"/>.
    /// Overridable per-placement via the <c>CrawlSpeed</c> ini key in a world's <c>objects.ini</c>.
    /// The crawl animation is travel-driven (<c>CellsPerFrame</c>), so it needs no retuning.
    /// </summary>
    public const double CrawlSpeed = 6.0;

    /// <summary>
    /// Target horizontal speed while climbing - lets the player step off sideways onto an
    /// adjacent floor/climbable while climbing rather than only ever being able to leave via a jump
    /// (see <see cref="Physics.PhysicsSystem.Step"/>). Not overridable via any ini file.
    /// </summary>
    public const double ClimbHorizontalSpeed = 8.0;

    /// <summary>
    /// How strongly a climbing player with no Left/Right held drifts toward the horizontal centre
    /// of the climbable (cells/second of side speed per cell off-centre, capped at
    /// <see cref="ClimbHorizontalSpeed"/>) - a gentle pull rather than a hard snap, so climbing
    /// stays smooth and Left/Right can still step off sideways. Not overridable via any ini file.
    /// </summary>
    public const double ClimbCenteringRate = 6.0;

    /// <summary>
    /// Target vertical climb speed while climbing. Not overridable via any ini file.
    /// The climb animation is travel-driven (<c>CellsPerFrame</c>) along the vertical axis only, so
    /// it needs no retuning and ignores any simultaneous <see cref="ClimbHorizontalSpeed"/> side-step.
    /// </summary>
    public const double ClimbVerticalSpeed = 10.0;

    /// <summary>Target alignment speed per cell of vertical hand offset while hanging, in inverse seconds.</summary>
    public const double HangCenteringRate = 6.0;

    /// <summary>
    /// Target movement speed while hanging from a hangable - its own dedicated (slower) speed
    /// rather than reusing the ground Walk/Crawl speeds, since swinging/shimmying along a
    /// hangable surface is its own distinct kind of locomotion. Not overridable via any ini file.
    /// The hang animation is travel-driven (<c>CellsPerFrame</c>), so it needs no retuning.
    /// </summary>
    public const double HangSpeed = 8.0;

    /// <summary>
    /// Target movement speed while clambering - the crouched, arms-and-legs-gripping counterpart
    /// to <see cref="HangSpeed"/>'s fully-stretched hang (the "Crawl" to hang's "Walk", if you
    /// will) - slower still than <see cref="HangSpeed"/>. Not overridable via any ini file.
    /// The clamber animation is travel-driven (<c>CellsPerFrame</c>), so it needs no retuning.
    /// </summary>
    public const double ClamberSpeed = 4.0;

    /// <summary>
    /// Target horizontal swim speed while swimming left/right. Its own dedicated speed rather
    /// than reusing Walk/Crawl/Hang, since swimming is its own distinct kind of locomotion -
    /// slower than Walk but faster than Crawl, roughly comparable to Hang. Not overridable via
    /// any ini file. The swim animation is travel-driven (<c>CellsPerFrame</c>, relative to the
    /// water's flow), so it needs no retuning.
    /// </summary>
    public const double SwimHorizontalSpeed = 8.0;

    /// <summary>
    /// Target vertical swim speed (rising/sinking - depth control) while swimming up/down. Its
    /// own dedicated constant, distinct from <see cref="SwimHorizontalSpeed"/>, since vertical
    /// thrust against buoyancy/gravity is a different kind of effort than horizontal strokes. Not
    /// overridable via any ini file. The swim animation is travel-driven (<c>CellsPerFrame</c>,
    /// relative to the water's flow), so it needs no retuning.
    /// </summary>
    public const double SwimVerticalSpeed = 6.0;

    /// <summary>
    /// Deadzone (in world cells/second) below which <see cref="World.Player2D.UpdatePose"/>
    /// treats horizontal velocity as "not really moving sideways". Used by the poses whose facing
    /// follows velocity instead of input intent - swimming (falling back to vertical facing,
    /// swim_up/swim_down) and flying with a jetpack (falling back to the forward-facing idle clip) -
    /// see <see cref="World.Player2D.UpdatePose"/>'s own doc
    /// comment for why those facings are velocity-based (unlike every other pose's intent-based
    /// facing) and need a deadzone at all (raw velocity is a continuous float that's essentially
    /// never exactly zero, unlike the ordinary +1/0/-1 intent signal). Not overridable via any
    /// ini file.
    /// </summary>
    public const double HorizontalFacingVelocityDeadzone = 0.5;

    // --- Desired relative take-off speeds (cells/second) ---

    /// <summary>Upward take-off speed relative to solid ground.</summary>
    public const double GroundJumpSpeed = 22.0;

    /// <summary>Upward take-off speed relative to a climbable.</summary>
    public const double ClimbJumpSpeed = 16.0;

    /// <summary>Upward take-off speed relative to a hangable, in cells/second.</summary>
    public const double HangJumpSpeed = 14.0;

    /// <summary>Desired speed away from a wall during a push-off, in cells/second.</summary>
    public const double WallJumpHorizontalSpeed = 12.0;

    /// <summary>Desired upward speed relative to a wall during a push-off, in cells/second.</summary>
    public const double WallJumpVerticalSpeed = 14.0;

    /// <summary>Maximum horizontal gap (world cells) from a solid side for a wall jump.</summary>
    public const double WallJumpReachCells = 0.5;

    /// <summary>Maximum jump impulse in multiples of the impulse needed from rest against an immovable support.</summary>
    public const double JumpEffortMultiplier = 2.0;

    /// <summary>Effective duration of the grip force represented by an instantaneous grip jump impulse.</summary>
    public const double GripJumpDurationSeconds = 0.1;

    // --- Force multipliers ---

    /// <summary>
    /// Default magnitude of the mass-scaled "motor" force applied to converge the player's
    /// <see cref="World.Player2D.Velocity"/> toward the current target walk/crawl/climb/hang/swim
    /// velocity (see <see cref="Physics.PhysicsSystem.UpdateMotorForce"/>) - same name/role
    /// as <see cref="PatrolForceMultiplier"/> for a patrolling hazard, proportional to the
    /// remaining speed gap so the player accelerates promptly yet still settles at exactly the
    /// target speed rather than overshooting it every frame. On the ground the player's grip
    /// (combined friction x weight) usually caps the force first, so this mostly shapes the final
    /// approach to the target speed. Overridable per-placement via the
    /// <c>MotorForceMultiplier</c> ini key in a world's <c>objects.ini</c> - see
    /// <see cref="World.Player2D.MotorForceMultiplier"/>.
    /// </summary>
    public const double MotorForceMultiplier = 22.0;

    /// <summary>
    /// Fraction of the ordinary (grounded) horizontal walk-force strength applied while airborne -
    /// deliberately much weaker than the full ground motor so that horizontal velocity at the
    /// moment of jump-off (which may include a moving platform's own carried speed, per
    /// <see cref="World.Body2D.GetSurfaceVelocityX"/>) decays/steers gradually over the jump's arc
    /// instead of snapping to the absolute walk-speed target within a single frame. The full-
    /// strength ground motor exists to make grounded input feel immediately responsive; in the air
    /// there is no such "instantly responsive" expectation, and a real jumping body's horizontal
    /// momentum is governed far more by whatever speed it left the ground with than by mid-air
    /// steering input, so a soft, gradual air-control force is the more physically honest (and more
    /// forgiving-feeling) choice. Not overridable via any ini file.
    /// </summary>
    public const double AirControlMultiplier = 0.25;

    // --- Patrol (hazards / kinematic platforms) ---

    /// <summary>
    /// Default "muscle power" - the mass-scaled force gain applied to converge a patrolling
    /// body's horizontal velocity toward <see cref="PatrolCruiseSpeed"/> (see
    /// <see cref="World.DynamicObject2D.UpdatePatrolDirection"/>) - same name/role as
    /// <see cref="MotorForceMultiplier"/> for the player. Overridable per-placement via the
    /// <c>PatrolForceMultiplierX</c>/<c>PatrolForceMultiplierY</c> ini keys in a world's
    /// <c>objects.ini</c> (see <see cref="World.DynamicObject2D.PatrolForceMultiplierX"/> and
    /// <see cref="World.DynamicObject2D.PatrolForceMultiplierY"/>).
    /// </summary>
    public const double PatrolForceMultiplier = 33.0;

    /// <summary>
    /// Default patrol cruising speed (in world cells/second) - chosen to feel comparable to
    /// <see cref="CrawlSpeed"/>, a readable, deliberate pace rather than a full walking sprint.
    /// Overridable per-placement via the <c>PatrolCruiseSpeedX</c>/<c>PatrolCruiseSpeedY</c> ini
    /// keys in a world's <c>objects.ini</c> (see <see cref="World.DynamicObject2D.PatrolCruiseSpeedX"/>).
    /// </summary>
    public const double PatrolCruiseSpeed = 6.0;

    /// <summary>Default player detection distance in character widths for an attacking hazard.</summary>
    public const double DefaultAttackRange = 8.0;

    /// <summary>Default retreat distance as a multiple of the attack range.</summary>
    public const double DefaultRetreatRangeMultiplier = 1.25;

    /// <summary>
    /// How close (in world cells) a patrolling body's leading edge must get to a patrol bound
    /// before turning around, so it reverses just shy of the bound rather than oscillating exactly
    /// on it - shared by <see cref="World.DynamicHazard2D"/> and <see cref="World.KinematicObject2D"/>.
    /// Not overridable via any ini file.
    /// </summary>
    public const double PatrolTurnThreshold = 0.25;

    /// <summary>
    /// Default time (in seconds) a patrolling dynamic body keeps pushing against something in its
    /// way without making progress before it gives up and turns around early, short of its patrol
    /// bound (see <see cref="World.DynamicObject2D.PatrolBlockedTurnTime"/>). Long enough for a hazard
    /// to walk into the player and for a strong body to try shoving an obstacle aside first.
    /// Overridable per-placement via the <c>PatrolBlockedTurnTime</c> ini key.
    /// </summary>
    public const double DefaultPatrolBlockedTurnTime = 1.0;

    /// <summary>
    /// A patrolling dynamic body counts as making progress on an axis only while its speed in its
    /// heading direction (relative to the surface it stands on) is at least this fraction of that
    /// axis's cruise speed; below it, the blocked-turn timer runs (see
    /// <see cref="DefaultPatrolBlockedTurnTime"/>). Not overridable via any ini file.
    /// </summary>
    public const double PatrolBlockedSpeedFraction = 0.25;

    /// <summary>
    /// Default horizontal patrol force cap, in multiples of the body's weight: unlimited, since legs
    /// (or wings) can always push sideways. Overridable via the <c>PatrolMaxForceX</c> ini key.
    /// </summary>
    public const double DefaultPatrolMaxForceX = double.PositiveInfinity;

    /// <summary>
    /// Default vertical patrol force cap, in multiples of the body's weight: zero, i.e. no vertical
    /// thrust, so a walker simply falls and rests on the floor. A flier sets <c>PatrolMaxForceY</c>
    /// above 0 (1 can just hover, above 1 it can also climb).
    /// </summary>
    public const double DefaultPatrolMaxForceY = 0.0;

    /// <summary>
    /// Gain (cells/second of target speed per cell of offset) of the spring that pulls a patrolling
    /// body back to its spawn position on an axis with no explicit range (a zero-width range), capped
    /// at that axis's cruise speed. Not overridable via any ini file.
    /// </summary>
    public const double PatrolLevelSpringGain = 2.0;

    // --- Moving surfaces and media ---

    /// <summary>
    /// Default surface speed (in world cells/second) of a conveyor placement that sets a direction
    /// (explicitly via <c>ConveyorDirection</c> or inferred from its clip name) but no <c>ConveyorSpeed</c>.
    /// </summary>
    public const double DefaultConveyorSpeed = 3.0;

    /// <summary>
    /// Default medium speed (in world cells/second) of a <see cref="World.FlowZone2D"/> placement
    /// with no <c>FlowSpeed</c> key.
    /// </summary>
    public const double DefaultFlowSpeed = 12.0;

    // --- Camera ---

    /// <summary>
    /// How quickly the camera catches up once it starts scrolling (higher = snappier) - see
    /// <see cref="Rendering.Camera.FollowSpeed"/>. Not overridable via any ini file.
    /// </summary>
    public const double CameraFollowSpeed = 8.0;

    /// <summary>
    /// How close (in world cells) the camera's follow target's bounding box may get to the left or
    /// right edge of the current view before the camera starts scrolling to keep up with it - see
    /// <see cref="Rendering.Camera.HorizontalEdgeMarginCells"/>. Used when <c>Global/Settings.ini</c>
    /// <c>[Camera] HorizontalEdgeMargin</c> is not set.
    /// </summary>
    public const double CameraHorizontalEdgeMarginCells = 12.0;

    /// <summary>
    /// The top/bottom counterpart of <see cref="CameraHorizontalEdgeMarginCells"/> - see
    /// <see cref="Rendering.Camera.VerticalEdgeMarginCells"/>. Smaller, since the view is much less
    /// tall than wide. Used when <c>Global/Settings.ini</c> <c>[Camera] VerticalEdgeMargin</c> is not set.
    /// </summary>
    public const double CameraVerticalEdgeMarginCells = 6.0;

    /// <summary>
    /// Horizontal scroll speed of a world's parallax layer relative to the world when its
    /// <c>[Parallax] Speed</c> is not set - see <see cref="World.ParallaxLayer.Speed"/>.
    /// </summary>
    public const double ParallaxSpeed = 0.2;

    // --- Time of day (Global/Settings.ini [TimeOfDay], see World.TimeOfDaySchedule) ---

    /// <summary>Local hour at which dawn starts when <c>[TimeOfDay] DawnStart</c> is not set.</summary>
    public const int DawnStartHour = 6;

    /// <summary>Local hour at which day starts when <c>[TimeOfDay] DayStart</c> is not set.</summary>
    public const int DayStartHour = 8;

    /// <summary>Local hour at which dusk starts when <c>[TimeOfDay] DuskStart</c> is not set.</summary>
    public const int DuskStartHour = 18;

    /// <summary>Local hour at which night starts when <c>[TimeOfDay] NightStart</c> is not set; night lasts until dawn.</summary>
    public const int NightStartHour = 20;

    // --- Frame timing and transitions ---

    /// <summary>Maximum elapsed time advanced by one animation frame, in seconds, across all game modes.</summary>
    public const double MaxFrameDeltaSeconds = 0.1;

    /// <summary>Delay in seconds before a pending death or world-end transition is carried out.</summary>
    public const double PendingTransitionSeconds = 2.0;

    /// <summary>Delay in seconds for portal arrival and, when an entry effect exists, portal entry.</summary>
    public const double PortalTransitionSeconds = 0.6;

    /// <summary>Fallback lifetime in seconds when an effect clip has neither an explicit effect duration nor a frame duration.</summary>
    public const double EffectLifetimeSeconds = 0.5;

    // --- Health, lives and score ---

    /// <summary>Full <see cref="World.Player2D.Health"/> bar value; health runs from 0 to this.</summary>
    public const double PlayerFullHealth = 1.0;

    /// <summary>Default starting <see cref="World.Player2D.Lives"/> (a world's <c>[World] Lives</c> overrides it).</summary>
    public const int PlayerStartingLives = 3;

    /// <summary>Default number of rings that add one life (a world's <c>[World] RingsPerLife</c> overrides it).</summary>
    public const int DefaultRingsPerLife = 25;

    /// <summary>Default minimum score for a bronze completion medal.</summary>
    public const int DefaultBronzeScore = 10;

    /// <summary>Default minimum score for a silver completion medal.</summary>
    public const int DefaultSilverScore = 50;

    /// <summary>Default minimum score for a gold completion medal.</summary>
    public const int DefaultGoldScore = 100;

    /// <summary>Score added by picking up a diamond.</summary>
    public const int DiamondScore = 1;

    /// <summary>Score added by picking up a ring.</summary>
    public const int RingScore = 5;

    // --- Hazards, damage and recovery ---

    /// <summary>Default health a hazard hit removes.</summary>
    public const double DefaultHazardDamage = 1.0;

    /// <summary>
    /// Default minimum downward closing speed (cells/second) at which landing on a killable hazard
    /// kills it (see <see cref="World.IKillableBody.KillImpactSpeed"/>). Overridable per-placement
    /// via the <c>KillImpactSpeed</c> ini key. At default gravity a drop of about a third of a cell
    /// already reaches it, while walking or resting onto a hazard does not.
    /// </summary>
    public const double DefaultKillImpactSpeed = 5.0;

    /// <summary>
    /// Default length, in seconds, of the safe window after the player survives a hazard hit during
    /// which hazards cannot hurt it again (see <see cref="World.Player2D.Recovery"/>). Hard landings
    /// are not affected. Overridable via the player's <c>RecoverySeconds</c> ini key.
    /// </summary>
    public const double DefaultPlayerRecoverySeconds = 1.0;

    /// <summary>
    /// Default length, in seconds, of the safe window after a killable hazard survives a hit (see
    /// <see cref="World.IHurtableBody.Recovery"/>); shorter than the player's so a hazard can be
    /// hit in quick succession. Overridable per placement via the <c>RecoverySeconds</c> ini key.
    /// </summary>
    public const double DefaultHazardRecoverySeconds = 0.5;

    /// <summary>
    /// Full health of a killable hazard (see <see cref="World.IKillableBody.Health"/>), on the same
    /// 0-1 scale as the player's bar. Overridable per-placement via the <c>Health</c> ini key.
    /// </summary>
    public const double DefaultHazardHealth = 1.0;

    /// <summary>
    /// Default health a stomp (landing on a killable hazard hard enough) removes from that hazard
    /// (see <see cref="World.IKillerBody.StompDamage"/>): a full bar, so a stomp kills a hazard with
    /// default health in one go. Overridable via the player's <c>StompDamage</c> ini key.
    /// </summary>
    public const double DefaultStompDamage = 1.0;

    /// <summary>
    /// Upward speed (cells/second) the player bounces off with after stomping a hazard that
    /// survives the stomp, so it does not stay standing on it. Not overridable via any ini file.
    /// </summary>
    public const double StompBounceSpeed = 14.0;

    // --- Balance and tipping ---

    /// <summary>
    /// How far (cells) the player's center of mass may lie past the edge of what it stands on
    /// before it tips off (see <see cref="Physics.TipSystem"/>): one cell, so the player keeps its
    /// footing with about half of its outer foot on the edge. Other bodies use strict balance (0).
    /// </summary>
    public const double PlayerLedgeToleranceCells = 1.0;

    /// <summary>
    /// The smallest sideways pull of a tipping body, as a fraction of gravity (see
    /// <see cref="Physics.TipSystem"/>). The pull grows with how far the center of mass is past
    /// the edge, up to full gravity at half the body's width; this floor makes a body that only
    /// just overhangs still slide off promptly.
    /// </summary>
    public const double MinTipFraction = 0.2;

    // --- Throwables ---

    /// <summary>Default health a thrown object removes from a hazard it hits (the <c>Damage</c> ini key of a throwable).</summary>
    public const double DefaultThrowableDamage = 0.5;

    /// <summary>
    /// Default minimum impact speed (cells/second) at which a thrown object hurts a hazard (the
    /// <c>HitSpeed</c> ini key of a throwable); a slower touch, e.g. a rolling stop against it, does not.
    /// </summary>
    public const double DefaultThrowableHitSpeed = 5.0;

    /// <summary>Default launch speed (cells/second) of a throw, before the player's own velocity is added (the <c>ThrowSpeed</c> ini key).</summary>
    public const double DefaultThrowSpeed = 20.0;

    /// <summary>Default launch angle of a throw, in degrees above horizontal (the <c>ThrowAngle</c> ini key).</summary>
    public const double DefaultThrowAngleDegrees = 30.0;

    /// <summary>
    /// Speed (cells/second) below which a grounded thrown object counts as having come to rest: it
    /// can be picked up again, or is used up if it is single-use. Not overridable via any ini file.
    /// </summary>
    public const double ThrowableRestSpeed = 1.0;

    // --- Fall damage ---

    /// <summary>
    /// Default health a hard landing removes from the player (see
    /// <see cref="World.Player2D.FallDamage"/>). Overridable via the player's <c>FallDamage</c> ini key.
    /// </summary>
    public const double DefaultFallDamage = 0.2;

    /// <summary>
    /// The highest drop, in cells at <see cref="PhysicsConstants.DefaultGravity"/>, the player can
    /// land from without being hurt; it defines <see cref="DefaultFallDamageImpactSpeed"/>.
    /// </summary>
    public const double SafeFallHeightCells = 10.0;

    /// <summary>
    /// Default landing speed (cells/second) from which the player takes fall damage (see
    /// <see cref="World.Player2D.FallDamageImpactSpeed"/>): the speed reached by falling
    /// <see cref="SafeFallHeightCells"/> at default gravity (v = sqrt(2gh), about 28.3). It is a
    /// speed rather than a height, so in lower gravity the player can safely drop further, and
    /// water slowing a fall makes it safer. Landing from an ordinary ground jump
    /// (<see cref="GroundJumpSpeed"/>) stays below it. Overridable via the player's
    /// <c>FallDamageImpactSpeed</c> ini key.
    /// </summary>
    public static readonly double DefaultFallDamageImpactSpeed = Math.Sqrt(2 * PhysicsConstants.DefaultGravity * SafeFallHeightCells);
}
