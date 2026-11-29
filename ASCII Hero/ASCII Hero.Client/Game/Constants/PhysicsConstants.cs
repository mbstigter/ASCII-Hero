namespace ASCII_Hero.Client.Game.Constants;

/// <summary>
/// Centralized engine-level physics and simulation tuning, as opposed to
/// <see cref="GameDefaults"/>'s gameplay-facing tuning.
/// </summary>
public static class PhysicsConstants
{
    // --- Time stepping ---

    /// <summary>
    /// The fixed duration of each simulation step before optional subdivision into substeps (each
    /// runs <see cref="Physics.PhysicsSystem.Step"/> and <see cref="Physics.CollisionSystem.Resolve"/>).
    /// See <see cref="GameLoop.OnPlayingFrameAsync"/>, which accumulates each real animation frame's
    /// reported <c>deltaSeconds</c> and drains that accumulator in however many whole steps of
    /// exactly this size are currently available, carrying any leftover remainder forward to next
    /// frame's accumulator rather than folding it into an odd-sized partial step (the standard
    /// "fix your timestep" pattern). Force integration (see
    /// <see cref="Physics.PhysicsSystem.StepMovingBodyWithForces"/>) scales velocity and position
    /// directly by <c>deltaSeconds</c>, and collision detection (see
    /// <see cref="Physics.CollisionSystem"/>) is purely discrete (no continuous/swept detection) -
    /// both an unusually large step (e.g. after a real frame hitch - GC pause, a slow JS interop
    /// round-trip, a dropped/re-entrant frame, see <c>GameLoop._isProcessingFrame</c> - which
    /// could move a body far enough in one step to jitter erratically or tunnel straight through
    /// a wall) and an inconsistent step size varying frame to frame with ordinary frame-rate
    /// jitter (which, even well short of any tunneling risk, was enough on its own to visibly
    /// flicker a body's pose right at a grounded/airborne boundary, since the exact instant
    /// contact is gained/lost - and how far ahead of that instant the query lands - shifts based
    /// on the immediately preceding step's size) are avoided by the fixed-step accumulator,
    /// regardless of how the frame rate happens to fluctuate.
    /// Fast bodies are additionally substepped (see <see cref="MaxStepTravelCells"/>) to reduce
    /// tunneling risk. Not overridable via any ini file.
    /// </summary>
    public const double FixedPhysicsStepSeconds = 1.0 / 60.0;

    /// <summary>
    /// Target maximum estimated travel (in cells) per physics substep. Collision detection is
    /// discrete, so a body moving more than about half of a one-cell wall in one step can tunnel.
    /// The estimate uses current velocity and one step of gravity, and the number of substeps is
    /// capped by <see cref="MaxSubsteps"/>; neither this limit nor tunnel prevention is guaranteed.
    /// See <c>GameLoop.CountSubsteps</c>. Not overridable via any ini file.
    /// </summary>
    public const double MaxStepTravelCells = 0.4;

    /// <summary>
    /// Upper bound on substeps per fixed step (see <see cref="MaxStepTravelCells"/>), guarding
    /// against runaway cost. Not overridable via any ini file.
    /// </summary>
    public const int MaxSubsteps = 8;

    // --- World ---

    /// <summary>
    /// Default gravity acceleration, in world cells per second squared - see
    /// <see cref="World.World2D.Gravity"/>. Overridable via the <c>[Physics] Gravity</c> key in
    /// <c>Global/Settings.ini</c> (for every world) or in a world's own <c>settings.ini</c> (for
    /// that world only, taking precedence).
    /// </summary>
    public const double DefaultGravity = 40.0;

    /// <summary>Fallback hardness for an unspecified or non-positive material hardness; placements can override it.</summary>
    public const double DefaultMaterialHardness = 1.0;

    // --- Collision solver ---

    /// <summary>
    /// World-space size (in cells) of one broad-phase spatial-grid bucket - see
    /// <see cref="Physics.SpatialGrid{T}"/>. Not overridable via any ini file.
    /// </summary>
    public const double GridCellSize = 4.0;

    /// <summary>
    /// Number of times the solids-and-movers narrow phase re-detects and re-resolves every
    /// candidate contact each step, so simultaneous contacts (a corner formed by two solids, a
    /// body sandwiched between two others, a stack of movable objects with the player on top) converge
    /// instead of fighting - see the remarks in <see cref="Physics.CollisionSystem.Resolve"/>.
    /// Not overridable via any ini file.
    /// </summary>
    public const int SolverIterations = 8;

    /// <summary>
    /// Overlap depth (cells) a resting contact may keep without being pushed apart. Gravity sinks a
    /// resting body slightly into its support every step; correcting that fully each time keeps
    /// every resting contact "new" forever, so a stack never settles. A contact deeper than this
    /// is corrected back to half of it (hysteresis), so the next iteration finds nothing left to
    /// correct. The contact is still detected and recorded either way. Far below one rendered
    /// pixel at normal cell sizes. Not overridable via any ini file.
    /// </summary>
    public const double ContactSlopCells = 0.02;

