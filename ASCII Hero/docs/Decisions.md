# ASCII Hero — Decisions

This page records current decisions and the reasons behind them, grouped by subject. The
[architecture](Architecture.md) describes the boundaries they establish; [program structure](Structure.md)
points to the implementation.

## World and simulation

- **The grid is visual, not physical.** Continuous world coordinates keep movement and scrolling
  smooth while preserving character-based artwork and text-file authoring.
- **Physics and collision use a fixed timestep.** The loop subdivides fast steps to reduce missed
  contacts, but caps that subdivision; extreme speeds can still tunnel.
- **Interactions use shared capabilities.** Collectors, hazards and other bodies participate in
  general collision and interaction systems instead of needing a separate loop for each kind.
- **The world's edges are a safety net for dynamic bodies.** They clamp those bodies without
  providing ordinary surface contacts; worlds supply their own floors and walls. Kinematic bodies
  do not use this boundary check and can move beyond the world.
- **Resting groups sleep rather than becoming static.** Contact-connected passive bodies sleep
  together and wake when disturbed. This reduces repeated solver work without losing the ability to
  move again.
- **Motion and ownership are separate from object kind.** `Body2D` supports static, kinematic,
  dynamic and attached modes. A slot owns an attached item outside `World2D.Objects`; dropping it
  makes the same object dynamic rather than copying its state. A dropped collectable waits for the
  player to move away before pickup can happen again.
- **Collision shapes follow the artwork's occupied cells.** `CollisionShapeBuilder` combines
  horizontal and vertical runs into rectangles. Bounds of the occupied cells, not empty canvas
  padding, determine spawn mass, drag, tipping leverage and world-edge clamping. Mass stays fixed
  after spawn; the other bounds follow the active frame. The collision solver treats a compound
  shape as one contact per body pair per iteration, rather than applying a separate impulse for each rectangle.
- **Contacts are solved iteratively.** Small resting overlaps are allowed, and a spatial grid narrows
  the candidate pairs. This helps stacks and simultaneous contacts settle without testing every
  object against every other object. Overlap beyond the allowed slop is corrected even for a
  separating pair, but a normal velocity impulse is applied only while the pair is approaching.
- **Static friction also corrects displacement.** The solver takes back horizontal movement that
  friction cancels during a step, so sufficient grip prevents slow creeping under a steady push.
- **Movement and support affect each other.** Walking uses traction-limited forces; jump push-offs
  use bounded impulses relative to the support. Movable supports receive the opposite reaction,
  and kinematic platforms carry riders through ordinary contact response rather than teleporting them.
  A running surface adds its conveyor velocity to the body's own carry velocity, so grips and
  contacts can use the same mechanism for moving platforms and running ropes.
- **Dynamic supports use their actual horizontal displacement as a reference.** Contact friction can
  alter a dynamic support's velocity during the solver step, so the support's measured motion, not
  its instantaneous velocity, determines how its rider moves relative to it. Collision corrections
  are excluded from that measurement; static and kinematic supports use their prescribed velocity.
- **Balance uses support, not any overlap.** An overhanging body tips toward the unsupported side;
  the player has a small extra ledge tolerance. A body can bridge more than one support.
- **Media are separate from contact friction.** Buoyancy and quadratic drag act continuously through
  the force accumulator; an active motor is not independently scaled by the medium. Flow is the
  medium's velocity, not a separate push applied to each object. Air is the fallback; a qualifying
  overlapping volume can replace it if its density is at least that of air. The densest such volume
  wins, with the first placed winning a tie. The forces scale with the body's collision-area overlap,
  avoiding a sudden full-strength change at a boundary. Same-material volumes are assumed not to
  overlap one another. The model does not add the inertia of surrounding fluid to a moving body.
- **The player chooses when to grip.** Climbing and hanging are deliberate input-driven actions,
  with friction-limited grip and a short re-grab block after release. Up and Jump are distinct
  actions; movement restrictions can come from carried equipment.
- **Air control does not press into immovable walls.** While airborne and not gripping or swimming,
  the horizontal motor cannot push into an immovable side contact. Steering away, impact friction,
  movable objects and wall jumps retain their usual behavior.
- **Stance is separate from the displayed pose.** The player chooses an upright or compact stance;
  the current situation resolves it into the appropriate ground, grip, swim or airborne artwork.
  This keeps visual poses from becoming independent movement states.
- **Swimming is an active movement mode, not a replacement for medium physics.** Directional input
  engages it in a suitable medium, while grounding and gripping take priority. Buoyancy and drag can
  still affect the player without active swimming; wall jumping is unavailable while swimming.
- **Damage and recovery are shared outcomes.** A surviving hazard hit or hard landing starts the
  player's recovery window; fatal damage uses death feedback instead. A hazard still in contact when
  protection ends can hurt again. Ordinary dynamic objects can opt into impact damage; thrown
  objects retain their own flight and reuse rules. A stomp requires an approach from above: solid
  hazards use bottom-contact impact speed, while passable hazards use relative downward speed.
  Timed hazards are not killable; static, dynamic and kinematic hazards can be.

## Browser and rendering

- **The game loop is independent of Blazor rendering.** C# owns game state and rules; browser
  adapters handle input, Canvas, sound and storage. This keeps the core testable without a browser.
