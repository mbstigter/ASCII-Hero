using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Constants;

namespace ASCII_Hero.Client.Game.World;

/// <summary>The player-controlled character, backed by the loaded "Player" sprite asset.</summary>
public class Player2D : Body2D, IPhysicsBody, IGravityAffected, IMediumAffected, ICollectorBody, IKillerBody, IClimberBody, IHangerBody, ISwimmerBody, IPosedBody, IMotorBody, IHurtableBody
{
    /// <summary>Wall push-off awaiting the next animation/sound update.</summary>
    internal bool WallJumpPending { get; set; }

    /// <inheritdoc/>
    public bool IsTouchingClimbable { get; set; }

    /// <inheritdoc/>
    public bool IsTouchingHangable { get; set; }

    /// <inheritdoc/>
    public bool IsClimbing { get; set; }

    /// <inheritdoc/>
    public bool IsHanging { get; set; }

    /// <summary>Derived, not stored: hanging while in the compact <see cref="Stance"/> ("Crawl").</summary>
    public bool IsClambering => IsHanging && Stance == "Crawl";

    /// <inheritdoc/>
    public bool IsSwimming { get; set; }

    /// <summary>
    /// The player's deliberately chosen stance: "Walk" (upright / stretched) or "Crawl" (compact -
    /// shown as Clamber while hanging). Stored state toggled by Up/Down in <see cref="Physics.PhysicsSystem"/>
    /// and forced back to "Walk" whenever airborne (crawling only exists on the ground, or as
    /// Clamber while hanging). Distinct from the pose, which is the displayed result: see
    /// <see cref="ResolvedPose"/> and <see cref="UpdatePose"/>, which combine the stance with the
    /// current situation (climbing, hanging, swimming, airborne). See docs/AssetFormat.md §2.6.
    /// </summary>
    public string Stance { get; set; } = "Walk";

    /// <summary>
    /// Optional clip name (on this instance's own <see cref="Body2D.Sprite"/>) to play as a
    /// cosmetic effect on an ordinary (non-fatal) hazard hit. Null (the default) means no effect.
    /// </summary>
    public string? HurtEffectClipName { get; set; }

    /// <summary>Optional sound played when the player is hurt but survives.</summary>
    public string? HurtSoundName { get; set; }

    /// <summary>Optional sound played when the player loses a life.</summary>
    public string? KillSoundName { get; set; }

    /// <summary>
    /// Optional clip name (on this instance's own <see cref="Body2D.Sprite"/>) to play as a
    /// cosmetic effect when a <see cref="CollectableType.Checkpoint"/> is reached. Null (the
    /// default) means no effect. Kept as its own separate slot rather than reusing
    /// <see cref="HurtEffectClipName"/> so the player can show different effects for
    /// different situations - see
    /// <see cref="Physics.CollisionSystem.ResolveHazardsAndCollectables"/>.
    /// </summary>
    public string? CheckpointReachedEffectClipName { get; set; }

    /// <summary>
    /// Optional clip name to play as a cosmetic effect when a <see cref="CollectableType.WorldEnd"/>
    /// is reached. Null (the default) means no effect.
    /// </summary>
    public string? WorldEndReachedEffectClipName { get; set; }

    /// <summary>
    /// Optional clip name to play as a cosmetic effect when the player loses a life (see
    /// <see cref="PendingTransition.Death"/>). Null (the default) means no effect.
    /// </summary>
    public string? DiedEffectClipName { get; set; }

    /// <summary>
    /// Optional clip name to play as a cosmetic effect when a healing item restores health.
    /// Null (the default) means no effect.
    /// </summary>
    public string? HealedEffectClipName { get; set; }

    /// <summary>Optional effect clip played when the player earns an extra life.</summary>
    public string? ExtraLifeEffectClipName { get; set; }

    /// <summary>Optional sound played when the player earns an extra life.</summary>
    public string? ExtraLifeSoundName { get; set; }

    /// <summary>
    /// Optional clip name to play as a cosmetic effect when the player steps into a <see cref="Portal2D"/>,
    /// before the move to the target world. Null (the default) means no effect and no delay.
    /// </summary>
    public string? PortalEnteredEffectClipName { get; set; }