    /// <summary>
    /// Smallest velocity change (cells/second) a contact response counts as progress when
    /// deciding whether another solver iteration is needed - see
    /// <see cref="Physics.CollisionSystem.Resolve"/>. Iterations stop early once a whole
    /// iteration changes no position and no velocity by more than this. Not overridable via any
    /// ini file.
    /// </summary>
    public const double SolverVelocityTolerance = 0.05;

    /// <summary>
    /// Speed (cells/second) at or below which a body may count as at rest for sleeping - see
    /// <see cref="Physics.SleepSystem"/>, which additionally requires the body not to have actually
    /// moved. Set just above what default gravity adds in one fixed step, like
    /// <see cref="RestingBounceSpeedThreshold"/>: a resting body's contacts cancel that gain every
    /// step, but the iterative solver can leave part of it behind. Not overridable via any ini file.
    /// </summary>
    public const double SleepVelocityThreshold = 1.0;

    /// <summary>
    /// How long (seconds) every body in a group of touching bodies must have been at rest before
    /// the whole group is put to sleep - see <see cref="Physics.SleepSystem"/>. Not overridable
    /// via any ini file.
    /// </summary>
    public const double TimeToSleepSeconds = 0.5;

    /// <summary>
    /// Impact speed (cells/second, along the contact normal) below which a collision is treated
    /// as fully inelastic (no bounce) regardless of restitution - see
    /// <see cref="Physics.CollisionSystem"/>'s <c>EffectiveRestitution</c>. Set just above the
    /// speed default gravity adds in one fixed step (40 * 1/60 = ~0.67), so a resting body settles
    /// instead of endlessly micro-bouncing on that per-step gain. Not overridable via any ini file.
    /// </summary>
    public const double RestingBounceSpeedThreshold = 1.0;

    // --- Balance ---

    /// <summary>Maximum vertical gap or overlap (cells) between a body's bottom and a recorded support's top for tipping calculations.</summary>
    public const double TipSupportToleranceCells = 0.1;

    // --- Climbing / hanging ---

    /// <summary>
    /// Speed (in cells/second), relative to the surface, above which a body is moving too fast to
    /// grip a climbable/hangable surface - it can't grab on and keeps falling/moving through, and
    /// an existing grip is lost. Not overridable via any ini file.
    /// </summary>
    public const double MaxGripSpeed = 24.0;

    /// <summary>Maximum distance below a hangable at which an existing grip can still reach it, in world cells.</summary>
    public const double HangGripReachCells = 1.0;

    /// <summary>
    /// Maximum clamping force per unit of body mass before surface friction is applied, in
    /// cells/second squared. Independent of gravity; 400 preserves the previous grip limit at
    /// the default gravity of 40. Shared by sustained climbing/hanging and grip jump impulses.
    /// </summary>
    public const double GripStrengthPerMass = 400.0;

    // --- Kinematic platforms ---

    /// <summary>
    /// Maximum acceleration (cells/second squared) of a patrolling kinematic platform - see
    /// <see cref="World.KinematicObject2D.Move"/>. A platform brakes smoothly to a stop at each
    /// end of its route and speeds up again from rest, instead of reversing velocity instantly,
    /// so riders feel a finite acceleration they can hold on to by ordinary friction. Not
    /// overridable via any ini file.
    /// </summary>
    public const double KinematicPlatformAcceleration = 20.0;

    // --- Swimming ---

    /// <summary>
    /// Minimum <see cref="Assets.Material.Density"/> for a body's <see cref="World.Body2D.CurrentMedium"/>
    /// to count as "swimmable" (see <see cref="Physics.PhysicsSystem.IsSwimmableMedium"/>) - set
    /// well above <c>Air</c>'s authored 0.0012 but at/below <c>Water</c>'s 1.0 (see
    /// <c>Global/MaterialLibrary.ini</c>), so ordinary air never engages swim while any
    /// water-like medium does. A medium clearing either this or
    /// <see cref="SwimMediumMinViscosity"/> qualifies - see that constant's own doc comment for
    /// why an "either" rule was chosen over requiring both. Not overridable via any ini file.
    /// </summary>
    public const double SwimMediumMinDensity = 0.5;

    /// <summary>
    /// Minimum <see cref="Assets.Material.Viscosity"/> for a body's <see cref="World.Body2D.CurrentMedium"/>
    /// to count as "swimmable" (see <see cref="Physics.PhysicsSystem.IsSwimmableMedium"/>) - set
    /// well above <c>Air</c>'s authored 0.02 but at/below <c>Water</c>'s 0.15 (see
    /// <c>Global/MaterialLibrary.ini</c>). Checked independently of <see cref="SwimMediumMinDensity"/>
    /// (a medium qualifies if it clears either threshold) so a hypothetical dense-but-thin fluid,
    /// or a thin-but-viscous one, still reads as swimmable rather than requiring an unrealistic
    /// combination of both properties at once. Not overridable via any ini file.
    /// </summary>
    public const double SwimMediumMinViscosity = 0.1;
}
