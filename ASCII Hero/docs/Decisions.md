# ASCII Hero — Decisions

This document records current architecture and design decisions, organized by subsystem. It
explains the rationale behind those decisions; [Architecture.md](Architecture.md) sets out
architectural rules, and [Structure.md](Structure.md) describes the components and runtime flows.


## Physics & collision

- **Impact damage is opt-in for ordinary dynamic objects.** A fresh qualifying contact damages a
  killable hazard using the same health and recovery path as a thrown object; the object's minimum
  impact speed and damage are placement settings. Throwables retain their own in-flight lifecycle.
- **Every moving body, including the player, moves via a mass-scaled force accumulator**
  (`PhysicsSystem.StepMovingBodyWithForces`), not per-body-type direct velocity assignment. The
  player's locomotion "motor" force (`IMotorBody`/`UpdateMotorForce`) and a hazard's patrol force
  (`IPatrolBody`) both plug into the same accumulator as gravity. Climbing/ hanging are likewise
  continuous convergence forces; ground, climb, hang and wall push-offs are instantaneous impulses,
  a simplified short-duration approximation rather than sustained locomotion.
- **Push-offs share a bounded relative-speed impulse.** `ApplyPushOff` computes the impulse needed
  to reach the configured take-off speed relative to the support using both inverse masses, capped
  by player effort, and applies the exact opposite impulse to a movable support. It never brakes a
  player already moving faster away. Climb and hang push-offs are also limited by the shared
  grip-force model (combined friction times mass times `GripStrengthPerMass`) over
  `GripJumpDurationSeconds`; this is an effective duration, not a simulated limb stroke. Wall jumps
  require a fresh Jump press: a still-overlapping side contact takes priority, otherwise the nearest
  solid collision-rectangle side within `WallJumpReachCells` is eligible, even while moving away.
  This small spatial forgiveness approximates reach, without changing collision geometry or
  buffering input. Their upward impulse is capped by combined friction times the outward impulse. A
  vertical ground jump is normal to the floor, so it does not depend on friction. Ground retains
  held-Jump repeat; grip actions take priority over wall jumping. World edges are not contacts.
- **Collision response is a genuine impulse-based normal force plus real Coulomb friction**
  (`CollisionSystem.ResolveContact`/`ApplyCoulombFriction`), generalized so an immovable solid acts
  as an infinite-mass second body - rather than a flat "multiply by `1 - friction`" approximation.
- **`ResolveContact`'s along-normal velocity impulse (and its dependent friction response) only
  applies while the contacting pair is still actually approaching along the contact normal**
  (`normalRelativeSpeed < 0`)
  - never to a pair already separating or exactly grazing. Position correction (push-apart) is
    unconditional and always runs regardless, so a body launching away from a still-overlapping
    solid gets no extra kick.
- **A body's `Density`/`Friction`/`Restitution` are resolved from a named material**
  (`MaterialLibrary`, merging Global+World-local ini, mirroring `ColorPalette`), with per-placement
  overrides; `Mass` is always computed as `Density * width * height` of the spawn footprint, fixed
  for the body's lifetime (a pose change alters collision shape, never mass), and has no separate
  override - a creature needing a distinct mass should get its own dedicated material instead (every
  creature has one, named after it, rather than a shared generic material with per-placement
  density). A `Material`/`DefaultMaterial` name not defined in the library is a world load error,
  never a silent fallback. Two contacting bodies' friction combines as the geometric mean
  `sqrt(a*b)` (not capped at
  1) and restitution as a softness-weighted average (each side weighted by `1 / Hardness`, so the
     softer, more-deforming body dominates the bounce;
     `CollisionSystem.CombineFriction`/`CombineRestitution`). Impacts slower than
     `PhysicsConstants.RestingBounceSpeedThreshold` never bounce, so resting bodies settle instead
     of micro-bouncing.
- **The solids/movers narrow phase re-runs several times per step** (`SolverIterations = 8`) so
  simultaneous contacts (a corner, a body sandwiched between two others, a crate stack with the
  player on top) reconcile within one step instead of fighting each other. A final solids-only pass
  afterwards guarantees no body ends the step overlapping immovable terrain after a mover-vs-mover
  correction. Iterations stop early once one converges: no response moved a body out of an overlap
  deeper than the slop or changed a velocity by more than `SolverVelocityTolerance`.
- **Resting contacts keep a small allowed overlap (`ContactSlopCells`).** Overlap up to the slop is
  not pushed apart (the contact is still recorded); deeper overlap is corrected back to half the
  slop. Without this, gravity's per-step sink into a support was fully corrected every step, so
  stacks never settled and every solver iteration always ran.
- **Resting groups of bodies sleep (`SleepSystem`).** Contact slop alone cannot stop a stack's
  solver work: sequential impulses keep passing gravity's per-step gain up and down the stack in
  every iteration. Passive bodies (`Body2D.CanSleep`; never the player, a patrolling body or a
  kinematic one) are grouped into islands through surface contacts each step; an island sleeps only
  as a whole, once every member has stayed within the contact slop of where it came to rest, below
  `SleepVelocityThreshold`, for `TimeToSleepSeconds`, and none touches a moving platform or
  conveyor. Rest is judged by actual displacement, because the solver's residual velocity in a stack
  does not decay. A sleeping body is not integrated, keeps its last contacts (still grounded) and is
  skipped against solids and other sleepers. It wakes - together with its whole island - when an
  awake body or a moving solid overlaps it, a reaction force (walk, jump, grip) is applied to it, a
  body it touches is removed, or its own animation changes its collision shape. Any gate or switch
  state change wakes every sleeper: such changes are rare, and waking all is simpler and safer than
  finding exactly which bodies an opened gate or a switched flow affects.
- **Overhanging bodies tip off ledges (`TipSystem`).** Support depends on balance, not on any
  overlap, so a body cannot rest on a sliver of an edge. Bodies never rotate, so tipping is a
  sideways pull instead: grounded body whose center of mass (mean of its visible cells) lies outside
  the span it stands on (union of its bottom overlaps with everything below it, so bridging two
  supports is balanced) gets `Body2D.TipAccelerationX` toward the open side, scaled by how far past
  the edge (`GameDefaults.MinTipFraction` of gravity up to full gravity at half its width). While
  tipping its ground contact applies no friction, the player's motor drops to air control, and the
  body never sleeps. Center of mass rather than a fixed minimum overlap, so it fits every body size.
  The player alone gets `GameDefaults.PlayerLedgeToleranceCells` (via `Body2D.LedgeToleranceCells`)
  for platformer-style footing on an edge. Visible air between bodies whose glyph is smaller than
  its cell is separate (collision is per cell) and not addressed.
- **The narrow phase does not allocate per pair.** A pair whose Position/Size boxes don't overlap is
  rejected before any rectangle work; world-space collision rectangles are cached per body until its
  position or shape changes; each body's contact lists hold only the current step's contacts and are
  cleared and reused at the start of every step rather than reallocated (no previous-step contact
  history is kept).
- **Broad phase uses a spatial grid** (`SpatialGrid<T>`, one for solids and one for moving bodies)
  so collision cost scales with nearby objects, not the world's total object count. The narrow phase
  uses collision-rectangle overlap directly because every rectangle is an exact run of non-empty
  cells; it does not rescan rendered character grids for each candidate pair.
- **`CollisionShapeBuilder` derives collision rectangles from two complementary run-length-merge
  passes (row-run and column-run, the exact transpose of each other), unioned together with
  duplicates removed**, so a curved/notched silhouette offers both shallow-vertical and
  shallow-horizontal rectangles along its flanks and the correct contact normal wins wherever
  contact happens. Each output rectangle contains only non-empty cells. Duplicates are removed so
  the solver does not test the same rectangle pair twice.
- **Two bodies' compound shapes are resolved as one contact per body pair per solver iteration, not
  one contact per overlapping rectangle.** `ResolveAgainstOtherBody` checks every overlapping
  rectangle pair (on both sides, measured against the same uncorrected positions) and, for each of
  the four push directions, takes the largest push needed to separate every pair in that direction.
  The smallest of those four worst-case pushes is the contact's normal and depth. One correction
  therefore clears every overlapping rectangle along that direction (no body slowly sinking into a
  compound shape, no deep overlap hidden behind a grazing one, and the result does not depend on
  which body is treated as the mover), while only one velocity/friction response and one contact
  recording happens per pair per iteration (an impulse per rectangle would count one physical
  contact several times and inflate e.g. jump height). Remaining overlap along another axis is left
  for a later solver iteration.
- **A kinematic body** (`KinematicObject2D`) is immovable (never pushed) but moves at a prescribed
  velocity, and a resting body matches that velocity in the platform's reference frame. This alone -
  no extra carry/re-seat mechanism - makes a resting rider follow a moving platform on both axes,
  because the player's own movement is force-based rather than overwritten from input. Patrolling
  kinematic platforms brake smoothly to rest at each route end and speed up again, with a global
  acceleration limit (`PhysicsConstants.KinematicPlatformAcceleration`, not per world), so riders
  experience a finite acceleration held by ordinary friction instead of an instant velocity
  reversal.
- **Locomotion is traction-limited and has a reaction.** The grounded walk/crawl motor force is
  clamped to the real grip - combined friction times the body's weight, with no extra calibration
  factor - so grip is what limits how quickly the player speeds up, stops and turns. The player's
  own grip (the `Human` material's friction) is the lever for that feel, not a hidden multiplier.
  The equal and opposite force is applied to a finite-mass support, so a crate is only shoved
  backward if its own grip on whatever it rests on is weaker. A ground jump aims for a relative
  vertical take-off speed and pushes a finite-mass support down with an equal and opposite impulse
  (no sideways kick: the jump itself doesn't change the player's horizontal speed). The motor force
  *is* the foot friction, so contact friction is not applied again to a walking player's ground
  contact (climbing/hanging/swimming excluded).
- **Friction takes back the distance it cancels (static friction).** Bodies move before collision
  runs, so friction alone would remove velocity but leave that step's slide, letting any push creep
  a well-gripped body. When friction removes horizontal velocity, the matching displacement from
  this step's integration is undone too (`Body2D.UndoFrictionDisplacement`, capped by what was
  actually travelled), so a body held by sufficient grip stays exactly put.
- **Fast bodies are substepped.** Collision is discrete, so each fixed step is split into equal
  substeps when estimated travel exceeds `PhysicsConstants.MaxStepTravelCells` (0.4 cells), up to
  `MaxSubsteps` (8). The estimate and cap reduce but do not eliminate tunneling risk. Ordinary
  walking/jumping stays one step; only fast falls/launches pay extra. Support reference velocity and
  friction undo use the actual (sub)step length.