    /// <summary>Optional sound name played when the player steps into a portal.</summary>
    public string? PortalEnteredSoundName { get; set; }

    /// <summary>
    /// Optional clip name to play as a cosmetic effect when the player arrives in a world through a
    /// portal. Null (the default) means no effect and no wait.
    /// </summary>
    public string? PortalArrivedEffectClipName { get; set; }

    /// <summary>Optional sound name played when the player arrives in a world through a portal.</summary>
    public string? PortalArrivedSoundName { get; set; }

    /// <summary>
    /// The mass-scaled force this frame's sustained locomotion input contributes - computed each
    /// frame by <see cref="Physics.PhysicsSystem.Step"/> as a simple proportional "motor" force
    /// converging <see cref="Velocity"/> toward a target walk/crawl/climb/hang/swim velocity, summed
    /// into the net force alongside gravity by <see cref="Physics.PhysicsSystem.StepMovingBodyWithForces"/> -
    /// mirrors how <see cref="IPatrolBody.PatrolForce"/> contributes for a patrolling body.
    /// Horizontal-only while on the ground (Walk/Crawl); also carries a vertical component while
    /// <see cref="IsClimbing"/> (driving up/down movement), <see cref="IsHanging"/> (holding
    /// position against gravity, carried by the grip) or <see cref="IsSwimming"/> with Up/Down held
    /// (depth control) - all sustained, ongoing
    /// locomotion for as long as they're engaged, exactly like walking, so they share this same
    /// continuous force model rather than a direct velocity assignment. Jump-offs instead use
    /// instantaneous impulses; letting go without a jump applies no impulse.
    /// </summary>
    public Vector2D MotorForce { get; set; }

    /// <summary>
    /// True while <see cref="MotorForce"/> pushes horizontally against the ground (walking or
    /// crawling): that force is then the foot friction itself - traction-limited, with a reaction
    /// on the support - so contact friction must not be applied to the same ground contact again.
    /// </summary>
    public bool IsDrivingOnGround => IsGrounded && UsesFeetLocomotion;

    /// <summary>The player keeps its footing a little further past an edge than strict balance allows.</summary>
    public override double LedgeToleranceCells => GameDefaults.PlayerLedgeToleranceCells;

    /// <summary>
    /// True when the player moves by pushing with the feet (walking/crawling), i.e. not climbing,
    /// hanging or swimming. Unlike <see cref="IsDrivingOnGround"/> this does not depend on this
    /// frame's contacts, so the collision pass can use it while those contacts are still being
    /// rebuilt.
    /// </summary>
    public bool UsesFeetLocomotion => !IsClimbing && !IsHanging && !IsSwimming;

    /// <summary>
    /// "Muscle power" - the mass-scaled force gain applied to converge <see cref="Velocity"/>
    /// toward the current target walk/crawl/climb/hang/swim velocity (see
    /// <see cref="Physics.PhysicsSystem.UpdateMotorForce"/>). Defaults to
    /// <see cref="GameDefaults.MotorForceMultiplier"/>, but a placement may
    /// override it via the <c>MotorForceMultiplier</c> ini key (see <see cref="World2D.LoadAsync"/>) -
    /// same name/role as <see cref="DynamicObject2D.PatrolForceMultiplierX"/>/<see cref="DynamicObject2D.PatrolForceMultiplierY"/> for a patrolling object,
    /// since both represent the exact same "muscle power toward a target speed" concept. One
    /// single gain covers every sustained pose (Walk, Crawl, Climb, Hang, Swim) - they are all the same
    /// kind of ongoing, motor-driven locomotion, just converging toward a different target
    /// velocity depending on the current pose/state (see <see cref="Physics.PhysicsSystem.Step"/>).
    /// </summary>
    public double MotorForceMultiplier { get; set; } = GameDefaults.MotorForceMultiplier;