- **Touch is a browser input adapter, not a gameplay mode.** On touch-capable or coarse-pointer
  devices, an isolated transparent overlay synthesizes the active preset's movement, Jump, Action1,
  Action2 and gear-ring codes, plus Escape, through the existing key callbacks. Jump has its own zone,
  separate from Action1 and Action2. C# supplies codes at startup and on preset changes; no new
  bindings, game rules or `InputState` changes are introduced. Per-control pointer capture supports
  simultaneous holds; cancellation, capture loss, focus loss and disposal release keys. Keyboard and
  touch ownership are kept separate. Only touch devices fit the canvas and overlay to the visual
  viewport with letterboxing.
- **Touch handedness is independent of key bindings.** `TouchLayout` selects the D-pad side:
  `Left` by default, or `Right`. A small side-flip button changes and saves it through the same
  browser save as other interface choices, without changing the selected preset. Legacy saves
  without the layout field retain the default.
- **World lighting does not alter the interface.** Lighting is composited over the world, then the
  screen-space interface is drawn separately.
- **Lighting rules live in C#.** World-cell light contributions and shadows are resolved before
  drawing; JavaScript rasterizes the resulting mask. Gate daylight and emitted sprite light have
  distinct roles, and neither changes collision geometry.
- **The camera follows a target, not a hard-coded player.** Its occupied collision bounds ignore
  empty canvas padding. A dead zone avoids recentering on every movement; world bounds prevent
  scrolling beyond a larger world and center a smaller one.
- **Only visible artwork is built for drawing.** Physics and world state continue independently of
  viewport culling. Drawing data crosses the browser boundary in flattened arrays to limit per-frame
  interop overhead.
- **Draw order follows object kind, not motion mode.** Changing a pickup from static to dynamic, for
  example, does not change its rendering rank. Pure decorations live outside the physics collection;
  carried equipment is drawn immediately in front of or behind the player according to pose.

## Assets and world flow

- **Worlds and sprites are text assets.** An object grid supplies the world's dimensions and uses
  single-cell markers for placements. Shared libraries and sprites can be overridden locally; exact
  syntax belongs in the [asset format](AssetFormat.md).
- **Parallax art may be shared explicitly.** A world selects either a complete shared set or its own
  local files; its palette, empty character and parallax settings still control their appearance.
- **World selection uses an authored catalog.** It can present metadata without loading every
  playable world, and worlds omitted from the visible list do not need to be removed from assets.
- **Portals connect sub-worlds within a run.** Visited sub-worlds retain their state, and player
  progress is carried between them. The destination uses an authored entry point rather than
  inferring a return portal. Arrival overlaps are recorded so a portal cannot immediately send the
  player back; it can fire again after the player leaves. Sub-worlds use their own object files and
  inherit the main world's settings and assets.
- **Links are resolved when the world loads.** A switch has one link name and may drive multiple
  targets; duplicate switches, missing targets and orphaned linked targets fail loading. This keeps
  switch operations explicit and catches mismatches before play.
- **Appearance and behavior are composed from data.** Sprite clips, animation and optional
  capabilities can be reused by placements with different materials or behavior. `Span` expresses
  the desired length in cells, not a repetition count. Climbable and hangable are placement
  capabilities rather than dedicated ladder or rope types; climb style selects artwork, not physics.
- **Movement animation can follow travel rather than time.** A travel-driven clip measures movement
  relative to the surface or medium involved, keeping the artwork in step as speed changes. Clips
  without a travel source can use their time-based setting instead.
- **Object removal is deferred.** Interactions queue removals, which the loop applies after each
  physics substep and after an action that can queue one, so iteration does not mutate the collection
  it is examining.
- **Stateful objects share a mechanism.** Gates, switches, devices, flow zones and timed hazards
  use the same on/off and timer model. Automatic switch changes do not operate linked targets, and
  automatic gate closure does not perform the manual obstruction check.
- **Actions have an explicit priority.** A fresh Action1 press tries a switch, a matching key gate,
  healing, a light toggle and a throw in that order. This avoids triggering several actions on one
  press; held equipment input has its own handling.

## Feedback and persistence

- **Sound is data-driven and synthesized.** Events name sounds in a library; an omitted or unknown
  sound does not trigger a hard-coded substitute. Audio initializes as soon as global volume settings
  are known, before catalog and interface assets load, and immediately attempts playback activation.
  When browser policy requires a gesture, capture-phase keyboard, pointer and touch listeners retry
  directly, without a .NET round-trip. The same path recovers suspended or interrupted contexts;
  touch controls are configured only after audio initialization. Player movement sounds can follow
  pose animation.
- **Player event effects follow the player.** Pickup effects can instead remain at their placement
  when configured as persistent markers. Death and completion use a fixed delay; portal entry and
  arrival wait only when the corresponding player effect is configured. These delays are independent
  of effect and sound duration.
- **The extra-life HUD pulse reuses the reward effect.** An actual active extra-life effect
  following the current player supplies the Lives value's tint and timing. There is no separate HUD
  timer; a world without that optional effect has no pulse.
- **Progress is local to the browser when storage is available.** The run remains separate from the
  saved world-selection progress and interface choices. This lets play continue in memory when
  browser storage is unavailable. The save is versioned; unreadable or unsupported data is logged
  and protected from overwrite for the session. Presets are saved by stable identifier rather than
  display name or list position.