- **A resting body's support is judged by its actual movement, not its `Velocity`, unless the
  support is static.** A finite-mass support (e.g. a patrolling `DynamicObject2D`) has its own
  `Velocity` cancelled every step by contact friction with whatever stands on it, so reading
  `Velocity` would make riders target ~0 and slip off. `Body2D` records its horizontal displacement
  over the last physics step, measured from its position at the end of the previous collision pass
  so collision pushes are not mistaken for motion (`LastStepDisplacementX`, `ReferenceVelocityX`);
  distance that friction takes back (`UndoFrictionDisplacement`) comes off it too, so a stalled
  driven body (e.g. an overloaded patroller) reports no phantom speed to its riders, and both
  `GetSurfaceVelocityX` (the rider's motor/patrol reference) and `CollisionSystem.ResolveContact`'s
  tangential friction use it for the supporting body (identified by the contact normal, so pair
  resolution order doesn't matter). Static/kinematic supports keep using their prescribed `Velocity`
  unchanged.
- **Contacts are tracked as explicit `ContactType` flags** per body
  (`Body2D.AddContact`/`HasContact`), cleared once per physics step (except on sleeping bodies);
  `IPhysicsBody.IsGrounded` is derived from this (`HasContact(SurfaceBottom)`), not a separately
  stored, ordering-bug-prone flag.
- **Facing/patrol targets are resolved relative to the surface the body rests on**
  (`Body2D.GetSurfaceVelocityX`), not raw absolute velocity - this prevents a platform's own speed
  from visually flipping a rider's facing, or making a patrolling hazard slide/drift on a
  fast-moving platform.
- **Jumping keeps a reduced (not zero, not full) horizontal "air control" force**, so momentum at
  the moment of jump-off (including any platform carry) decays/steers gradually across the arc
  instead of snapping instantly to a target speed.
- **Medium drag/buoyancy is a distinct concept from surface friction, implemented as continuous
  force-accumulator terms** (`PhysicsSystem.StepMovingBodyWithForces`/ `ResolveCurrentMedium`): a
  body's ambient medium (`Body2D.CurrentMedium`, defaulting to `Air`) is resolved once per physics
  step from whichever static, passable `Body2D` overlaps it - the highest-`Density` overlapping
  volume wins on a tie, deterministic regardless of placement order. Buoyancy is Archimedes'
  principle (medium density times the body's own volume, opposing gravity); drag is a quadratic
  (velocity-squared) velocity-opposing force scaled by the medium's `Viscosity` and the immersed
  body's own frontal area (`Size.Y` for horizontal drag, `Size.X` for vertical drag - the 2D analog
  of cross-sectional area, so a bigger body feels proportionally more drag than a smaller one of the
  same material, not just more buoyancy from its larger volume) - the physically accurate model for
  fluid drag at ordinary speeds, and one that sheds a fast impact's momentum far more aggressively
  than a slow drift's, which keeps a body from significantly overshooting/bouncing back out after a
  hard water entry. Both forces are additionally scaled by the body's own **overlap fraction** - the
  fraction (0 to 1) of the body's own collision area actually overlapped by the winning medium
  volume (both axes), computed by summing the overlapped area of every qualifying same-material
  volume (which are assumed not to overlap each other - a world design rule, not enforced in code).
  A body only grazing a medium's edge therefore receives proportionally less buoyancy/drag than one
  fully immersed (fraction 1.0), which is what stops a surface-floating body from visibly bouncing
  as it crosses the binary overlap boundary each frame. When no placed medium volume overlaps at
  all, the body resolves to the default `Air` fallback at fraction 1.0 (not 0.0) - `Air` is the
  ambient substance filling all otherwise-unoccupied space, not a bounded world-authored volume with
  edges to be partially submerged past, so its own low but nonzero `Viscosity` drag keeps applying
  continuously everywhere outside a placed volume. A placed volume of the same density as `Air` also
  displaces the fallback (only a strictly less dense one is skipped), so an `Air`-material volume
  can be a medium in its own right (e.g. a wind tunnel). Only bodies implementing `IMediumAffected`
  receive these forces; `CurrentMedium` itself is still resolved/exposed for every body regardless,
  for future systems (e.g. a swim pose) to read.
- **A flowing medium is a `FlowZone2D`, not a separate force source.** A `FlowZone` placement is a
  `TwoStateObject2D` and `ILinkTarget` (like `Gate2D`) that is also a medium volume (`Medium =
  true`), with a `FlowDirection` (Left/Right/Up/Down) and a `FlowSpeed` (the speed the medium moves
  at). While on (switched through `Link`) `ResolveCurrentMedium` that volume's own overlapped share
  of the body, and the drag terms use the body's velocity *relative to the flow* - so flow acts only
  through the medium's viscosity (a fan's air is gentle, a river's water strong), a body moving with
  the flow feels less drag than one against it, and bodies that are not `IMediumAffected` ignore it.
  Overlapping flow zones are avoided by design rule, not summed or enforced.
- **`ResolveCurrentMedium`'s scan only accepts placements that opt in**
  (`PhysicsSystem.IsMediumVolume`): static, passable terrain with `Body2D.IsMediumCandidate` set,
  which a world designer does per placement with `Medium = true` (`WaterSurface`/ `BodyOfWater`) to
  represent an occupiable ambient space. It is an opt-in flag rather than an exclusion list of body
  types, so no other passable body (hazard, collectable, effect, open gate, switch, ladder) can leak
  its own material into the medium resolution and cause unintended buoyancy or swimming.
  `IsClimbable`/`IsHangable` terrain is still never a medium.
- **Running surfaces (conveyors, running ropes) are not a body type**: a moving surface on a body
  that stays put is the per-placement `Body2D.ConveyorVelocity`
  (`ConveyorDirection`/`ConveyorSpeed`), orthogonal to `Kind` like `IsClimbable`/`IsHangable`.
  `Body2D.GetCarryVelocity()` (own `Velocity` + `ConveyorVelocity`) is the single carry speed, so
  moving climbables/hangables (kinematic patrol) and running surfaces (horizontal and vertical)
  share one path: grips use it as their reference frame, and resting contacts use it as the solid's
  collision velocity (friction drags riders along) and as the support speed for walking and jumping
  (`GetSurfaceVelocityX`). Named `Conveyor*` rather than `Flow*` because it prescribes a carry
  velocity, not a push force inside a medium. Only static (including kinematic) bodies may have one;
  the loader rejects the keys on movable bodies, whose surface already moves with the body and whose
  motion the collision response, not a prescribed speed, decides.
- **Climbing/hanging are grip-based**: holding a climbable/hangable records a grip contact
  (`ContactType.Climbable`/`Hangable`); gravity stays on and the grip motor (`UpdateMotorForce`)
  carries the weight. Climb/hang targets, grip-speed checks and jump-offs are relative to the
  gripped body's `GetCarryVelocity()`. The grip motor and jump use the same limit: combined friction
  x mass x `GripStrengthPerMass`, independent of gravity. Gravity remains a load that grip must
  overcome. Hanging uses the motor to catch and align the hands, with no direct position or velocity
  snap; an existing hang can reach a limited distance below its current surface while the motor
  responds, without reaching an unrelated surface. A grip too weak to hold slips out of reach.
  Collision currently discovers static/kinematic climbables and hangables; the motor's reaction also
  supports finite-mass grips if supplied. Bodies passing a passable climbable/hangable without
  gripping get no friction from it.
- **Climbable and hangable are behaviours, not object types**: the per-placement
  `Climbable`/`Hangable` flags decide how the player holds on, independent of what the object looks
  like. A ladder, pipe or rope sprite is just a representation - typically climbable when upright
  and hangable when lying flat (a rope can be either). Code and docs talk about climbables and
  hangables, not ladders and pipes.
- **Climb style is visual only**: an optional per-object `ClimbStyle` (`Climb` default, `Shimmy`)
  picks the player's climbing pose (`Climb` or `Shimmy`); physics, grip and constants are identical.
  The style of the surface grabbed first is kept for the whole climb, and a Player sprite without a
  `Shimmy` pose falls back to `Climb` (`Shimmy` is deliberately not in `Player2D.RequiredPoses`).
  `Shimmy` clips live in the `Climb` clip folder as `climb_shimmy_*`.
- **Gates and switches share one two-state mechanism** (`TwoStateObject2D`): a `Gate2D` is a
  door/hatch whose `IsPassable` follows its state; a `Switch2D` is a passable button/lever; a
  `Device2D` is a machine-like object that swaps clips (a fan, lamp) and applies its conveyor
  velocity (e.g. a rope) only while on - or always, when unlinked, like a `KinematicObject2D`. A
  switch drives every `ILinkTarget` sharing its `Link` name (one switch to many targets, validated
  at load); `Latching` (per placement, default false) decides whether it toggles or only turns on. A
  gate is key-operated (`Lock`, stays open) or switch-operated (`Link`), never both. Optional
  `OpenDirection` keeps the closed right edge or bottom edge fixed for leftward or upward expansion;
  omission preserves the top-left anchor. Optional gate light strips are generated by
  `LightingRenderer` from the closed doorway and scaled by the currently displayed opening frame,
  independent of the immediate passability state. Independent `LightAngleTop`/`LightAngleBottom`
  (horizontal) or `LightAngleLeft`/`LightAngleRight` (vertical) steer, widen or narrow the beam.
  Each is an outward edge angle strictly inside (-90, 90), default zero, assuming cells twice as
  tall as wide. Opposite signed angles steer both edges together; no separate whole-beam angle is
  needed. Narrowing stops at the tip; spreading keeps the existing depth fade without additional
  dimming. Hazards operating switches are not implemented.
- **Timed on/off is a capability of `TwoStateObject2D`**, not a separate system: optional
  `OnSeconds` (and `OffSeconds`, defaulting to `OnSeconds`) make any two-state object alternate by
  itself, ticked by `AnimationSystem`. A hazard that blinks is a `TimedHazard2D` (hurts only while
  on, via `IHazardBody.IsHarmful`); a hazard is static, moving, or timed - a moving blinking hazard
  is not supported. The off clip is optional for it: no `Clip` means nothing is drawn while off.
- **Touching a hazard affects only the player** (plus stomps and thrown stones on killable hazards):
  other moving bodies, such as patrolling enemies, are not hurt or shown an effect.
- **A body's own force/impulse (motor force, jump-off) is never scaled by the ambient medium.** A
  medium resists self-propelled motion only through its passive buoyancy and quadratic drag above,
  which already grow with speed and frontal area. Force gains (`MotorForceMultiplier`,
  `PatrolForceMultiplier`) and jump-off speeds are calibrated for that model directly.
- **World edges are a symmetric, contact-free safety net, not world geometry.** All four edges clamp
  a body back inside and reflect only the velocity heading into the edge, using the body's own
  restitution (with the resting-bounce threshold). They have no material, apply no friction and
  record no contacts, so a body touching only an edge is not grounded. Worlds must provide their own
  floors, walls and ceilings.
- **Added mass is not modelled.** A body accelerating through a fluid does not also accelerate the
  surrounding fluid, so bouncy bodies keep bouncing slightly longer underwater than they would in
  reality.
- **Physics/Collision run on a fixed timestep accumulator, not a variable/capped per-frame step**
  (`GameLoop`'s `_physicsAccumulatorSeconds`). Each frame's elapsed time is added to the
  accumulator, which is drained in whole steps of exactly
  `PhysicsConstants.FixedPhysicsStepSeconds`; any remainder carries over to the next frame.
  Identically sized steps keep collision and pose resolution deterministic regardless of frame-rate
  jitter (a variable step shifts the exact instant contact is gained or lost, causing
  grounded/airborne pose flicker). Physics, Collision and `World2D.ApplyPendingRemovals` run for
  every step (and every fast-body substep), so a large catch-up delta never lets a body integrate
  several times before being collision-checked. Animation/camera/render run once per real frame. The
  accumulator is reset when a new world finishes loading, so loading time is not burned through as
  extra steps on the first frame.

## Assets & materials

- **A world object can be "materials-only"**: naming `Material`+`Width`+ `Height` instead of
  `Asset`+`Clip` synthesizes an in-memory `SpriteAsset` (`SyntheticSpriteFactory`) filled with the
  material's `Character`, reusing the exact same body/collision/render pipeline as any sprite-backed
  object. `Span`/`TileAxis` don't apply to these (no smaller authored unit to tile).
- **A sprite can take its glyph from its material**: cells drawn with the sprite's `[Layout]
  MaterialChar` placeholder render as the body's material's `Character` (swapped by `WorldRenderer`;
  physics is unaffected, placeholder cells are solid). Used by the shared Door/Hatch so one drawing
  serves every material, picked per placement with `Material`. A material without a `Character` used
  with such a sprite is a load error. A closed door is as thick as a wall and a closed hatch as a
  floor; their single one-shot movement clip swings right/down on opening and plays backwards on
  closing. Passability changes immediately; closing collision uses the first, closed frame
  throughout the visual animation. Key and switch operations refuse to close a gate over a solid
  moving body; a blocked linked gate prevents the whole switch operation so its targets remain
  synchronized.
- **Tileable placements set their length with `Span` (cells), not a repeat count.** The authored
  unit may be any number of cells long; the unit is repeated to fill the span exactly, cutting the
  last unit short when needed. Optional fixed ends preserve their artwork and repeat only the
  middle; their independently sized light masks can have their own fixed ends. Ordinary tileable
  sprites retain their single anchored light mask.
- **A placement may assemble reusable static sprite components into one body.** The middle supplies
  its tile axis, material and color defaults; optional ends supply artwork and per-cell colors.
  Sources keep their own empty/material character meanings. Components must match across the axis
  and have no animation, light masks, capabilities or effects; use separate bodies for distinct
  physics.
- **The color palette is 36 codes** (`0`-`9`, `A`-`Z`).
- **Variants of one kind of sprite may be grouped in a shared subfolder** (`Asset = Group/Variant`
  reads `Sprites/Group/Variant/`). Each variant stays a complete, independent asset with its own
  settings and clips, and its files keep the plain variant name as prefix - grouping only organizes
  folders, it adds no shared settings or inheritance between variants.
- **World building kits are styles, expressed as clips**: each architectural component is one sprite
  family (`Floor`, `Wall`, `Column`, `ColumnCapital`, `ColumnBase`, `AnchorVertical`,
  `AnchorHorizontal`, `Ornament`) with clips for each style and any directional variants, plus one
  `{Style}Stone`-like material per style for physics and default colors. An initial clip may set its
  own default material, with a placement override taking precedence; later clip switches do not
  change it. A world names its placements `{Style}{Component}`; structural pieces share placed
  footprints across styles, so swapping style changes the clip, not the geometry. Tileable repeat
  lengths may differ along the tiling axis when `Span` is set. Ornaments may differ in size between
  styles and can be positioned to preserve their visual alignment. Column shafts use half blocks at
  their sides so capital and base read wider at the same width; walls match a door's width so a door
  fits flush under a short wall. Solid vs. background use is chosen per placement: purely visual
  pieces (background colonnades, ornaments) use `Kind = BackgroundDecoration`; other walk-through
  pieces (rope anchors, climbable ropes) stay a `StaticObject` with `Passable`. Shared pieces
  (ladders, pipes, doors, hatches) use style clips or placement `ForegroundColor`/`Material` for
  their appearance and physics.
- **Player poses and folders are conventional, other sprites opt in.** `Kind = Player` activates
  `SpriteLoader.LoadPlayerAsync` after equipment metadata loads. It supplies standard movement
  poses/folders when no explicit `[Poses]` exists, plus optional Shimmy in Climb. Bounded known
  movement/facing probes discover equipment artwork; no HTTP directory listing or runtime I/O is
  needed. Required normal player art never falls back to gear art or glow-only effects. Explicit
  `[Poses]` and `[ClipFolders]` remain available for custom authored exceptions.
- **Posed bodies** (explicit or convention-derived pose metadata) resolve their active clip - and
  facing, including a vertical axis for `Climb` - from each clip name's own suffix. Sprite clip
  names put style and orientation before state, then `carried` if applicable, and facing/direction
  last. Equipment selects inactive, active and empty state names and appends `_carried_{facing}`;
  empty defaults to the resource's world empty clip. `default` remains the placement fallback;
  animated gate transitions and invisible off states need no separate art.
- **Multi-frame animation is supported per clip** (`[Animation.{clip}]` timing overrides,
  `DefaultFrame`, `Reverse` for initial playback direction, and `AnimationMode.Off` as an explicit
  opt-out for multi-frame-but-non-animating assets), including subtle idle animation (e.g. blinking)
  using the same mechanism as static shape variants.
- **Animation that depicts movement is travel-driven, not time-driven**: a clip with `CellsPerFrame`
  steps one frame per that many cells travelled (`Body2D.AdvanceAnimation`), so the visual always
  matches the actual speed - including acceleration, being blocked, and riding moving surfaces -
  with no per-speed retuning. Travel is measured along the clip's own axis and relative to what the
  body pushes against (`GetAnimationTravelVelocity`): ground (incl. belts/platforms) while grounded,
  the gripped climbable/hangable (incl. its running speed) for the player, the medium's flow
  otherwise; a static body uses its own `ConveyorVelocity`, a `FlowZone` its `Flow`. So a player
  hanging still on a running rope shows the idle clip with the hands locked on the moving strand.
  `FrameDurationSeconds` stays the fallback when there is no travel source; idle, jump,
  flying/swimming creature and fan clips stay time-driven.
  - Player moving clips share a 2.4-cell stride; swim clips use a longer 5.4-cell stroke.
  - Flowing water surfaces use `CellsPerFrame = 3`: a body only takes up part of a flow (by overlap,
    and gradually), so waves at the full flow speed looked far faster than anything drifting in it.
  - Running surfaces (rope, conveyor) use `CellsPerFrame = 1` with a 3-cell repeating unit that
    shifts one cell per frame, so the pattern moves at exactly the surface speed and its direction
    is unambiguous (a 2-cell unit shifted by one cell reads either way).
- **`Kind` is mandatory in `_objects.ini`** and names the placement type (the corresponding class
  name without its `2D` suffix): `StaticObject`, `DynamicObject`, `KinematicObject`, `StaticHazard`,
  `DynamicHazard`, `KinematicHazard`, `TimedHazard`, `Collectable`, `ThrowableObject`, `Gate`,
  `Switch`, `Device`, `FlowZone`, `Portal`, `LightingArea`, `BackgroundDecoration`,
  `ForegroundDecoration` or `Player`. There is no implicit fallback.
- **Hazards share a harm capability, with motion-specific and timed forms.** Static, dynamic and
  kinematic hazards extend their corresponding object classes; timed hazards extend
  `TwoStateObject2D` and are harmful only while on. Killability is an optional per-instance
  capability (`IKillableBody.IsKillable`), not a separate placement type.

## Sound

- **Sounds are synthesized (Web Audio) and defined in `SoundLibrary.ini`**, not audio files; game
  logic only queues sound names on `World2D`, and `ISoundPlayer`/`audio.js` are the only audio code.
- **No hard-coded fallback sounds**: an undefined sound is silent, so designers can make silent
  worlds.
- **Player movement sounds are per pose** (`[Sounds]` in the sprite settings), played on animation
  frame steps, kept subtle. Clamber uses `SoftGrab`, a quieter, lower-pitched counterpart to Grab.
  `Jump` and `Land` are single event cues for take-off and landing, not repeating movement-frame
  sounds.
- **Placement sounds name the object's own event**: `CollectSound`, `UseSound`, `DropSound`,
  `HitSound` and `OperateSound` describe collection, use, a successful manual container drop,
  dynamic-object impact and switch-driven operation. Blocked drops, automatic depletion drops and
  pickup swaps do not play `DropSound`. `PortalEnteredSound` and `PortalArrivedSound` belong to the
  player's placement. A dynamic object's or throwable's `HitSound` plays on physical impacts
  (including while a throwable is loose) at the resting-bounce threshold, not on passable overlaps;
  damage thresholds are separate. `HurtSound` and `KillSound` belong to the damaged player or hazard;
  surviving damage and fatal damage play only the corresponding sound. Hard landings use the player's
  damage sounds too. The old `Sound`, `PickupSound` and `TurnSound` keys are rejected.
- **Each sound is a single pitch slide**; multi-note sounds are not supported (kept simple for now).
- **The world-select menu plays subtle `MenuMove`/`MenuSelect` sounds** when the selection moves / a
  world is confirmed. `GameLoop` detects both (so `WorldSelectScreen` stays audio-free) and loads
  the global-only sound library at startup, since no world library exists yet in the menu.

## World objects & capability model

- **Object keys that belong together default each other instead of requiring each other.** Setting
  any key of a group switches the feature on and the missing keys fall back to defaults: a conveyor
  or flow direction falls back to the clip-name suffix (`_left`/`_right`/`_up`/`_down`),
  conveyor/flow/kinematic patrol speeds to `GameDefaults`, and a patrol bound switches patrol on
  with its missing opposite bound at the world edge (`Patrol = false` overrides). Loading fails only
  when a value cannot be read or the configuration is broken (no direction at all, Gate with both
  Lock and Link, unmatched switch links). `World2D.ObjectSection` reads every key this way.

- **`World2D` keeps bodies in one generic `List<Body2D> Objects`**, rather than separate
  per-category collections. Physics and collision systems use body capabilities to select relevant
  behavior from this shared list. `WorldRenderer` also traverses the list, but assigns draw ranks by
  body type; a new drawable type may therefore need an explicit rank. The shared collection avoids
  separate lists for each object category.
- **Object removal is deferred until the current iteration is safe to finish**
  (`World2D.QueueRemoval`/`ApplyPendingRemovals`), so systems do not mutate `Objects` while iterating
  it. `GameLoop` applies queued removals after each physics substep and after a player action that can
  queue one.
- **Static, dynamic and kinematic hazards extend their matching object classes** and add
  `IHazardBody`, `IEffectTrigger` and `IKillableBody`; they inherit the corresponding motion, patrol
  and pose behavior. `TimedHazard2D` is different: it extends `TwoStateObject2D` and implements only
  `IHazardBody`, becoming harmful while on. It has no killable/effect capabilities.
- **`DynamicObject2D` (and so `DynamicHazard2D`) patrols via its own mass-scaled force**
  (`IPatrolBody`), independently on the X and/or Y axis. Gravity is an ordinary force, enabled by
  default but explicitly switchable off per dynamic placement for deliberately weightless objects;
  it has no patrol special case. Each axis has its own gain (`PatrolForceMultiplierX`/`Y`), cruise
  speed and force cap (`PatrolMaxForceX`, default unlimited, and `PatrolMaxForceY`, default 0 = no
  vertical thrust). Caps only limit force, never switch an axis on or off. An axis with no range
  holds its spawn position via a spring target speed; fliers stay gravity-affected and get lift from
  `PatrolMaxForceY`. Facing intent is the sign of the X target velocity (dead-zoned), so a body
  settled on its hold position shows its idle pose. A blocked patroller turns early by a per-axis
  timer rather than on first contact: it runs while speed toward the heading is below a fraction of
  cruise speed (reset by progress, not by losing contact, so bouncing off still counts) and flips
  the heading after `PatrolBlockedTurnTime` (default 1 s) if a contact sits on the heading side. So
  hazards still push into the player, strong bodies shove light obstacles aside, and walls or heavy
  obstacles turn it back. `KinematicObject2D` patrols differently: acceleration-limited prescribed
  velocity, no forces.
- **Dynamic hazards may pursue the player.** `Attacker` opts a patrolling hazard into pursuit.
  Centre-to-centre distance counts a vertical cell twice as much as a horizontal one; the larger
  retreat range provides hysteresis. Chase aims the hazard's centre at the top-centre of the player's
  head through the existing patrol motor, without changing detection distances. After
  retreat, normal patrol drives each axis back toward its range, respecting force caps and
  `PatrolStayOnPlatform`. Hazards do not pathfind or jump, and defeated hazards do not pursue.
- **Player state is four counters: Lives, Health, Rings and Score.** Health is a 0-1 bar for the
  current life (HUD bar); Lives, Rings and Score are shown in the HUD text. Ordinary (non-fatal)
  hazard contact removes the hazard's `Damage` (placement key, default 1 = whole bar; e.g. 0.2 toxic
  plant, 0.5 flying insects), once per fresh contact (rising edge on `_activeHazardContacts`),
  clamped at 0. When the bar empties, `CollisionSystem` removes one life and starts a
  `PendingTransition.Death` (see the pending-transition bullet below) respawn that follows. At 0
  lives the death leads to a "Game Over!" screen instead of a respawn.
- **Fall damage is a landing speed, not a height.** A step's highest impact speed on the player's
  bottom contacts with non-hazards (relative closing speed, so moving platforms and water drag are
  accounted for naturally) reaching `FallDamageImpactSpeed` (default: a 10-cell drop at default
  gravity) removes `FallDamage` (default 0.2) through the same health/death path as a hazard hit.
  Landing on a hazard is a squash or hazard hit, never fall damage. There is no grace period after a
  spawn or respawn: worlds place the player and checkpoints near the floor instead. World edges
  record no contacts and so never cause fall damage.
- **A survived hazard hit or hard landing starts the shared safe window.** For
  `GameDefaults.DefaultPlayerRecoverySeconds` (1 second; the player's `RecoverySeconds` key
  overrides it), neither hazards nor hard landings can hurt the player. Hazard contacts are not
  recorded during it, so one still touching when it ends hurts immediately. It is a timer on the
  player (ticked per physics step), not a per-hazard cooldown, so multiple damage sources cannot
  stack hits either. Respawn clears it.
- **Timed pickups affect the player, independently of hit recovery.** Invincibility blocks hazard and
  fall damage. Speed boost doubles sustained input movement targets and the player's grip-speed limit,
  not jump impulses, equipment thrust or surface carry. HighJump multiplies ground, climb, hang and
  wall jump target speeds by 1.4, retaining the normal grip and effort limits. It also multiplies the
  fall-damage speed threshold by 1.4 while active, including for unrelated falls; expiration restores
  the normal threshold immediately. Each lasts 8 seconds by default, overridable by a positive finite
  placement `DurationSeconds`; another pickup refreshes
  its timer. Timers pause with physics, carry through portals and clear on respawn. Power-up tints take
  precedence over other effects, ordered invincibility, speed boost, then high jump.
- **Hurt and died effects are mutually exclusive.** Damage is applied before choosing the effect: a
  hit the player survives plays `HurtEffectClip`, a fatal hit plays only `DiedEffectClip`. An
  already-dead player (during the death delay) gets no further hazard sounds or effects.
- **How a hazard is touched follows how the solver treats it.** A solid hazard (any moving hazard,
  or a static one that is not passable) is pushed apart, never left overlapping, so it is touched
  only through a surface contact resolved this frame (`Body2D.HasSurfaceContactWith`); a passable
  hazard is touched by overlap. Climb/hang grip contacts are not surface contacts and never count. A
  killable hazard is squashed only when the impact speed recorded for the killer's bottom contact
  with it (`Body2D.GetContactImpactSpeed(SurfaceBottom, hazard)`, measured before the response and
  stored per contact side, so a hard side hit is never mistaken for a landing) reaches its
  `KillImpactSpeed` (placement key, default `GameDefaults.DefaultKillImpactSpeed`); anything else is
  an ordinary hit. Any bounce off a squash is just the normal restitution response, except that a
  squashed hazard that survives bounces the squasher up (`GameDefaults.StompBounceSpeed`).
- **Killable hazards have health that mirrors the player's.** `Health` (default 1), a post-hit safe
  window (`GameDefaults.DefaultHazardRecoverySeconds`, 0.5 s) with a following `HurtEffectClip` and
  `HurtSound`, and death at 0. There is no stun: a hurt hazard keeps moving and can still hurt the
  player, unless its `Damage` is 0: then it is harmless to touch (no sound, no effect) yet still
  killable. Death is permanent: with an `EffectPersists` remains clip the same hazard object stays
  as harmless, passable remains (see Motion Modes); otherwise it is removed after its effect. A
  squash takes the killer's `StompDamage` (default 1), so the defaults keep the one-squash kill.
- **Throwables are ordinary dynamic objects** (`ThrowableObject2D : DynamicObject2D`). They bounce
  and settle by material; there is no faked rolling. A thrown one hurts a killable hazard once per
  fresh contact at or above its `HitSpeed` (solid hazard: the highest surface impact speed;
  passable: relative speed) and is never hurt itself. It lands when asleep or grounded and slower
  than `GameDefaults.ThrowableRestSpeed`. A `Reusable = false` object is used up on its first hazard
  hit or on landing.
- **A loose throwable and a moving hazard ignore each other physically**
  (`CollisionSystem.IgnoresMoverCollision`, checked in the mover-pair loop before any push or wake),
  so a patrolling hazard never shoves a lying stone along. A thrown one stays solid against hazards
  so its hits still collide. This is a fixed rule for all throwables, not an ini setting; hazards
  still push ordinary dynamic objects.
- **Gear slots are game-wide, listed in `Global/Settings.ini` `[Gear]`** (`Name = SpriteAsset`), not
  per world. Gear always uses the asset's `icon` clip, a one- or two-row drawing up to three cells
  wide; `^` in either color layer means the active interface foreground, while an empty foreground
  cell uses the interface background. A `Gear2D` is an inventory slot, not a body; it keeps
  picked-up bodies themselves so a throw puts the same object (with its tuning) back. A throwable
  whose gear isn't listed cannot be picked up. Every listed slot is always shown; counts remain
  dimmed, with no "discovered" state. `Player2D.SelectedGear` is the slot chosen in the gear ring,
  or the first slot until one is chosen; it does not jump to another slot when it runs empty (the
  Action1 key then does nothing with it). Health packs are stored in the `HealthPack` slot.
- **Keys are gear like any other**, carried in the `Key` slot (`Key2D.GearName`; not listed = keys
  can't be picked up), not in a separate key list or the HUD. The key slot must be selected to
  unlock a gate; the gate then still checks that the slot holds a key for its lock. This keeps
  "Action1 uses the selected gear" true for every gear. The active settings list Key, Rock,
  HealthPack, Torch, Flashlight and JetPack slots in that order; unused placeholder slots are not
  shown.
- **Equipped items declare movement permissions and selective player artwork.** Their sprite
  `[Equipment]` allow-list gates actions, not falling or passive medium physics. A selected nonempty
  item is equipped only when compatible with the current movement; selection from an incompatible
  movement is refused. Facing-specific carried clip art is positioned at the player's top-left
  corner, with blank cells providing visual padding instead of numeric offsets; `[Equipment]
  DrawInFront` selects canonical poses drawn over the player. The item's active clip is separate
  from the player artwork. `[Equipment] PlayerArtwork` names a clip family in the player's
  equipment-named subfolder; only existing movement/facing pairs override normal artwork. Missing
  overrides use normal artwork at the same facing. Movement poses and sounds remain canonical,
  including airborne Jump when jumping is forbidden. Explicit `[Equipment.Poses]` remains available
  for authored exceptions, taking precedence for mapped poses. Generic `[Capability.Thrust]`
  equipment uses its per-item resource while held Action1 adds mass-scaled upward force and displays
  the active clip; its optional use sound plays once when thrust begins. Refillable equipment
  remains carried and retains its movement restrictions when empty. The JetPack permits walk and
  climb but not crawl, jump, hang, clamber or swim.
- **Resources belong to individual collected items.** `[Resource]` defines capacity and HUD display;
  each `Collectable2D` owns its remaining amount across world changes. Resource gear has an empty
  clip and one item per slot. `[Resource] ResourceType` makes it refillable by matching one-shot
  supplies, capped at capacity; excess is lost. Non-refillable gear is dropped on depletion, while
  refillable gear stays carried. Action2 drops either kind, preserving its contents. A usable pickup
  swaps for a carried empty container in the same slot at the pickup position. `[Capability.Healing]
  HealthPerResource` makes a container heal on Action1, consuming only what is needed;
  `[Capability.Thrust]` provides held thrust and `[Capability.Light]` provides a toggleable light.
  These use capabilities cannot be combined on one sprite. A light's on/off state belongs to the
  item, separate from the player's transient thrust state. It consumes only while lit in the active
  world's simulation, equipped or dropped. A lit drop stays lit; deselection or pickup into an
  unselected slot extinguishes it. Depletion extinguishes it; refill and reselection do not relight
  it. All dropped equipment retains the player's resolved facing and uses optional world clip
  `_idle/left/right` variants, falling back to direction-independent base clips; loose state changes
  retain that facing. Player-alignment padding belongs in carried clips; world artwork uses compact
  footprints so centering the drop rectangle also centers the visible item. Equipment placements use
  the same facing selection, defaulting to Idle. Light-capable collectables default to Off and may
  start On through `InitialState`, consuming resource from world startup. The flashlight has a
  centered idle world glow and directional beams, selected through this shared rule. The shipped
  torch holds two minutes of oil, permits walk, jump and climb/shimmy but not crawl, hang, clamber
  or swim, and uses a fixture-only gear icon. These restrictions remain when empty. `DrawInFront =
  Walk, Jump` places it over the upright/idle and jumping player, behind climb and shimmy.
  `[Equipment] PlayerArtwork` selects independently editable `Player/Torch` or `Player/Flashlight`
  artwork whether lit, unlit or empty. Clip names follow `{family}_{movement}_{facing}`; airborne
  light clips lower the holding arm, while custom Walk idle clips lower both arms. Absent walking
  overrides reuse normal `walk_left/right` clips and the canonical Walk Step sound. JetPack airborne
  clips use `jetpack_jump_idle/left/right` with unchanged artwork. Normal jump intent-facing is
  retained; drift-facing on airborne artwork overrides is reserved for thrust equipment. Its artwork
  and resolved color frames are three columns wide; carried left/idle/right fixtures occupy the
  left/middle/right column in unlit, lit and empty states. Light masks follow the flame with the
  shared offset; world fixtures keep their authored anchor and the gear icon is centered. Static
  wall fixtures share the torch artwork but are not resource-consuming collectables. `Light/Torch`
  contains the oil fixture and its carried artwork, defaults to Wood, and is used by the Torch gear
  slot. `Light/WallLamp` defaults to Steel and has electric `on`/`off` clips with polished-steel
  caps (`U`) and a bulb using Glint Gold (`Z`) or a placement foreground color. On has a flickering
  bulb-centered light mask; off has no light mask. `Light` supplies the simple bulb. Oil depletion
  uses the torch's `empty` clip and its corresponding carried variants. Drops persist across
  sub-world transitions but reset with a new world-selection session. The same resource mechanism
  can represent ammunition, but projectile firing is not implemented.
- **Gear is shown in its own gear box, chosen in the gear ring.** The HUD box itself never shows
  gear; a fixed gear box right of it (`GameLoop._hudGearBox`) shows the selected gear's monochrome
  sprite icon and dimmed count as `x3`, or the current item's resource percentage or amount when
  configured. The ring shows item counts and appends the same resource percentage or amount in
  parentheses for a held item; count-mode and empty slots show only the count. Both surfaces render
  the same loaded `IconFrame` through `UIRenderer.AddMonochromeIcon`. Holding the gear key (Tab or
  the preset key, `InputState.IsGearRingKeyDown`) opens the gear ring (`GameMode.GearRing`, game
  paused like the exit prompt): one small dark box per slot around a circle, snapped to whole cells,
  in `[Gear]` order clockwise from the top, with the highlighted one's name (normal interface color)
  and `x` count (dark) in the middle, like the gear box. It grows out of the gear box and shrinks
  back into it (`GearRingScreen.OpenSeconds`/`CloseSeconds`). Left/Right moves the highlight
  (wrapping); number row or numpad `1`-`9` highlight slots 1-9 in order. Number shortcuts take
  priority over simultaneous directional presses. Releasing all gear keys takes the highlighted gear
  and `Esc` cancels - Action1 does nothing in the ring. Keys still held when it closes are not read
  as fresh presses in play, so a cancelling `Esc` does not open the exit prompt. Grid-snapped boxes
  were chosen over a drawn circle because the font has no glyphs for smooth curves.
- **Every selection box looks the same** (`UIRenderer.SelectionColor`): lit the moment it moves,
  then glowing light -> normal -> dark -> normal while it stands still (`UIRenderer.GlowColor`, also
  the end screens' settled glow). Used by the world-select thumbnail box
  (`WorldSelectScreen.TitleScrollSeconds`) and the gear ring's highlighted slot
  (`GearRingScreen.StillSeconds`, counting only once the ring is fully open, so it stays lit while
  the ring moves). The difference is only that world select draws no box around unselected worlds,
  while the ring draws every slot in a dark box.
- **Action1 does one thing per press, in priority order:** operate a switch, open/close a key gate
  in reach, use selected healing gear when health is below full, toggle a selected portable light,
  or throw from the selected gear. Held Action1 also activates selected thrust equipment unless that
  press operated another action; a key held when the ring closes must be released first. Healing
  gear spends only the resource needed to heal, up to full health; selecting it or pressing Action1
  at full health leaves it unchanged in inventory. An item without `ResourceType` is automatically
  dropped on depletion. A thrown item appears just in front of the player, on the side the player
  last faced, at head height, flying off at the object's `ThrowSpeed`/`ThrowAngle` plus the player's
  velocity, and is refused (keeping the item) when that spot is blocked.
- **Gravity is a non-negative magnitude that always pulls down.** Inverted gravity is not a concept;
  negative or non-finite values are rejected at load. Zero means weightless; weight-scaled patrol
  caps then give no force, except an unlimited cap, which stays unlimited.
- **A world load seeds key-edge history from the keys currently held**
  (`PhysicsSystem.Reset(InputState)`, `_wasAction1KeyDown`/`_wasAction2KeyDown`), so a key held
  through loading is never read as a fresh press.
- **`GameLoop.Stop()` is a flag checked after every await** in startup, world loading and frame
  processing; nothing new reaches the browser adapters once the page has begun disposing them. No
  cancellation tokens are used.
- **Rings** (`CollectableType.Ring`) add one to `Player2D.Rings` and 5 to Score
  (`GameDefaults.RingScore`); they do not heal. Every `RingsPerLife` rings (`[World] RingsPerLife`,
  default 25) the count resets to 0 and a life is added. Rings survive respawn.
- **A world's starting lives are `[World] Lives`** (default `GameDefaults.PlayerStartingLives`),
  applied to `Player2D.Lives` when the player object is spawned - mirroring how `[World] Title` and
  `[Physics] Gravity` are already world-level settings rather than per-placement keys.
- **Collectable variants are driven by a `Type` key on the placement** (`Diamond`/`Ring`/
  `Checkpoint`/`WorldEnd`/`Key`/`Container`/`Resource`), not asset-level `_settings.ini` key -
  matching how `Killable`/`EffectPersists`/`EffectClip` are already placement-level keys, and
  keeping the same sprite asset (e.g. `Ring`) reusable across multiple collectable variants.
  `Collectable2D.Type` is nullable with no default variant: an omitted/unrecognized `Type` is left
  `null`, which `CollisionSystem` treats as inert (no effect, not removed, no player state changed)
  - deliberately, so a placement that forgets `Type` fails loudly during testing instead of silently
  behaving like some other variant. `Diamond`/`Ring` are removed on pickup and increment
  `Player2D.Score` (and `Rings` for `Ring`); `Container` uses its placement's `Gear` slot and
  sprite-authored capabilities; a healing container consumes only the resource needed to restore
  `Player2D.Health`, playing its optional `UseSound`; `CollectSound` remains the pickup sound; `Key`
  is removed on pickup and goes into the `Key` gear slot (inert without a `Lock` name or that slot;
  the lock name lives on `Key2D`, not on `Body2D`); a `Gate2D` with a matching `Lock` is opened by
  the selected preset's Action1 when the player is within one cell of it with the Key gear selected;
  the same press closes it again (refused while a solid moving body is in the gate). Keys are
  permanent (never used up) and carry across worlds, so lock names must be unique across a world and
  its sub-worlds. Key gates stay key-only (no `Link`). `Checkpoint`/`WorldEnd` are also removed on
  pickup like every other collectable; a collectable's own `Collectable2D.EffectPersists` (mirroring
  `IKillableBody.EffectPersists` on hazards) controls whether its pickup effect remains in its place
  afterward away - used by `Checkpoint`/`WorldEnd` in practice, but available to any collectable
  variant. `Checkpoint` records `World2D.RespawnPoint`, consumed by `World2D.Respawn()`; `WorldEnd`
  starts a `PendingTransition.WorldEnd`, consumed by `GameLoop` (see below).
- **Player effects follow the player**: every effect the player plays stays attached to the player
  at its clip's `OffsetX`/`OffsetY`, and may tint the player via
  `TintColor`/`TintAlternateColor`/optional `TintThirdColor`/`TintBlinkSeconds` in the same
  `[Animation.{clip}]` section (no separate tint structure). Each phase explicitly names a palette
  code or `Normal`; a single phase stays steady. The tint is temporary and wins over the normal
  foreground color chain. A hazard's hurt effect follows (and may tint) the hazard the same
  way; other non-player effects stay where they were spawned. A clip with a tint and no drawing
  files is a glow-only effect (one blank cell); every enemy's `hurt` clip is one, the same short
  red/orange blink (`L`/`M`) the player glows when hurt, without the player's sparks. While a world
  end or death is pending, the player is shown standing still in its default pose's idle clip
  (solved in code, not a setting, since physics is frozen then too).
- **World end and death share `CollisionSystem` sets `World2D.PendingTransition` (`WorldEnd` or
  `Death`) and spawns the player's own effect clip (`WorldEndReachedEffectClip` / `DiedEffectClip`);
  the collectable's/hazard's sound plays as usual. While a transition is pending `GameLoop` skips
  physics/collision (effects keep animating) and, after `PendingTransitionSeconds`, carries it out:
  `WorldEnd` -> `GameMode.WorldComplete`; `Death` with lives left -> `World2D.Respawn()` and play
  resumes; `Death` with no lives left -> `GameMode.GameOver`. Completing a world compares the run's
  score against its `[World]` Bronze/Silver/Gold thresholds (defaults 10/50/100); the completion
  screen shows the matching medal sprite, or no medal when below Bronze. World selection keeps
  completion, highest score and best earned medal separately by full world identifier in versioned
  browser local storage. Completion is recorded even at zero points; the highest score includes
  completed and failed runs, but not abandoned runs, and medals only count on completed runs. An
  improved high score is announced on the end screen, below the medal if present. Each completed
  thumbnail shows its best medal in the top-right corner, alternating ⊙ and | in the medal's two
  brightest sprite palette colors, or a
  steady checkmark if no medal was earned. The selected world's high score is shown below its border
  when positive or when a medal was earned.
  The end screens share `OnEndScreenFrameAsync`: the last frame with a centered `UILabel` in a
  `UIFrame` box that ripples inward from a larger size (green for World Complete, red for Game Over,
  blue for Time's Up). After one second, all confirm keys must be released before a fresh confirm
  press returns to `GameMode.WorldSelecting` - the same reset path as a confirmed exit.
- **HUD visibility is world-configurable.** `[World] HUD = false` hides the player, gear and timer
  boxes and prevents opening the gear wheel. Other gear actions, countdown behavior, warning sounds,
  menus and debug overlays are unchanged. The default is visible; playerless worlds still omit the
  player and gear boxes automatically. Timer validity is independent of HUD visibility: a timer
  requires a player in the main world, while a playerless sub-world may inherit that timer.
- **Optional world countdown**: `[World] Timer` uses `mm:ss` (`00:01` to `99:59`). The main world's
  `WorldTimer` is shared across portals and never reset on death, making the limit apply to the
  whole run. It consumes gameplay frame time, including death/portal effects, but not loading or
  gear/exit-confirmation pauses. WorldEnd pickup stops it; expiry is checked before new physics
  steps and opens the distinct blue `GameMode.TimeUp` path without spending a life. It shares end
  screen rendering and release-before-confirm dismissal with the other end modes. The top-right
  7x4 timer box uses the interface tint and world backdrop opacity; its three-cell clock icon steps
  every half-second, matching the warning cadence. Its border glows like the world selector in the
  last 10 seconds, while the icon stays normal and the time uses the dark tint of other HUD numbers; `mm:ss` rounds remaining
  time up, so `00:00` means expired. Alternating half-second `TimerTick`/`TimerTock` sounds add
  urgency during the last 10 seconds; they pause with gameplay and stop at completion or expiry.
  Missed beats are not replayed in a burst after a long frame.

## Player movement & input

- **`Up` (directional) and `Jump` (action) are always distinct inputs**, even for the ordinary
  ground jump. The selected control preset supplements fixed movement, jump and gear keys as
  described under world selection.
- **"Stance" is the stored choice, "pose" is the displayed result.** The player's `Stance` (`Walk` =
  upright/stretched, `Crawl` = compact/clamber) is the only stored state (`IsClambering` is derived
  from it while hanging). Crawl only exists on the ground (or as Clamber while hanging): the
  Crawl<->Walk toggle is ground-only, and the stance is forced to `Walk` whenever airborne without a
  grip, so there is no invisible mid-air crawl that would block a climb grab or land the player
  crawling. Pose (Walk, Crawl, Jump, Climb, Hang, Clamber, Swim) is derived each frame from stance
  plus situation.
- **Ground and hang each have their own structured "stance sequence"** (Crawl<->Walk on the ground;
  Clamber<->Hang while hanging, inverted to match arm position rather than screen direction), and
  each locomotion mode has its own jump-off speed
  (`GroundJumpSpeed`/`ClimbJumpSpeed`/`HangJumpSpeed`), graded by how much of the body's own
  leverage backs the push-off: `GroundJumpSpeed` (both feet on solid ground) > `ClimbJumpSpeed`
  (legs pushing off a climbable) > `HangJumpSpeed` (arms only).
- **Grabbing a climbable or hangable is always deliberate**, never automatic on touch, so the player
  can jump or fall past either. A climbable needs Up or Down held while touching it, and an upright
  stance (a crawling player stands up first). A hangable needs Up held (not Down, which means "let
  go" while hanging) while touching it at hand level, rising or falling; a crawling player grabs
  straight into Clamber. Once hanging, the grip motor aligns the hands with the surface, and may
  slip if the grip is too weak. While climbing with no Left/Right held, the climb motor gently pulls
  the player toward the climbable's horizontal centre (`GameDefaults.ClimbCenteringRate`, capped at
  the side-step speed) - motor-driven rather than a hard snap, so it stays smooth and never fights a
  deliberate side-step.
- **A short re-grab block** (private to `PhysicsSystem`, one for climbing and one for hanging, same
  rules) stops a still-held grab key from re-grabbing the moment a jump/swing-off or let-go begins.
  It only blocks a *held* key: it is released as soon as the grab keys (Up/Down for climbing, Up for
  hanging) are let go, so a fresh press re-grabs mid-air - even on the same climbable/hangable -
  without having to land first. It is also released once no surface of that kind is touched any
  more, or on landing.
- **Swim detection is medium-based, not reach-based** (`ISwimmerBody`,
  `PhysicsSystem.IsSwimmableMedium`) - unlike `IClimberBody`/`IHangerBody`, which key off a specific
  `Body2D.IsClimbable`/`IsHangable` surface via a `CollisionSystem`-set touching flag, swim instead
  reads the player's own already-resolved `Body2D.CurrentMedium` directly every frame and compares
  it against `PhysicsConstants.SwimMediumMinDensity`/`SwimMediumMinViscosity` (a medium qualifies if
  it clears *either* threshold, since density and viscosity are independent physical properties).
  Engaging mirrors climbing's and hanging's deliberate-press model (a directional key must actually
  be held while submerged), since merely drifting through a passable fluid volume shouldn't force
  the pose any more than brushing past a climbable auto-climbs. Grounded/climbing/hanging all take
  priority and preempt swim entirely (`PhysicsSystem.Step`'s swim engage condition requires none of
  them apply) - a solid floor stays solid underwater (walking/crawling keeps working exactly as on
  land), and a climbable/hangable's own capability check is entirely independent of medium, so
  submerging one doesn't need special-casing. Up/down while swimming are vertical thrust (depth
  control, via `GameDefaults.SwimVerticalSpeed`) using the same continuous motor-force model as
  climbing's vertical axis, not a distinct pose/mechanic - left/right use their own dedicated
  `SwimHorizontalSpeed`. There is deliberately no swim jump-off impulse: Jump does nothing while
  `IsSwimming` (no capability/interface reserves one), since there is no solid surface to push off
  against underwater.

## Rendering & camera

- **Lighting uses a signed mask, not general sprite transparency.** `LightingArea2D` contributes a
  rectangle from -100 (white) to 100 (black), with zero unchanged. Overlapping areas use the
  strongest positive and strongest negative contributions, combined independently of sources. Gate
  beams admit daylight rather than emit light. Gate daylight and sprite emission add together before
  saturating at 100% to proportionally remove positive area darkness. Only sprite emission,
  independently saturated at 100%, adds up to 50% white brightening by default; gates alone cannot
  exceed daylight. Optional placement `LightColor` resolves a palette code to RGB for sprite
  emission only. Overlapping emission colors are averaged by unsaturated strength, including white
  sources. The chromatic component remains visible when darkness cancels glow; white light retains
  the original signed-mask behavior. Negative area adjustments remain explicit artistic controls.
  Current oil torch placements use `DimLight = 50`, leaving undimmed headroom for brighter lamps.
  `LightingRenderer` owns the single brightening limit and all blending rules; JavaScript only
  rasterizes/composites resolved rectangles. Beams and sprite masks distribute light by overlap area
  onto the world character grid, summing contributions before saturation. Each world cell receives
  one uniform adjustment by default. Optional sprite `[Light] VerticalSmoothing` lists enabled
  facing suffixes; unsuffixed clips never smooth, and per-clip overrides are invalid. Gate beam
  placements retain their boolean option. Both are off by default. Each opted-in source blends 75%
  of its world-cell strength with 25% of the row above/below for uniform upper/lower halves, before
  combining sources. Zero outside the source adds a half-cell fade fringe and softens narrow peaks
  while preserving area-integrated strength away from world edges. Masks remain authored at
  whole-character resolution; horizontal smoothing is not supported. Flashlight left/right beams and
  currently configured gate daylight beams opt in; the flashlight's idle and unsuffixed glow remains
  unsmoothed. Other lights remain unchanged. Coverage includes neighboring viewport rows before
  clipping, so camera motion does not change brightness. The reusable in-memory pixel mask is
  composited after the world foreground and before every interface overlay, including frozen world
  modes. No world darkness file exists.
- **Sprite light is independent of artwork and collision size.** Optional `_light.txt` grids contain
  spaces (none), 1-9 (10-90%) and 0 (100%), match the artwork's frame count, and follow its clip,
  timing and floating-point position. One sprite `[Light] OffsetX/Y` positions all masks, and a clip
  may override either with `[Light.{clip}] OffsetX/Y` (so one light bar asset can hold a clip for
  each facing). Placement `DimLight` removes a finite percentage (0-100, default 0) from
  every mask cell at rendering time, preserving shared assets and fractional strengths; 100 disables
  sprite light. It follows carried equipment but does not scale generated gate beams or areas.
  Ordinary tiling leaves masks anchored; fixed-end tiling repeats their middle. Fixed and moving
  lights share the same path; devices reuse existing switch links and state clips. Lights brighten
  beyond daylight.
- **Level structure blocks sprite light and gate daylight.** Each light is checked separately, per
  world cell, by walking a straight line from its origin. A solid cell (immovable, non-passable,
  not a hidden two-state object) stays lit when it is the first one on the ray, as the surface facing
  the light, and shadows everything behind it. Dynamic bodies (the player, crates, collectables)
  never block: light passes in front of and behind them. There are no per-light exceptions for the
  emitter, a carrier or a body holding the origin; emitters are passable, so none are needed.
  Occlusion happens before vertical smoothing, which lets a quarter of a lit row bleed into the
  half-row beside a shadow edge. The origin is the middle of the mask unless sprite `[Light]
  OriginX/Y` (cells from the sprite's top-left) says otherwise, and a clip may override it with
  `[Light.{clip}] OriginX/Y` (so each light bar facing shines from its own bar column); a gate's origin is the nearest point
  on its opening. A light sprite with a horizontal or vertical `TileAxis` (a light bar) likewise
  shines from the nearest point along its whole length, so its shadows run straight rather than
  converging on the bar's middle. Ambient lighting areas are not occluded. A placement may
  override the default per object with `LightPassable = true/false` (`Body2D.LightPassable`, null
  follows the default); decorations reject it because they never block.

- **Interface colors live in `Global/InterfaceColors.ini`, separate from the world/sprite
  `ColorPalette.ini`.** Named tint sections (green/amber/red/blue/white, each Dark/Normal/Light)
  plus `[Defaults]` are the only source of HUD, menu, overlay and message-box colors. `[Defaults]
  Foreground` selects which tint section is the interface color, so the whole interface switches
  family at once; the semantic end-screen boxes keep fixed families (Green/Amber/Red). The interface
  normal tint is also the last fallback for uncolored world content
  (`GlyphBuilder.DefaultForeColor`). The canvas is the world's `WorldBackdrop`, else `[Defaults]
  Background`. `[Colors] InterfaceBackdrop` is a 0-100 black opacity behind individual in-world UI
  items, defaulting to 25; 0 disables it. It composites after world lighting and before interface
  glyphs using the same mask rasterizer; overlapping UI panels do not accumulate. The one exception
  is the World Complete box when it holds a medal: inside its border the backdrop is at least 80%, so
  the medal's colors read clearly over any world.
- **Only two hardcoded fallback colors**: green `#00ff00` and black `#000000`
  (`RenderConstants.DefaultForegroundColor`/`DefaultBackgroundColor`), used for anything missing
  from InterfaceColors.ini, or before/without it, so the game is then green on black.
  `game-interop.js` holds no colors; the browser styling (loading message, page behind the canvas)
  repeats the same pair in CSS. A drawn cell without a background color has no fill (null), not a
  default color. An absent background code means "next tier decides"; `BackgroundColor = None`
  (placement, sprite `DefaultBackgroundColor`, material) means "no fill" and stops the chain, so
  partial-block sprites can be see-through while keeping their physical material. Per-cell codes
  still beat placement overrides. `BackgroundColor = WorldBackdrop` stays for the opposite case:
  looks empty but masks what's behind it. Foreground has no `None`: a glyph always needs a color.
  Callers pick tints explicitly (e.g. a label's `HighlightColor`); nothing derives a darker/lighter
  tint automatically. End-screen ripples use the light tint for the leading box and the dark tint
  for the trail; once settled, the box (not the text) keeps glowing in steps through dark, normal
  and light.
- **The menu opens with a logo-only intro**: "ASCII" slides in from the left and "Hero" from the
  right (ease-out), shaded with a vertical-only gradient; the rest of the menu appears once it
  finishes (menu input is ignored until then, with no skip).
- **Cell/canvas pixel size is a configured, final on-screen value.** requires
  `FontWidthPixels`/`FontHeightPixels` as the final cell size already at whatever zoom is wanted
  (`GameLoop.StartAsync` throws if either is missing); `GameLoop`/`CanvasBridge` then size the
  canvas element and the gameplay viewport as `ViewportColumns`/`ViewportRows` (character counts)
  times that cell size (see docs/AssetFormat.md §4.4). Switching fonts or zoom level never requires
  touching game code - just updating the ini values. The size is not auto-detected because
  `measureText` does not reliably report a bitmap font's real native size.
- **The bundled font is WebPlus IBM VGA 8x16, shown at 2x (16x32 px cells).** Cells are therefore
  exactly twice as tall as wide, which sprites are drawn for (e.g. a round ball is twice as many
  columns as rows, counting a half-block as half a row). Glyphs outside the font silently fall back
  to another font, so assets stick to characters the font contains.
- **`WorldRenderer` only builds glyphs for what's inside the camera's current viewport** - physics,
  collision, and animation are unaffected and keep simulating every body regardless of visibility.
- **The camera follows its target with a dead zone** (only scrolls once the target nears the
  viewport edge) and is always clamped to the world's own bounds. The horizontal and vertical
  margins are separate game-wide settings (`Global/Settings.ini` `[Camera]`, defaults 12 and 6
  cells): the view is much wider than tall, and a large vertical margin would leave too little room
  for the player between the top and bottom margins. Each must be less than half the viewport on its
  axis. On an axis where the world is smaller than the viewport the camera cannot scroll, so the
  world is centered on that axis instead (negative view origin).
- **An FPS overlay is a dev/testing toggle, off by default** (`GameLoop._showFpsOverlay`,
  `InputState.IsFpsToggleKeyDown` bound to `F`), showing a smoothed frames-per-second reading based
  on the raw browser timestamps of accepted frames, including intervals spanning dropped/re-entrant
  callbacks. The physics timestep is unchanged. Displayed as the number leading (e.g. "144 FPS"),
  right-aligned so the label's column is recomputed each frame from its own rendered length and
  stays flush with the top-right corner regardless of digit count.
- **Performance is judged in the published Release (AOT) build, never an F5/debug run.**
  `RunAOTCompilation` only applies to `dotnet publish`; a debug run interprets the IL and was
  measured roughly ten times slower per frame (physics, glyph building and interop), which looked
  like a performance problem in worlds that run at a steady 60 FPS once published.
- **Lighting crosses the C#/JS interop boundary as flattened parallel arrays, not as a
  `LightingFrame` object** (`CanvasBridge.Flatten`/`LightingArrays`, mirrored on the JS side by
  `lighting.js`'s `update`/`fill`). Serializing one JSON object per rectangle (with a nested,
  optional color object) is far more expensive than serializing a handful of flat number arrays,
  especially with hundreds to low thousands of rectangles per frame, mirroring how glyphs already
  cross as parallel arrays. `-1` means "no color" in the flattened form (the resolver only ever sets
  `Color`/`Opacity` together), and an empty/absent frame flattens to `null`.
  `LightingRenderer.Resolve` also collects contribution edges into `HashSet<double>`s instead of
  LINQ's `Concat`/`SelectMany`/`Distinct`/`Order`, which otherwise allocated a fresh array per
  rectangle and ran an iterator chain every frame regardless of whether anything changed.
- **A second dev/testing overlay shows the world's live object count**
  (`GameLoop._showObjectCounterOverlay`, `InputState.IsObjectCounterToggleKeyDown` bound to `O`),
  stacked directly under the FPS overlay (same row-1 vs. row-0 top-right corner), displaying
  `World2D.Objects.Count` (e.g. "42 Obj") so a world author can watch the count drop live as
  collectables are picked up. right-aligned-by-rendered-length approach as the FPS overlay.
- **`World2D.Respawn()` resets the player's position, velocity, and health** (position to
  `RespawnPoint` if a `Checkpoint` has been reached, else `PlayerSpawnPosition` - the original
  `Player` placement position recorded once at load; velocity to `Vector2D.Zero` so no pre-death
  momentum carries over; health back to a full bar). Called by `GameLoop` once the `Death` pending
  transition has played out and lives remain (the bar emptying is guarded by the fresh-contact check
  in `CollisionSystem`, so an already-dead player can't retrigger it). There is no debug respawn
  key.
- **Background/foreground layer colors are precomputed once at world load**
  (`World2D.BackgroundForeColors`/`BackgroundBackColors`/`ForegroundForeColors`/
  `ForegroundBackColors`, and the parallax layer's own colors), since these layers are static world
  data; `WorldRenderer` just reads the precomputed color directly.
- **Optional parallax layer (`_parallax_*` files, `[Parallax]` settings), drawn first.** A single
  tile, sized by its own content (at most the world's height), anchored to the world's top rows and
  always repeated sideways across the world's columns, so a panorama is just a tile as wide as the
  world. Horizontal parallax only: it scrolls sideways at `Speed` (0 = fixed on screen, 1 = with the
  world; default `GameDefaults.ParallaxSpeed` = 0.2, slow because the layer is meant to be far away)
  but moves 1:1 vertically, so the sky never slides down into the play area. It is colored through
  its color files like sprites and the world layers (a sky gradient is a background colors file);
  the only shortcut is an optional single-color `Backdrop` (separate from `WorldBackdrop`) filling
  its rows behind the tile for a plain sky. Cells without a fill show the backdrop, or
  `WorldBackdrop` without one. Its fills fall back to the world's `DefaultBackgroundColor` like the
  background layer's. Lighting darkens it like any world cell. Sub-worlds never have one.
  `[Parallax]` keys without the characters file, unknown keys or sections, frames of different sizes
  or a tile taller than the world are load errors.
- **Parallax animation reuses sprite animation.** The tile may have `//end` frames and the sprite
  `[Animation]` keys (`FrameDurationSeconds`, `Mode`, `DefaultFrame`, `Reverse`), validated
  strictly, and steps through the same `FrameAnimator` as `Body2D` and the world thumbnail, so there
  is one stepping rule. `Drift` (cells per second, positive = right) moves the whole tile, not parts
  of it; for independently moving objects use decorations.
- **Time-of-day parallax variants are chosen once, at world load.** A world has either a default
  tile, or `day` and `night` variant files, or all four of `dawn`, `day`, `dusk` and `night`, with
  `[Parallax.{Variant}]` sections overriding `[Parallax]` key by key. Other variant sets are load
  errors (so every hour maps to a variant without fallback rules); a default tile next to valid
  variants is ignored. `[Parallax] Clip = Auto` (default) picks the default tile, or the variant for
  the local hour using the global `[TimeOfDay]` start hours (defaults 6/8/18/20 in `GameDefaults`);
  a day/night world switches halfway through dawn and dusk (rounded down). Naming a variant the
  world doesn't use is an error. Every used variant is validated at load so mistakes don't depend on
  the clock. The clock is an optional `TimeProvider` parameter of `World2D.LoadAsync` so tests can
  fix the hour. For previewing, a temporary debug key `P` cycles through every loaded variant in
  daily order (`World2D.ParallaxVariants`).

## World/game flow

- **Playerless worlds use ordinary placements, not a separate mode.** Omitting the unnamed player
  requires another physics body with `CameraTarget = true`. A null `Player.Sprite` identifies an
  unspawned player without a separate presence flag; it stays out of `Objects`, and player input,
  equipment animation and the HUD are skipped. A playerless main world cannot have a countdown,
  because there is no player to reach the finish. Physics, collisions, animation, Escape/exit
  confirmation and optional debug overlays work normally. Viewport-sized worlds are non-scrolling
  through ordinary camera bounds.
- **Sub-worlds are extra object grids, reached through `Kind = Portal`.** A sub-world
  (`{World}/{n}/{World}_{n}_objects.*`) has no art layers and inherits the main world's settings,
  palette, materials, sounds and sprites. A portal is a static passable `Body2D` (`Portal2D`) rather
  than a `Collectable`, because it must stay in place and be reusable; it fires on a fresh overlap
  and re-arms after the player leaves (`CollisionSystem`), and arrival re-arms it so the player is
  not bounced straight back. The caller picks the arrival spot (`TargetEntry`, a named `Kind =
  Player` placement); the game does not remember which portal was used. Visited worlds are cached
  for the play session so state persists; progress (score, lives, health, rings, keys) is carried
  over.
- **Portals have no sound or effect of their own; the player owns them.** The player's
  `PortalEnteredEffectClip`/`PortalEnteredSound` play on stepping in and
  `PortalArrivedEffectClip`/`PortalArrivedSound` on arrival, mirroring the other player effect keys.
  Play is frozen briefly (`GameLoop.PortalTransitionSeconds`) only when the player has the matching
  effect clip. A world smaller than the window is centred by the camera instead of left-aligned.
- **World selection is a strict `GameMode` state machine** backed by a `Global/Worlds.ini` catalog
  (world metadata/thumbnails loaded without loading the full playable world). The catalog is the
  visible selection only; it is deliberately not filesystem discovery. The Amiga, Atari and Breakout
  Easter eggs live under `Assets/Worlds/_EasterEggs/<name>`, but are omitted from `Order`. Each
  nested identifier keeps the folder path separate from the stem used to name its settings, objects,
  thumbnails and sub-world files (`AssetPathResolver.GetFileStem`).
- **Uppercase Easter egg codes use browser character key data only during post-intro world selection.**
  JS forwards `KeyboardEvent.key` alongside the physical `code`, repeated keydowns are ignored, and
  `EasterEggCode` recognizes fresh uppercase prefixes for `AMIGA`, `ATARI`, and `BREAKOUT`. A
  matching key still operates menu directions, but other matching keys are consumed until keyup
  so they cannot confirm a world. Shift and Caps Lock do not advance or reset the sequence, while
  a mismatching key resets it and is still passed to normal menu input. Completion launches `_EasterEggs/Amiga`, `_EasterEggs/Atari`,
  or `_EasterEggs/Breakout` through the normal loading state and progress bar, with the hidden world
  retained as the error/loading identity rather than the visible selection.
- **Control presets are authored in `Global/Settings.ini` and chosen on world selection.** Up/Down
  cycles the ordered list. Browser local storage remembers the selected preset's settings identifier,
  not its display name or position; if unavailable, the first configured preset is used. The screen
  advertises each preset's labels, including Action1 (interaction, healing,
  light toggles, throws and held thrust) and Action2 (drop the selected resource item, refillable or
  not). The preset's key codes supplement the always-active WASD, arrows, Space and Tab; conflicts
  between gameplay functions and Escape are rejected. Enter confirms menus, not gameplay by default.
  F and O remain debug shortcuts even if a preset uses them.
- **Interface color is chosen on world selection.** Page Up/Down cycle the color sections in
  `Global/InterfaceColors.ini` in file order and wrap. Browser local storage remembers the section
  name; the configured foreground is used if no saved selection is available. If the configured
  section is missing, its fallback remains available as the first choice. These keys are reserved for
  color selection in this menu only.
- **Browser save data is versioned and local to the origin and browser profile.** Progress and
  preferences are saved on changes, not per frame. Missing presets or colors fall back to configured
  defaults without discarding their saved identifiers. Invalid, unreadable or unsupported saves are
  logged and not overwritten; storage failures leave the game playable in memory. Clearing site
  data removes saves, and simultaneous tabs do not synchronize their changes.
- **`Esc` asks before leaving a world.** During play it freezes the game behind an "Exit Game?"
  prompt: Enter or the active Jump or Action1 key confirms and returns to world selection, a second
  `Esc` cancels. End screens accept the same confirmation keys; world selection also does, except
  that Page Up/Down are reserved for color selection.

## Motion modes

- **One physical thing is one object for its whole life.** A collectable lying in the world, held in
  a gear slot, worn, dropped and spent is the same `Collectable2D` instance (as a
  `ThrowableObject2D` is across world, gear and flight). Stand-in objects (a worn visual, a dropped
  copy, a dead-hazard copy) each had to copy state across and needed hard-coded type checks in
  rendering, collision and spawning; one instance cannot get out of step with itself. Worn, spent,
  dropped and defeated are therefore not types or modes but situations derived from the mode, the
  data (`Resource.Remaining <= 0`, `IsDefeated`) and which place owns the instance.
- **Motion is a mode on `Body2D`, not a class.** `MotionMode` is `Static` (never moves), `Kinematic`
  (prescribed motion; carries and pushes others, is never pushed), `Dynamic` (forces and collisions;
  can sleep) or `Attached` (held by a gear slot: no physics, no collisions, not in `World.Objects`).
  `IsImmovable` (Static or Kinematic: never pushed) and `IsDynamic` are the two questions systems
  ask. Velocity, the `GravityAffected` opt-out and medium response live in `Body2D`, so any body can
  be Dynamic when its situation needs it (a dropped pickup falls) without becoming a different
  class. Gravity stays a separate property and is never switched off to emulate a mode.
- **A resting body sleeps; it is not frozen to Static.** Sleeping already makes a settled body cheap
  and wakes it when something touches it, whereas a mode change would have to be reversed by hand.
- **The Object/Hazard class pairs are kept and not merged.** The Static/Kinematic/Dynamic object and
  hazard classes keep their own behavior (force-based patrol, prescribed patrol, switch links), and
  `_objects.ini` `Kind` values keep selecting the class. Each `Kind` has a default mode. Every
  `Collectable` defaults to Static; world definitions explicitly use `Motion = Dynamic` for physical
  pickups that should fall and be pushed. The optional `Motion` key (`Static`, `Kinematic`,
  `Dynamic`) is for Collectables only; `Attached` is never a placement value because it describes
  ownership by a gear slot, not a place in the world.
- **The slot owns a carried item.** An item is in exactly one place: `World.Objects` or a `Gear2D`
  slot, so it cannot be duplicated or lost between the two. `Gear2D.Add` attaches it;
  `Collectable2D.Drop` makes it Dynamic and puts it back at the player with the player's velocity.
  The player derives the selected equipment from its slot each frame (`UpdateAttachedEquipment`);
  facing-specific carried art is positioned at the player's top-left corner, with blank cells
  controlling visual placement and no collision effect. The item itself is animated and drawn.
- **A dropped item is not collected again until the collector has left it.** The
  `IsAwaitingSeparation` flag on `Collectable2D` is cleared by the overlap pass once the collector
  no longer overlaps it; without it a drop would be picked straight back up. This is the same idea
  as the climb re-grab suppression; thrown-ness and hit recovery stay separate concerns.
- **`IsPassable` on a Dynamic body skips mover-versus-mover collision** (the body still lands and
  rests on terrain), so it is a permanent property rather than a special case per type. A used-up
  item or a defeated hazard is such an inert body.
- **Empty resource items remain collectable.** Items with `ResourceType` stay carried on depletion
  and can be refilled; items without it are dropped. A usable container replaces a carried empty
  container in the same slot at the pickup location.
- **A defeated hazard stays in place as the same object.** With an `EffectPersists` clip,
  `Defeat(clip)` makes it harmless and passable and plays that clip. A static hazard stays Static, a
  dynamic hazard keeps only its vertical velocity so a killed airborne one falls and rests, and a
  kinematic hazard becomes Static where it stopped: kinematic hazards are machines, which break
  rather than die. Without a persistent effect the hazard is removed after its transient effect.
- **Draw order is one pass ranked by object type, not a stored flag or z-order.** From back to
  front: background decorations; static things (terrain, gates, switches, devices, flow zones,
  collectables, portals, used markers, static and timed hazards); kinematic objects and hazards;
  dynamic objects and hazards; throwables (lying or flying); the player; effects; foreground
  decorations. `WorldRenderer` derives the rank from the body's type at render time. Within a rank,
  list order is kept, so `World2D.Objects` (whose order physics relies on) is never sorted and a body
  that changes mode (a dropped item, a defeated hazard) keeps its rank.
- **Decorations are separate Kinds in a separate list.** `BackgroundDecoration` and
  `ForegroundDecoration` placements are only drawn, animated, lit and able to give off light; they
  live in `World2D.Decorations`, so physics, collision and links never see them (unlike a `Passable`
  static object, which every physics loop still iterates). Their Kind, not a key, decides where they
  are drawn. They accept only visual keys and cannot be linked; an object that must switch uses an
  ordinary static object instead. The drawn background and foreground layers stay, behind and in
  front of all objects.
- **Carried equipment is drawn immediately before or after the player, per pose.** Each equipment
  asset supplies `_left`, `_right` and `_idle` carried clip variants; blank cells in their art align
  the visible item against the player's top-left corner. `[Equipment] DrawInFront` lists poses where
  the item appears over the player; otherwise it is drawn behind. Flying facing follows velocity
  like swimming (no platform carry to mislead it): releasing the key keeps the drift direction while
  the player is still drifting. Thrusting with no key held aims the horizontal motor at a
  standstill, like a hovering hazard's patrol motor, so the drift brakes within a moment and the
  player faces the viewer again; without thrust, airborne momentum is untouched. Idle or vertical
  facing selects the `_idle` carried clip.
- **`EffectInstance2D` is only for transient effects that are not an object's own body:** pickup
  fades, hurt sparks. The persistent marker left by a collectable with `EffectPersists` (a reached
  checkpoint or world end) is a passable `StaticObject2D` playing the effect clip, so it is drawn
  with the static things behind the player.