    /// <summary>
    /// Target ground speed (in world cells/second) while standing/walking (<see cref="Stance"/> ==
    /// "Walk"). Defaults to <see cref="GameDefaults.WalkSpeed"/>, but a placement
    /// may override it via the <c>WalkSpeed</c> ini key (see <see cref="World2D.LoadAsync"/>).
    /// </summary>
    public double WalkSpeed { get; set; } = GameDefaults.WalkSpeed;

    /// <summary>
    /// Target ground speed (in world cells/second) while crouched/crawling (<see cref="Stance"/> ==
    /// "Crawl"). Defaults to <see cref="GameDefaults.CrawlSpeed"/>, but a placement
    /// may override it via the <c>CrawlSpeed</c> ini key (see <see cref="World2D.LoadAsync"/>).
    /// </summary>
    public double CrawlSpeed { get; set; } = GameDefaults.CrawlSpeed;

    /// <summary>
    /// Current score: +1 per <see cref="CollectableType.Diamond"/>, +5 per <see cref="CollectableType.Ring"/>
    /// (see <see cref="Physics.CollisionSystem.ResolveHazardsAndCollectables"/>).
    /// </summary>
    public int Score { get; set; }

    /// <summary>
    /// The gear slots the player carries, in <c>Global/Settings.ini</c> <c>[Gear]</c> order - always
    /// all of them, empty until something is picked up (see <see cref="Gear2D"/>); keys are carried
    /// here too, in the <see cref="Key2D.GearName"/> slot. Kept across respawns.
    /// </summary>
    public List<Gear2D> Gear { get; } = [];

    /// <summary>The <see cref="Gear"/> slot named <paramref name="name"/> (case-insensitive), or null when it isn't listed.</summary>
    public Gear2D? FindGear(string name) =>
        Gear.Find(gear => string.Equals(gear.Name, name, StringComparison.OrdinalIgnoreCase));

    private Gear2D? _selectedGear;

    /// <summary>The selected equipment item, if it is compatible with the current movement.</summary>
    public Body2D? EquippedItem
    {
        get
        {
            if (SelectedGear is not { } gear || !gear.TryPeek(out var item) || item.Sprite?.Equipment is not { } equipment)
            {
                return null;
            }
            return CanEquip(equipment) ? item : null;
        }
    }

    public EquipmentDefinition? Equipment => EquippedItem?.Sprite.Equipment;

    /// <summary>Transient held-thrust state; toggleable lights retain their state on the item instead.</summary>
    public bool IsEquipmentActive { get; set; }

    /// <summary>Whether the attached equipment is drawn in front of the player for the current pose.</summary>
    public bool IsEquipmentInFront { get; private set; }

    /// <summary>
    /// Positions the selected equipment at the player's top-left corner. Facing-specific clip art
    /// includes any blank cells needed to place its visible glyphs; those cells are visual only.
    /// </summary>
    public Body2D? UpdateAttachedEquipment()
    {
        if (EquippedItem is not { } item || item.Sprite.Equipment is not { } equipment)
        {
            IsEquipmentInFront = false;
            return null;
        }

        var isEmpty = item is Collectable2D { Resource.Remaining: <= 0 };
        var clipName = equipment.GetCarriedClipName(
            ResolvedFacing,
            item is Collectable2D { Sprite.LightSource: not null } light ? light.IsLightOn : IsEquipmentActive,
            isEmpty ? item.Sprite.Resource?.EmptyClip : null);
        item.SetClip(clipName);
        item.Position = Position;
        IsEquipmentInFront = equipment.IsDrawnInFront(ResolvedPose);
        return item;
    }

    /// <summary>Optional placement-specific movement allow-list; equipment may restrict it further.</summary>
    public IReadOnlySet<string>? AllowedMovement { get; set; }

    public bool AllowsMovement(string movement) =>
        (AllowedMovement?.Contains(movement) ?? true) && (Equipment?.AllowedMovement.Contains(movement) ?? true);

    private bool CanEquip(EquipmentDefinition equipment)
    {
        var movement = IsClimbing ? "Climb" : IsHanging ? (IsClambering ? "Clamber" : "Hang")
            : IsSwimming ? "Swim" : IsGrounded ? Stance : null;
        return movement is null || equipment.AllowedMovement.Contains(movement);
    }

    public bool TrySelectGear(Gear2D gear)
    {
        if (!Gear.Contains(gear))
        {
            throw new ArgumentException("The selected gear must be one of the player's own gear slots.", nameof(gear));
        }
        if (gear.TryPeek(out var item) && item.Sprite?.Equipment is { } equipment && !CanEquip(equipment))
        {
            return false;
        }
        SelectedGear = gear;
        IsEquipmentActive = false;
        if (Sprite is not null)
        {
            UpdatePose();
        }
        return true;
    }

    /// <summary>
    /// The gear slot the action key uses (throwing, operating a gate with a key, healing, toggling
    /// a light or firing thrust equipment), shown in the HUD's gear box: the one picked in the gear ring or, until one is
    /// picked, the first slot; null only without any <see cref="Gear"/>. It stays selected when it
    /// runs empty. Kept across respawns.
    /// </summary>
    public Gear2D? SelectedGear
    {
        get => _selectedGear ?? Gear.FirstOrDefault();
        set
        {
            if (value is not null && !Gear.Contains(value))
            {
                throw new ArgumentException("The selected gear must be one of the player's own gear slots.", nameof(value));
            }

            if (!ReferenceEquals(SelectedGear, value ?? Gear.FirstOrDefault()))
            {
                if (SelectedGear?.TryPeek(out var previous) == true && previous is Collectable2D { Sprite.LightSource: not null } light)
                {
                    light.SetLightOn(false);
                }
                IsEquipmentActive = false;
            }
            _selectedGear = value;
        }
    }

    /// <summary>
    /// The horizontal direction the player last moved or faced: -1 (left) or +1 (right). Throws go this
    /// way, also while standing still facing the screen.
    /// </summary>
    public double LastFacingX { get; private set; } = 1.0;

    /// <inheritdoc />
    public double StompDamage { get; set; } = GameDefaults.DefaultStompDamage;

    /// <summary>
    /// Health of the current life, from 0 to <see cref="GameDefaults.PlayerFullHealth"/> (shown as
    /// the HUD bar). Each hazard hit removes that hazard's <see cref="IHazardBody.Damage"/> (see
    /// <see cref="Physics.CollisionSystem.ResolveHazardsAndCollectables"/>). Reaching 0 costs one
    /// <see cref="Lives"/> and starts a <see cref="PendingTransition.Death"/>; the respawn that follows
    /// (see <see cref="World2D.Respawn"/>) refills the bar.
    /// </summary>
    public double Health { get; set; } = GameDefaults.PlayerFullHealth;

    /// <summary>
    /// Health removed by a hard landing - one whose closing speed with the surface landed on
    /// reaches <see cref="FallDamageImpactSpeed"/> (see <see cref="Physics.CollisionSystem"/>).
    /// Defaults to <see cref="GameDefaults.DefaultFallDamage"/>; the <c>FallDamage</c> ini key overrides it.
    /// </summary>
    public double FallDamage { get; set; } = GameDefaults.DefaultFallDamage;

    /// <summary>
    /// Minimum landing speed (cells/second) that causes <see cref="FallDamage"/>. Defaults to
    /// <see cref="GameDefaults.DefaultFallDamageImpactSpeed"/> (a 10-cell drop at default gravity);
    /// the <c>FallDamageImpactSpeed</c> ini key overrides it.
    /// </summary>
    public double FallDamageImpactSpeed { get; set; } = GameDefaults.DefaultFallDamageImpactSpeed;

    /// <summary>
    /// The safe window after surviving a hazard hit or hard landing, configured by the player's
    /// <c>RecoverySeconds</c> placement key.
    /// </summary>
    public HitRecovery Recovery { get; } = new(GameDefaults.DefaultPlayerRecoverySeconds);

    public double InvincibilityRemainingSeconds { get; private set; }
    public double InvincibilityElapsedSeconds { get; private set; }
    public double SpeedBoostRemainingSeconds { get; private set; }
    public double SpeedBoostElapsedSeconds { get; private set; }
    public double HighJumpRemainingSeconds { get; private set; }
    public double HighJumpElapsedSeconds { get; private set; }
    public bool IsInvincible => InvincibilityRemainingSeconds > 0;
    public double MovementSpeedMultiplier => SpeedBoostRemainingSeconds > 0 ? GameDefaults.SpeedBoostMultiplier : 1.0;
    public double JumpSpeedMultiplier => HighJumpRemainingSeconds > 0 ? GameDefaults.HighJumpMultiplier : 1.0;

    public void StartInvincibility(double durationSeconds)
    {
        InvincibilityRemainingSeconds = durationSeconds;
        InvincibilityElapsedSeconds = 0;
    }

    public void StartSpeedBoost(double durationSeconds)
    {
        SpeedBoostRemainingSeconds = durationSeconds;
        SpeedBoostElapsedSeconds = 0;
    }

    public void StartHighJump(double durationSeconds)
    {
        HighJumpRemainingSeconds = durationSeconds;
        HighJumpElapsedSeconds = 0;
    }

    public void TickPowerUps(double deltaSeconds)
    {
        if (IsInvincible)
        {
            InvincibilityElapsedSeconds += Math.Min(deltaSeconds, InvincibilityRemainingSeconds);
            InvincibilityRemainingSeconds = Math.Max(0, InvincibilityRemainingSeconds - deltaSeconds);
        }
        if (SpeedBoostRemainingSeconds > 0)
        {
            SpeedBoostElapsedSeconds += Math.Min(deltaSeconds, SpeedBoostRemainingSeconds);
            SpeedBoostRemainingSeconds = Math.Max(0, SpeedBoostRemainingSeconds - deltaSeconds);
        }
        if (HighJumpRemainingSeconds > 0)
        {
            HighJumpElapsedSeconds += Math.Min(deltaSeconds, HighJumpRemainingSeconds);
            HighJumpRemainingSeconds = Math.Max(0, HighJumpRemainingSeconds - deltaSeconds);
        }
    }

    public void ClearPowerUps()
    {
        InvincibilityRemainingSeconds = 0;
        InvincibilityElapsedSeconds = 0;
        SpeedBoostRemainingSeconds = 0;
        SpeedBoostElapsedSeconds = 0;
        HighJumpRemainingSeconds = 0;
        HighJumpElapsedSeconds = 0;
    }

    /// <summary>Remaining lives (shown in the HUD). Lost when <see cref="Health"/> runs out, gained every <see cref="World2D.RingsPerLife"/> rings.</summary>
    public int Lives { get; set; } = GameDefaults.PlayerStartingLives;

    /// <summary>Rings collected towards the next extra life; resets to 0 when it reaches <see cref="World2D.RingsPerLife"/>. Kept across respawns.</summary>
    public int Rings { get; set; }

    /// <summary>
    /// Takes over progress carried through a portal: score, lives, rings, health, power-up timers,
    /// gear (keys included) and the selected gear. Position and body properties stay as they are.
    /// </summary>
    public void CarryOverFrom(Player2D other)
    {
        Score = other.Score;
        Lives = other.Lives;
        Rings = other.Rings;
        Health = other.Health;
        InvincibilityRemainingSeconds = other.InvincibilityRemainingSeconds;
        InvincibilityElapsedSeconds = other.InvincibilityElapsedSeconds;
        SpeedBoostRemainingSeconds = other.SpeedBoostRemainingSeconds;
        SpeedBoostElapsedSeconds = other.SpeedBoostElapsedSeconds;
        HighJumpRemainingSeconds = other.HighJumpRemainingSeconds;
        HighJumpElapsedSeconds = other.HighJumpElapsedSeconds;
        foreach (var gear in Gear)
        {
            if (other.FindGear(gear.Name) is { } otherGear)
            {
                gear.TakeOverFrom(otherGear);
            }
        }

        _selectedGear = other._selectedGear is { } otherSelected ? FindGear(otherSelected.Name) : null;
    }

    public Player2D()
    {
        MotionMode = MotionMode.Dynamic;
    }

    /// <summary>Every pose <see cref="UpdatePose"/> can resolve; a posed player sprite must declare all of them.</summary>
    public static readonly IReadOnlyList<string> RequiredPoses = ["Walk", "Crawl", "Jump", "Climb", "Hang", "Clamber", "Swim"];

    /// <summary>Assigns the loaded Player sprite asset and activates its default pose/idle facing.</summary>
    public void Spawn(SpriteAsset sprite)
    {
        if (sprite.Poses is not null)
        {
            var missingPoses = RequiredPoses.Where(pose => !sprite.Poses.ContainsKey(pose)).ToList();
            if (missingPoses.Count > 0)
            {
                throw new InvalidDataException($"Player sprite '{sprite.Name}' is missing required pose(s): {string.Join(", ", missingPoses)}.");
            }

            Stance = sprite.DefaultPose ?? "Walk";
            SetPose(sprite, Stance, Facing.Idle);
        }
        else
        {
            SetFrame(sprite, "walk_idle", sprite.GetClip("walk_idle").DefaultFrame);
        }
    }

    /// <summary>
    /// Resolves and applies the player's pose (see <see cref="IPosedBody"/>) from its current
    /// stance, climbing/hanging/swimming state and equipment - vertical facing (via
    /// <see cref="Body2D.ResolveVerticalFacing()"/>, reading <see cref="Body2D.MoveIntentY"/>)
    /// while climbing, since climbing has no horizontal facing at all; horizontal facing (via the
    /// shared <see cref="Body2D.ResolveHorizontalFacing()"/>) from <see cref="Body2D.MoveIntentX"/>
    /// for every other intent-driven pose - the same intent-based rule <see cref="DynamicHazard2D"/>
    /// uses (set from its own patrol-direction decision instead of raw key input), now that both
    /// bodies share one "facing follows intent, not velocity" mechanism. Swimming and flying with
    /// thrust equipment's airborne artwork are the deliberate exceptions - see the facing
    /// resolution below and <see cref="ResolveDriftFacing"/>.
    /// </summary>
    public void UpdatePose()
    {
        // "Jump" is a visual-only pose, not a distinct named pose the player can be toggled
        // into/out of like Crawl - it's simply what's shown while airborne. Mid-air the stance is
        // always Walk anyway (crawling off a ledge stands the player up the moment they leave the
        // ground - see PhysicsSystem.ReleaseAirborneCrawl), so only the resolved pose swaps to the
        // Jump pose's clips while not grounded. Climbing/
        // hanging/swimming take priority over both: they're their own dedicated poses ("Climb",
        // "Hang"/"Clamber" depending on IsClambering, and "Swim"), shown regardless of IsGrounded.
        if (!IsClimbing)
        {
            _gripClimbStyle = null;
        }

        var resolvedPose = IsClimbing ? ResolveClimbPose()
            : IsHanging ? (IsClambering ? "Clamber" : "Hang")
            : IsSwimming ? "Swim"
            : !IsGrounded ? "Jump"
            : Stance;
        // Facing is resolved from the player's own raw move input intent (see MoveIntentX),
        // never from Velocity.X, for every pose except Swim (and an equipment-replaced airborne pose,
        // see below) - velocity is influenced by whatever
        // the player is standing/riding on (a moving platform's carry, or leftover momentum for a
        // frame or two after leaving one), none of which reflects the player's own facing intent.
        // Swimming has no such platform-carry ambiguity and, unlike every other pose, is
        // deliberately requested by the user to read as "swimming left/right" for as long as
        // there's meaningful horizontal drift/momentum, even while only Up/Down is currently held
        // (e.g. still coasting sideways from an earlier stroke while now thrusting to surface) -
        // so it intentionally uses the actual horizontal Velocity.X (via ResolveDriftFacing, which
        // wraps the velocity-based ResolveHorizontalFacing(double) overload, otherwise only used for
        // climbing's vertical axis) rather than raw intent, falling back to vertical facing only
        // once horizontal speed decays below GameDefaults.HorizontalFacingVelocityDeadzone - i.e.
        // genuinely moving (near-)straight up/down with no material horizontal component at all.
        var facing = IsClimbing ? ResolveVerticalFacing()
            : IsSwimming ? ResolveDriftFacing(fallback: ResolveVerticalFacing())
            : ResolveHorizontalFacing();
        if (MoveIntentX != 0)
        {
            LastFacingX = Math.Sign(MoveIntentX);
        }

        var equipment = Equipment;
        var hasReplacement = equipment?.PoseReplacements.TryGetValue(resolvedPose, out _) == true;
        var artworkFamily = equipment?.PlayerArtwork;
        if (MoveIntentX == 0 && EquippedItem?.Sprite.Thrust is not null
            && (hasReplacement || (resolvedPose == "Jump" && artworkFamily is not null && Sprite.HasPlayerArtwork(artworkFamily, resolvedPose))))
        {
            facing = ResolveDriftFacing(fallback: Facing.Idle);
        }
        if (hasReplacement)
        {
            resolvedPose = equipment!.PoseReplacements[resolvedPose];
            SetPose(Sprite, resolvedPose, facing);
        }
        else if (Sprite.Poses is not null)
        {
            var clipName = Sprite.GetPlayerClipName(resolvedPose, facing, artworkFamily);
            if (!string.Equals(Clip.Name, clipName, StringComparison.OrdinalIgnoreCase))
            {
                var clip = Sprite.GetClip(clipName);
                SetFrame(Sprite, clipName, Math.Min(clip.DefaultFrame, clip.Frames.Count - 1));
            }
        }
        ResolvedPose = resolvedPose;
        ResolvedFacing = facing;
    }

    /// <summary>
    /// Left or right by the actual horizontal <see cref="Body2D.Velocity"/> (shared by swimming and
    /// jetpack flight, which have no platform carry to mislead it), or <paramref name="fallback"/>
    /// once the speed is inside <see cref="GameDefaults.HorizontalFacingVelocityDeadzone"/>.
    /// </summary>
    private Facing ResolveDriftFacing(Facing fallback) =>
        Math.Abs(Velocity.X) > GameDefaults.HorizontalFacingVelocityDeadzone
            ? ResolveHorizontalFacing(Velocity.X)
            : fallback;

    /// <summary>Style of the climbable grabbed when the current climb began; kept so crossing another style mid-climb doesn't switch pose.</summary>
    private ClimbStyle? _gripClimbStyle;

    /// <summary>"Climb" or, for a <see cref="ClimbStyle.Shimmy"/> surface, "Shimmy" (falling back to "Climb" if the sprite declares no Shimmy pose).</summary>
    private string ResolveClimbPose()
    {
        _gripClimbStyle ??= GetFirstContactingBody(Physics.ContactType.Climbable)?.ClimbStyle;
        return _gripClimbStyle == ClimbStyle.Shimmy && Sprite.Poses?.ContainsKey("Shimmy") == true ? "Shimmy" : "Climb";
    }

    /// <summary>
    /// The pose selected by <see cref="UpdatePose"/> from movement state and equipment, as opposed
    /// to <see cref="Stance"/>, which holds "Walk" or "Crawl". Used to select the sprite clip,
    /// collision shape, carried equipment facing and movement sound.
    /// </summary>
    public string ResolvedPose { get; private set; } = "Walk";

    /// <summary>The facing <see cref="UpdatePose"/> resolved for the current pose; left, right, up, down or idle.</summary>
    public Facing ResolvedFacing { get; private set; } = Facing.Idle;

    /// <summary>
    /// What the player's limbs push against: the climbable/hangable it grips (including that
    /// surface's own running speed, see <see cref="Body2D.GetCarryVelocity"/>) while climbing or
    /// hanging, the water's flow while swimming, otherwise the ground or medium as for any body.
    /// </summary>
    protected override Vector2D GetLocomotionReferenceVelocity()
    {
        var grip = IsClimbing ? GetFirstContactingBody(Physics.ContactType.Climbable)
            : IsHanging ? GetFirstContactingBody(Physics.ContactType.Hangable)
            : null;
        return grip?.GetCarryVelocity()
            ?? (IsSwimming ? CurrentFlow : base.GetLocomotionReferenceVelocity());
    }

}
