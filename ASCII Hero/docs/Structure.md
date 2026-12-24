# ASCII Hero — Program structure

This document describes how AsciiHero is put together: its components, their responsibilities, and
the key flows that tie them together at runtime. It is a companion to
[Architecture.md](Architecture.md) (architectural rules and rationale) and
[AssetFormat.md](AssetFormat.md) (file format reference) - this document instead focuses on "what
exists and how it fits together."

## Solution layout

The solution has three projects:

- **ASCII Hero** - the Blazor Web App host. Serves the page shell, handles server-side prerendering,
  and hosts the WebAssembly runtime. Contains almost no game logic itself.
- **ASCII Hero.Client** - the Blazor WebAssembly client project. Contains all game code, static
  assets (sprites, worlds, fonts), and the small amount of JavaScript interop the game needs. The
  entire game runs client-side inside this project once the page loads.
- **ASCII Hero.Tests** - MSTest unit tests for browser-independent game code in `ASCII Hero.Client`.
  Not part of the shipped game; test folders mirror the `Game/` subsystem folders. Its disk asset
  provider checks paths with case-sensitive matching so shipped-world loading tests catch
  hosting-only filename and folder casing errors even on Windows.

All gameplay code lives under `ASCII Hero.Client/Game/`, organized into one folder per subsystem,
described below in roughly the order data flows through them at startup and each frame.

### Deployment

The `ASCII Hero` host project is used for local development only (F5 debugging, server-side
prerendering, the Edge app-mode launch helper in its `Program.cs`). For public distribution, `ASCII
Hero.Client` is published standalone as a pure static Blazor WebAssembly site - no server, no
prerendering - using its own `wwwroot/index.html` (separate from the host's `App.razor`, with a
`base href` matching the GitHub Pages sub-path) and a `RootComponents` registration added to the
client's `Program.cs`. A GitHub Actions workflow (`.github/workflows/deploy-gh-pages.yml`) selects
the .NET 10 SDK, restores the WebAssembly workload needed for AOT, and publishes this standalone
build to GitHub Pages on every push to `master`. AOT only applies to this Release publish, so
performance is measured there, not in F5 (see Architecture.md, "Build and performance"). The
world-selection screen displays the client project's version and, when available, a short commit ID.

Start-up shows a green "Loading..." message throughout: first from `index.html`, then (once
`Home.razor` mounts) from an overlay in `Home.razor` that stays until `GameLoop.StartAsync` has
fetched the start-up assets and the menu is ready.

## Asset reference pages

Five standalone pages in `ASCII Hero.Client/wwwroot/Assets/Global/` help with browsing and designing
assets:

- **`SpriteLibrary.htm`** - visual catalog of sprites and their main variants.
- **`MaterialLibrary.htm`** - materials with horizontal and vertical samples.
- **`ColorPalette.htm`** - available colors and their codes.
- **`SoundLibrary.htm`** - sound catalog with playback and temporary parameter editing.
- **`InterfaceColors.htm`** - interface themes and menu/HUD color examples.

They work offline and are separate from the game runtime. Refresh instructions are in
[tools/asset-reference](../../tools/asset-reference/README.md).

## Subsystems

### Assets

Everything to do with reading the plain-text asset format (sprites, worlds, palettes, materials)
from disk/HTTP into in-memory game objects.

- **`IAssetFileProvider`** - fetches raw file text by relative path, returning null for a missing
  file (404); any other failed request throws an error naming the file, so a failed download never
  silently falls back to a global default. Implemented by `HttpAssetFileProvider`, which reads
  static files served from `wwwroot/Assets` over HTTP, since Blazor WebAssembly has no direct
  filesystem access. Given a manifest path it first reads `Assets/manifest.txt` (a list of every
  asset file, written by the deploy workflow when publishing) and treats unlisted files as absent
  without requesting them, so a published site makes no failing requests for optional files; with no
  manifest (local runs) every file is requested. Kept behind this interface so no other
  asset-loading code depends directly on `HttpClient`.
- **`IniDocument`** - a minimal hand-rolled parser for the ".ini"-style files used throughout the
  asset format (`[Section]` headers, `Key = Value` lines, `;` comments, quoted values). Not a
  general-purpose INI parser, only what the asset format actually needs.
- **`AssetTextReader`** - the low-level parser for grid-shaped layer files (`_characters.txt`,
  `_foregroundcolors.txt`, etc.): splits multi-frame content on `//end` separators, infers frame
  dimensions from content, and pads missing/short rows and columns with the asset's empty-char
  marker. Knows nothing about folders or the Global/World fallback rule.
- **`AssetPathResolver`** - resolves which folder (`Worlds/{WorldName}/Sprites/{Asset}` or
  `Global/Sprites/{Asset}`) a sprite's files should be read from, applying the "world-local folder
  overrides global" rule: presence of a world-local settings file is itself the override signal, no
  explicit flag needed. An asset name may include a group folder (`Group/Variant`); its files are
  then prefixed with the last segment only (`GetFileStem`). This resolution is per asset name, so a
  world overriding one sprite (e.g. an ice world's own winter-clothed `Player` reskin) still falls
  back to `Global/Sprites/` for every other sprite it uses.
- **`ColorPalette`** - the resolved single-character color code -> CSS color lookup, merging a
  world's own optional `ColorPalette.ini` over `Global/ColorPalette.ini`.
- **`InterfaceColors`** - the interface colors from `Global/InterfaceColors.ini`: `ColorTints`
  (Dark/Normal/Light) for Green/Amber/Red/Blue/White, the active `Interface` tints chosen by
  `[Defaults] Foreground`, and `Background`. Loaded once in `GameLoop.StartAsync` (which also sets
  `GlyphBuilder.DefaultForeColor`) and passed to the HUD/overlay widgets, `WorldSelectRenderer` and
  `WorldLoadingRenderer`; `GameLoop` picks the end-screen tints itself. Separate from
  `ColorPalette`, which is for world/sprite assets only. Missing values fall back to green on black
  (`InterfaceColors.Fallback`).
- **`MaterialLibrary`** - the resolved material-name -> `Material` (`Density`, `Friction`,
  `Restitution`, optional `ForegroundColor`/`BackgroundColor`/ `Character`) lookup, merging a
  world's own optional `MaterialLibrary.ini` over `Global/MaterialLibrary.ini`. A body with no
  material at all (a sprite with no `DefaultMaterial`) resolves to a zeroed `Material.Undefined`
  fallback; a material name that is set but not defined is rejected by `World2D.LoadAsync` as a load
  error (checked via `MaterialLibrary.Contains`).
- **`IniOverrideLoader`** - the shared Global-then-World ini load/merge routine used by both
  `ColorPalette` and `MaterialLibrary` (and any future asset needing the same fallback rule): reads
  `Global/{file}`, then merges an optional `Worlds/{WorldName}/{file}` over it via a caller-supplied
  projection, so both classes differ only in how they turn a parsed `IniDocument` into their own
  dictionary entries.
- **`IniValueParser`** - shared parsing helpers (`ParseEmptyChar`, `ParseOptionalChar`,
  `ParseColorCode`/`ParseBackColorCode`, `ParseDouble`/`TryParseDouble`, `TryParseInt`) for the
  small ini value shapes repeated across `SpriteLoader`, `WorldCatalog`, and `World2D`'s
  settings.ini/objects.ini parsing, keeping a single culture-invariant, consistently-named
  implementation of each.
- **`SpriteLoader`** - loads one sprite asset's settings and requested clips into a `SpriteAsset`,
  combining `AssetPathResolver` (folder resolution) and `AssetTextReader` (grid parsing) into the
  one loading path reused by every sprite-backed object (player, platforms, hazards, collectables
  alike) and the gear UI. `World2D.LoadAsync` adds each asset named in `Global/Settings.ini`
  `[Gear]`, requesting its `icon` clip, to the same per-asset clip union it collects for world
  placements, so each gear icon is loaded once and shared by the HUD box and ring. Non-player assets
  load first; assets referenced by `Kind = Player` then use the explicit `LoadPlayerAsync` entry
  point. Without explicit `[Poses]`, it supplies the seven canonical movement poses and matching
  folders, plus optional `climb_shimmy` artwork in Climb. Equipment metadata supplies
  `PlayerArtwork` families and equipment-stem folder names; bounded movement/facing character-file
  probes discover selective overrides before spawning. Missing overrides reuse normal art; missing
  required player art and malformed existing overrides fail loading. No listing or runtime I/O is
  involved. Explicit poses and folder rules remain supported. An asset's optional `[ClipFolders]`
  section (see docs/AssetFormat.md §2.7) lets a busy multi-pose asset (e.g. `Player`) group its
  clips' files into per-pose subfolders instead of one flat folder - purely a file-layout
  convenience, invisible to every other caller/consumer of a loaded clip. A clip with a `TintColor`
  but no `_characters.txt` loads as one blank cell (a glow-only effect, e.g. an enemy's `hurt`); any
  other clip without one fails to load. Optional `_light.txt` masks have independent dimensions but
  strictly matching frame counts; spaces/digits decode once into per-frame light strengths. Sprite
  `[Light] OffsetX/Y` positions every clip's mask without changing the character grid or physics
  footprint; `[Light.{clipName}] OffsetX/Y` overrides them per clip (`SpriteClip.LightOffsetX/Y`,
  read through `SpriteAsset.LightOffsetXFor/YFor`). `[Light] OriginX/Y` and the per-clip
  `[Light.{clipName}] OriginX/Y` work the same way (`SpriteClip.LightOriginX/Y`, read through
  `SpriteAsset.LightOriginXFor/YFor`). `[Light] VerticalSmoothing` strictly parses a facing list and resolves each clip's
  final facing suffix to a boolean; unsuffixed clips remain off and `[Light.{clipName}]` smoothing
  overrides are rejected.
- **`EquipmentDefinition` / `ResourceDefinition` / `HealingDefinition` / `ThrustDefinition` /
  `LightSourceDefinition`** - parse sprite-authored equipment, resources, healing, continuous thrust
  and toggleable lights. Equipment clips are loaded with the sprite as `{state}_carried_{facing}`,
  using `InactiveClip`, `ActiveClip`, and optional `EmptyCarriedClip` (otherwise the resource's
  `EmptyClip`) as state names. World loading checks player poses. Healing requires a resource;
  thrust and light require equipment and a resource. Light additionally requires an empty world clip
  and active carried family; its `WorldOnClip` loads automatically. The three use capabilities are
  mutually exclusive.
- **`SpriteAsset` / `SpriteClip` / `SpriteFrame`** - the in-memory result of loading, and the game's
  one representation of "what a game object looks like": a `SpriteAsset` is one named asset (e.g.
  `Player`, `Ball`) holding every clip it defines (e.g. `walk_idle`, `walk_left`) plus asset-wide
  metadata (its own empty-char, default colors, optional pose/facing map). A `SpriteClip` is one
  named clip, holding one or more `SpriteFrame`s in sequence plus resolved animation timing
  (duration, loop mode, default start frame), optional spawn material default, and its tile axis
  (from `[Layout.{clip}]`, falling back to `[Layout]`). A `SpriteFrame` is the actual drawable/
  collidable unit - parallel `Chars`/`Fore`/`Back` grids, plus an optional independently sized
  `Light` strength grid. Artwork is consumed directly by `WorldRenderer` (for its glyphs) and
  `CollisionSystem`/`Body2D` (for its silhouette/material lookup). A `Body2D` holds a reference to
  its `SpriteAsset` plus its currently-active clip/frame index rather than copying frame data, so
  many placements of the same asset (e.g. many identical platform tiles) share the one loaded
  `SpriteAsset`.
- **`SpriteFrameTiler`** - repeats a tileable frame along its declared axis to fill a placement's
  `Span` exactly. Optional section lengths preserve fixed ends and repeat the middle of the artwork
  and independently sized light mask; ordinary tiling leaves the mask anchored. The same rules apply
  at spawn, on animation frame changes, and to gate closed-collision frames.
- **`SpriteComponentComposer`** - combines a static middle clip and optional start/end clips into
  one sectioned sprite, normalizing each source's empty and material markers. `World2D.LoadAsync`
  collects all component clips in its asset cache and shares the composed asset among placements of
  the same section; the tiler then sizes the result and normal body/render/collision rules apply.
- **`SyntheticSpriteFactory`** - builds a one-clip, one-frame `SpriteAsset` in memory from a
  material name/glyph/width/height, for "materials-only" world objects (see docs/AssetFormat.md
  §3.4) that name a `Material`+`Width`+ `Height` instead of an `Asset`+`Clip`. Lets
  `World2D.LoadAsync` feed such a placement into the exact same `Body2D`/`CollisionShapeBuilder`/
  `WorldRenderer` path as any sprite-backed object, with no sprite files authored on disk.
- **`WorldSummary` / `WorldCatalog`** - lightweight, non-gameplay metadata for the world-selection
  screen: a world's `Title` and its fixed 16x8, optionally animated thumbnail art (see
  docs/AssetFormat.md §3.1/§3.2), loaded without loading the rest of that world's playable
  `World2D`. `WorldCatalog` lists the visible worlds from `Global/Worlds.ini` (§4.6) - Blazor
  WebAssembly has no way to list `wwwroot`'s directory contents at runtime, so (like `[Stances]`)
  this is an authored list rather than one inferred from the filesystem. Nested world identifiers
  are relative paths; their asset filenames use the last path segment.
- **`FrameAnimator`** - the single frame-stepping rule for multi-frame clips (`Loop` wraps, `Once`
  holds on the end frame, `PingPong` bounces, `Off` and single frames never step; `Reverse` and a
  PingPong start on an end frame set the initial direction). Its owner adds progress (seconds, or
  cells travelled) and calls `TryStep` while enough has built up. Shared by `Body2D` sprite
  animation, the `WorldSummary` thumbnail and the `ParallaxLayer`, so all three animate identically.

### World

The live game state and the entity types that make it up.

- **`World2D`** (runtime state in `World2D.cs`; `LoadAsync`, placement spawning and switch-link
  resolution in the partial `World2D.Loading.cs`)
  - holds everything that makes up the current game state: the player, every other body in one
    generic `Objects` list, the purely visual decoration placements in a separate `Decorations`
    list, the background layer, the optional parallax layer (`Parallax`, a `ParallaxLayer`: one
    repeating tile of one or more `ParallaxFrame`s with precomputed colors, an optional backdrop
    color, a scroll `Speed`, a steady `Drift` and sprite-style animation settings; its `Advance`
    moves the drift and steps the animation through a `FrameAnimator`). `LoadParallaxLayer` loads
    and validates either the default tile or the world's time-of-day variants - exactly day and
    night, or all of dawn/day/dusk/night (`_parallax_{variant}_*`, `[Parallax.{Variant}]` overriding
    `[Parallax]` key by key; a default tile next to them is ignored) - but keeps only the one picked
    by `[Parallax] Clip` - for `Auto`, the default tile or the `TimeOfDaySchedule`
    (`Global/Settings.ini` `[TimeOfDay]`) period of the local hour from `LoadAsync`'s optional
    `TimeProvider` (the system clock by default); sub-worlds never have one), the resolved color
    palette, the resolved material library (`Materials`), gravity, world dimensions, and which body
    the camera should follow. `World2D.LoadAsync` is the world loader: it reads a world's settings,
    background, and object-placement files, resolves each placement's sprite and concrete body type,
    resolves each spawned body's `Density`/`Friction`/`Restitution` from its material (placement
    `Material` takes precedence over the initial clip's default, then the sprite default; later clip
    changes do not change the material). A placement can also override the resulting `Restitution`
    via `Restitution`. It computes `Mass` from the resolved `Density` and the body's spawn footprint
    (fixed afterwards, independent of pose changes), and assembles the finished world. Its object
    stage is split into helpers: `CollectClipNamesByAsset` (pre-scan of the union of clips per
    sprite asset), `ResolveSprite` (asset or materials-only sprite), `SpawnPlacement`/`SpawnPlayer`
    (body per `Kind`), `ApplyMaterial`, `ReadConveyorVelocity` and `ReadPatrolRoute` with
    `ConfigureDynamicPatrol`/`ConfigureKinematicPatrol`. Every key is read through the private
    `ObjectSection` reader, which applies the shared default/error rules. Also owns deferred removal
    (`QueueRemoval`/`ApplyPendingRemovals`), so nothing mutates the `Objects` list mid-iteration.
    Playerless worlds omit the unnamed player placement and set `CameraTarget = true` on another
    physics body. A null `Player.Sprite` identifies an unspawned player, which is not added to
    `Objects`. Ordinary physics and animation continue without player input, equipment, actions or
    the player HUD; Escape/exit and debug overlays remain available. `[World] HUD = false` hides all
    player, gear and timer boxes and prevents opening the gear wheel; other gear actions and the timer
    remain active. HUD visibility does not affect timer validity: a main world needs a player to set
    a timer, but a playerless sub-world can inherit one. There is no separate mode.
- **`WorldTimer`** - optional countdown loaded by `World2D.LoadAsync` from `[World] Timer` after
  strict `mm:ss` validation. Tracks duration, remaining/elapsed gameplay seconds and expiry, and
  formats remaining time with leading zeros and whole-second ceiling. `GameLoop` retains the main
  world's timer for the run, independent of respawns and active sub-world switches.
- **`Body2D`** (per-frame contact sets and step-displacement/friction-undo tracking are grouped at
  the end of `Body2D.cs`) - the base class for anything living in the world at a floating-point
  position, backed by a loaded sprite frame. Derives its size and collision shape once from the
  active frame's actual (non-empty) glyph data, handles animation frame advancement and pose/facing
  switching, and exposes the per-instance `IsPassable`/`IsClimbable`/`IsHangable` flags that let any
  static placement opt into those behaviors without a dedicated subclass, plus `ConveyorVelocity` (a
  moving surface on a body that stays put, e.g. a conveyor or running rope) and `GetCarryVelocity()`
  (own `Velocity` + `ConveyorVelocity`, the speed something held onto or resting on the body is
  carried at; also used by `GetSurfaceVelocityX` and as a solid's collision velocity).
- **Concrete body types**, all deriving from `Body2D`:
  - `Player2D` - the player-controlled character; implements the mover, gravity, collector, and
    killer capabilities (below), plus the climbing (`IClimberBody`) and hanging (`IHangerBody`)
    capabilities (see Physics below), plus `IPosedBody` (its `UpdatePose()` resolves pose and facing
    from its own state, called explicitly by `PhysicsSystem.Step` rather than through the generic
    per-frame dispatch below) and `IMotorBody` (its locomotion "motor" force, computed each frame by
    `PhysicsSystem. UpdateMotorForce` - see Physics below). Nothing here is player-specific - all of
    these are ordinary capability interfaces any future body (e.g. a climbing/hanging hazard) could
    implement the same way.
  - `StaticObject2D` - solid, static terrain (platforms, walls, scenery).
  - `Decoration2D` (abstract) with `BackgroundDecoration2D` and `ForegroundDecoration2D` - purely
    visual placements (`Kind = BackgroundDecoration`/`ForegroundDecoration`) kept in
    `World2D.Decorations` instead of `Objects`, so physics and collision never see them.
    `AnimationSystem` animates them, `LightingRenderer` collects their emitted light and
    `WorldRenderer` draws them first or last among the world objects. They cannot be linked.
  - `TwoStateObject2D` - a `StaticObject2D` with an off/on state that swaps between two clips of its
    sprite (`Clip` / `ClipWhenOn`) via `SetState`; subclasses react in `OnStateChanged`. An optional
    timer (`OnSeconds`/`OffSeconds`) toggles it by itself: `AnimationSystem.Update` calls `Tick` on
    every two-state object each frame (not while a death or world end is pending). Without an off
    clip it is drawn as nothing while off (`IsHidden`, skipped by `WorldRenderer`). Five subclasses:
    `Gate2D` (door/hatch: collision changes immediately; a single one-shot clip plays toward either
    state endpoint, or a separate one-shot open clip plays backwards on closing; operated by a key
    `Lock` via `World2D.TryOperateGate` or driven by a switch through `Link`). Optional
    `OpenDirection` changes the animation anchor while the authored closed position stays fixed;
    closing collision and key reach use the closed shape.
    `LightDirection`/`LightDepth`/`LightStrength` define a beam adjacent to that closed shape;
    optional `LightAngleTop`/`Bottom` or `LightAngleLeft`/`Right` steer its edges independently.
    `LightingRenderer` scales it by the currently displayed opening frame. Both operations check the
    closed gate shape for solid moving bodies; `Switch2D.Operate` refuses the whole operation if any
    linked gate is blocked, `Switch2D` (button/lever: toggles, or only turns on if `Latching`, and
    pushes the state to all its `Targets`; operated via `World2D.TryOperateSwitch`), `Device2D` (a
    machine-like object - fan, lamp - that swaps its off/on clip; a conveyor surface, e.g. a rope,
    only moves while on, or always when unlinked) and `FlowZone2D` (a passable medium volume -
    water, air - whose medium flows in a `FlowDirection` at a `FlowSpeed` while on) and
    `TimedHazard2D` (an `IHazardBody` whose `IsHarmful` is true only while on, e.g. a retracting
    spike).
  - `ILinkTarget` - capability of an object a switch can drive (`LinkName`, `SetState`), implemented
    by `Gate2D`, `Device2D`, `FlowZone2D`, `LightingArea2D` and `KinematicObject2D` (which stops
    while off). `World2D.ResolveLinks` enforces one-switch-to-many-targets `Link` matching at load
    time.
  - `Key2D` - a `Collectable2D` that carries the key's `LockName`.
  - `StaticHazard2D` - a non-moving hazard (e.g. spikes) that can optionally be "killable" and can
    trigger a cosmetic effect on contact.
  - `KinematicHazard2D` - a `KinematicObject2D` that is also a hazard (e.g. a saw blade or laser);
    reuses all kinematic motion/patrol behavior and adds the same optional killable/effect
    capabilities as `StaticHazard2D`.
  - `DynamicObject2D` - a non-player object driven by velocity and, optionally, gravity, bouncing
    off world bounds/platforms according to its restitution (e.g. the bouncing ball).
  - `KinematicObject2D` - an immovable (`IsImmovable`, `MotionMode.Kinematic`) body (e.g. a moving
    platform) that still implements `IPhysicsBody` with a real, self-driven `Velocity` - a
    "kinematic body" in the usual physics-engine sense: it drives its own prescribed motion every
    frame via `Move(deltaSeconds)` (never gravity/force integration), and other bodies collide
    against/are carried by it, but it is never itself pushed, bounced, or halted by anything it
    touches (see `CollisionSystem` and `Body2D.IsImmovable`). Supports independent optional per-axis
    back-and-forth patrol (`PatrolMinX`/`PatrolMaxX`/`PatrolSpeedX`,
    `PatrolMinY`/`PatrolMaxY`/`PatrolSpeedY` - either, both, or neither axis may be configured) at a
    prescribed velocity that eases to rest at each route end
    (`PhysicsConstants.KinematicPlatformAcceleration`) - a distinct scheme from `IPatrolBody`'s
    force-based, gravity-integrated patrol used by `DynamicHazard2D`.
  - `DynamicHazard2D` - an AI-controlled hazard that moves and collides exactly like a
    `DynamicObject2D`; optionally patrols back and forth independently on the X and/or Y axis via
    `IPatrolBody` (see below - a body configured with both axes patrols diagonally), and implements
    `IPosedBody` to face (and animate through) its sprite's directional clips (e.g.
    `move_left`/`move_right`). An optional attacker detects the player and chases outside its patrol
    bounds, aiming its centre at the top-centre of the player's head while detection and retreat use
    centre-to-centre distances. After the player escapes, the existing patrol motor brings each axis
    back toward its route. `PhysicsSystem` updates pursuit before the motor computes forces; collisions and force caps remain
    in effect.
  - `Collectable2D` - an item whose `MotionMode` is Static by default, Dynamic (it falls and
    settles, can sleep) with an optional `Motion = Dynamic` placement key, or `Attached` while held
    in a `Gear2D` slot. Its `Type` determines what happens when a collector touches it
    (`CollectableType`: `Ring`/`Diamond`/`Checkpoint`/`WorldEnd`/`Key`/ `Container`/`Resource`, set
    from the placement's optional `Type` ini key; absent = inert) - see
    `InteractionHandler.OnCollected`. `ItemResource` retains each item's remaining resource.
    Matching one-shot supplies refill a carried item with matching `ResourceType` and room; resource
    gear slots hold at most one item. An item is one instance for its whole life and lives in
    exactly one place, `World.Objects` or a gear slot (`Gear2D.Add` calls `Attach`).
    `InteractionHandler.TryUseHealing` uses the selected container's healing capability and spends
    only what is needed; gear without a `ResourceType` drops when depleted by use, while refillable
    gear stays carried. A usable pickup swaps out a carried empty container in the same slot at the
    pickup location. Action2 invokes `World2D.TryDropContainer` for selected resource gear,
    refillable or not. Before measuring the drop footprint, `ShowWorldClip` retains the player's
    resolved facing and selects an optional `{worldClip}_idle/left/right` variant, falling back to
    the direction-independent base clip. `SpriteLoader` discovers these optional equipment world
    variants alongside light-on and empty variants. Retained facing survives loose state changes.
    Drop positioning centers the full world artwork rectangle; carried-only alignment padding is not
    reused. `Drop` makes the item Dynamic and sets `IsAwaitingSeparation` to prevent immediate
    pickup. Dropped items keep the collectable draw rank (behind the player). These world objects
    survive cached sub-world transitions. An equipped collectable with thrust consumes resource
    while action is held; its use sound is queued once at activation. `World2D.TryToggleLight`
    handles a fresh Action1 press for light-capable equipment. `Collectable2D.IsLightOn` belongs to
    the item: a drop preserves it, selecting another gear slot extinguishes it, and picking it up
    into an unselected slot also extinguishes it. World loading initializes equipment placement
    `Facing` (Idle by default) through `ShowWorldClip`; light collectables initialize `InitialState`
    (Off by default) through `SetLightOn`. `PhysicsSystem.Step` calls `World2D.TickLights` before
    integration: loose and equipped lit items consume once per simulation substep; queued pickups,
    hidden inventory items and frozen transitions do not. Depletion extinguishes the light and uses
    the normal resource retention/drop rules. Refillable depletion retains the item and its
    restrictions, displaying its facing-specific empty carried clip. Equipment permissions gate
    movement; `Player2D.UpdatePose` keeps canonical movement poses and uses
    `SpriteAsset.GetPlayerClipName` to choose an exact `PlayerArtwork` override or normal artwork.
    Legacy explicit pose replacements remain supported. `Player2D.UpdateAttachedEquipment` selects
    the carried clip by facing and places it at the player's position. Blank cells in the artwork
    provide visual alignment, while `DrawInFront` poses determine its draw order. `AnimationSystem`
    animates it and `WorldRenderer` draws it immediately before or after the player, without
    collision. `Checkpoint`/`WorldEnd` typically set `EffectPersists = true` so their pickup effect
    clip remains in the removed collectable's place as a permanent "already used" marker: a passable
    `StaticObject2D` (see `InteractionHandler.SpawnEffect`), the same way a killed hazard can stay
    behind as remains (see `IKillableBody.Defeat`: the killed hazard itself stays as harmless,
    passable remains; a defeated kinematic hazard becomes Static and a defeated `DynamicHazard2D`
    keeps falling).
  - `EffectInstance2D` - a purely cosmetic, non-collidable body that plays a short visual effect
    clip (a pickup fade, a hurt flash) and then self-removes. An effect may follow a target body
    (the player's own effects always do), staying at its clip's offset and optionally tinting the
    target.
  - **Capability interfaces** - behavior is selected by interface, never by concrete type; a system
    that needs to act on "any body that can X" checks one of these instead. Some are bare markers
    (no state, just identity); others carry real per-instance state:
  - `IPhysicsBody` - participates in physics integration and collision (position, velocity, size,
    grounded state, collision shape).
  - `IGravityAffected` - marks a force-integrated dynamic body and exposes its `GravityAffected`
    toggle, which defaults to true. Kinematic bodies omit the capability because prescribed motion
    controls them.
  - `IMediumAffected` - can optionally opt out of ambient-medium buoyancy/ drag via a
    `MediumAffected` flag. Every `Body2D` still has its `CurrentMedium` resolved and exposed each
    frame regardless (see `PhysicsSystem` below) - only the force application itself is gated on
    this capability.
  - `IPatrolBody` - patrols back and forth independently on the X and/or Y axis between
    `PatrolMinX`/`PatrolMaxX` and/or `PatrolMinY`/`PatrolMaxY` under its own mass-scaled force,
    recomputed each frame via `UpdatePatrolDirection(gravity, deltaSeconds)` and summed into
    `PhysicsSystem`'s force accumulator alongside gravity (see `DynamicHazard2D`'s `Patrol`
    placement key, docs/AssetFormat.md §3.4). A body configured with both axes patrols diagonally -
    each axis bounces between its own bounds on its own schedule. Patrol turns around once a bound
    is reached or passed, so a bumped body heads back. It also turns early when blocked: a per-axis
    timer runs while its speed toward its heading stays below `PatrolBlockedSpeedFraction` of the
    cruise speed (reset by progress), and once it reaches `PatrolBlockedTurnTime` while a contact
    sits on the heading side, the heading flips. Vertical patrol has no gravity special case:
    gravity is an ordinary force in the net sum, and `PatrolMaxForceX` (default unlimited) /
    `PatrolMaxForceY` (default 0; the "wing power") (in multiples of g) cap the patrol force per
    axis - climbing saturates the Y cap, descending needs little. Gains are per axis
    (`PatrolForceMultiplierX`/`Y`). An axis with no range holds its spawn position (column for X,
    height for Y) via a clamped spring target speed; caps only limit force and never toggle an axis.
    With `PatrolStayOnPlatform` the X range is refreshed each frame from the static/kinematic solid
    in the body's `SurfaceBottom` contacts (last range kept while airborne).
  - `IPosedBody` - resolves and applies its own sprite pose and facing once per frame via
    `UpdatePose()`, called by `PhysicsSystem` after velocity/position are integrated for the frame
    (mirroring how a body owns `IPatrolBody.UpdatePatrolDirection()` while `PhysicsSystem` only
    calls it at the right moment). `Body2D.ResolveHorizontalFacing(velocityX)` is the one shared
    rule every horizontally-facing implementer (`Player2D`, `DynamicHazard2D`) derives
    `Facing.Left`/`Right`/`Idle` from. `Player2D` faces by input intent, except swimming and thrust
    equipment's airborne pose, which follow the actual drift via `ResolveDriftFacing` (deadzone
    `GameDefaults.HorizontalFacingVelocityDeadzone`). Equipped lights retain airborne `Jump` with
    `{family}_jump_idle/left/right` artwork in the corresponding Player subfolder and normal jump
    facing. Their `{family}_walk_idle` artwork overrides only idle; normal `walk_left/right` clips
    and the canonical Walk Step sound remain in use. JetPack retains Jump and thrust drift-facing
    with `jetpack_jump_idle/left/right` artwork.
  - `IHazardBody` - damages the player on contact by its `Damage` (default 1 = a full bar); the
    actual damage is applied by `InteractionHandler.OnHazardHit`, which deducts it from
    `Player2D.Health` on the first frame of a fresh, non-fatal contact - clamped at 0; when the bar
    empties it removes one `Player2D.Lives` and sets `World2D.PendingTransition` to `Death`.
    `IsHarmful` (default true) lets a hazard stop hurting; `CollisionSystem` ignores hazards that
    are not harmful. Any body other than the player is unaffected by touching a hazard.
  - `ICollectableBody` - removed from the world on contact with a collector (marker only); see
    `Collectable2D`'s own entry above for how its `EffectPersists` can leave its pickup effect
    behind as a permanent marker (used by `Checkpoint`/`WorldEnd` in practice).
  - `ICollectorBody` - can pick up collectables on contact (e.g. the player).
  - `IKillerBody` - can hurt a killable hazard by landing on top of it (e.g. the player), taking its
    `StompDamage`; kept independent of `ICollectorBody` since the two capabilities are conceptually
    unrelated even though the player has both.
  - `IKillableBody` - can be hurt and killed by a qualifying contact; carries real state
    (`IsKillable`, `EffectPersists`, `KillImpactSpeed`) since not every instance of an
    otherwise-killable type should be killable in every placement, plus health mirroring the
    player's via `IHurtableBody` (also implemented by `Player2D`): `Health`, a post-hit safe window
    (`Recovery`, a `HitRecovery` with its own per-body duration, default
    `GameDefaults.DefaultHazardRecoverySeconds` vs the player's `DefaultPlayerRecoverySeconds`; one
    loop in `CollisionSystem.Resolve` ticks every body's) and its hurt feedback
    (`HurtEffectClipName`, which follows the hazard, and `HurtSoundName`). Damage is applied by
    `InteractionHandler.DamageHazard`; at 0 health it is removed for good.
  - `ThrowableObject2D` - a `DynamicObject2D` the player picks up into a `Gear2D` slot (by
    `GearName`) and throws with `World2D.TryThrow`; while `IsThrown` it hurts a killable hazard it
    hits at `HitSpeed` or more by its `Damage`, and when it comes to rest it lies loose again
    (`Reusable`) or is used up. A loose one and a moving hazard skip mover-pair collision entirely
    (`CollisionSystem.IgnoresMoverCollision`), so hazards walk through it.
  - `Gear2D` - not a body: one game-wide inventory slot (`Name`, loaded monochrome `IconFrame`,
    `Count`) on `Player2D.Gear`, created from `Global/Settings.ini` `[Gear]` by
    `World2D.ParseGearSlots` and carried over between worlds. `World2D.LoadAsync` loads the
    configured asset's `icon` clip through `SpriteLoader`; `Gear2D.LoadIcon` validates the one-row,
    one-to-three-cell icon and its `EmptyChar`/`^` color layers. The slot holds the picked-up
    `ThrowableObject2D` instances, `Key2D` keys and collectable gear instances themselves, and is
    always shown in the gear ring. `Player2D.SelectedGear` is the slot chosen in the gear ring, or
    the first slot until one is chosen.
  - `IEffectTrigger` - can optionally name a cosmetic effect clip (`EffectClipName`) to play on
    contact, reusing a clip already defined on that same body's own sprite asset.
    `CollisionSystem`'s private `SpawnEffect` helper can also spawn an explicit, call-site-chosen
    clip independent of `EffectClipName` - used so the player can have more than one distinct effect
    for different situations (e.g. `Player2D`'s "hurt" on non-fatal damage and its
    "checkpointreached" clip; `Player2D` is deliberately not an `IEffectTrigger`) as independent,
    possibly-overlapping `EffectInstance2D`s, rather than being limited to one fixed clip per body.
    The player's effects follow the player, and a hazard's hurt effect follows the hazard; all other
    effects stay where they were spawned.
  - `IClimberBody` - can climb an `IsClimbable` surface; carries `IsTouchingClimbable` (mere
    overlap, recomputed every frame) and `IsClimbing` (actually engaged, driven by input).
    Independent of `IHangerBody` - a body can implement either, both, or neither.
  - `IHangerBody` - can hang and shimmy laterally from an `IsHangable` surface; carries
    `IsTouchingHangable`, `IsHanging` and `IsClambering` (derived from the body's stance, not
    stored: hanging while in the compact stance - regular fully-stretched hang vs. a compact
    clamber/ shimmy pose that fits through narrower spaces). The grab/re-grab debounce after a
    jump-off or let-go is private `PhysicsSystem` state, not on the body (same for climbing).
  - `ISwimmerBody` - can swim (directional thrust, left/right/up/down) while `Body2D.CurrentMedium`
    is dense/viscous enough to swim in (see `PhysicsSystem.IsSwimmableMedium`); carries only
    `IsSwimming` (actually engaged, driven by a deliberate directional press while submerged) - no
    separate "touching" flag like `IClimberBody`/`IHangerBody`, since `CurrentMedium` is already
    resolved once per physics step for every moving body regardless, so it alone is the medium-based
    detection signal swim needs (the player movement logic at the start of `PhysicsSystem.Step`
    reads the value resolved during the previous step).
- **`Vector2D`** - the 2D vector struct used for all world-space positions and velocities. World
  coordinates are continuous cells, not pixels or integer grid indices - see Coordinate System
  below.

### Physics

- **`PhysicsSystem`** - resolves player jump/stance/pose input, applies gravity to any
  `IGravityAffected` body, computes the player's own locomotion "motor" force for walking, crawling,
  climbing, hanging and swimming (`UpdateMotorForce`, via `IMotorBody`), and integrates position
  from velocity for every `IPhysicsBody` each frame, all via one shared per-frame mass-scaled force
  accumulator (`StepMovingBodyWithForces` - gravity as `mass * world.Gravity`, plus, for any
  `IPatrolBody`, its own patrol force, and for any `IMotorBody`, its own motor force, converted to
  acceleration via `a = F / mass`, then integrated into velocity), which is numerically identical to
  a direct gravity-velocity add for a gravity-only body but is the extension point for any further
  force source. Each frame it also resolves every body's `CurrentMedium` (`ResolveCurrentMedium` -
  `Air` by default, overridden to the highest-density overlapping `Medium = true` volume's material,
  e.g. a `Water` body, or an equal-density volume such as an `Air` wind tunnel) and, for any
  `IMediumAffected` body, adds a buoyancy force (Archimedes' principle - the medium's density times
  the body's own resolved volume, opposing gravity) and a quadratic (velocity-squared) drag force
  (the medium's `Viscosity` times the body's velocity relative to the medium's flow (a
  `FlowZone2D`'s current flow, else zero) times its own magnitude, per axis, further scaled by the
  body's own frontal area facing that axis - `Size.Y` for horizontal drag, `Size.X` for vertical
  drag, the 2D analog of cross-sectional area - so a bigger body feels proportionally more drag than
  a smaller one of the same material) into the same accumulator. The player's sustained locomotion -
  walk/crawl (including its vertical motion), and hanging/shimmying from a hangable (including
  holding position against gravity, which stays on - the grip carries the weight) - is one such
  force source, all driven the same way: `Player2D` implements `IMotorBody`, and each frame
  `PhysicsSystem.UpdateMotorForce` recomputes its `MotorForce` as a proportional "motor" force (both
  axes) converging `Velocity` toward whichever walk/crawl/climb/hang/swim target velocity the
  current pose/input calls for - mirroring `IPatrolBody.PatrolForce`'s role for a patrolling hazard,
  just proportional to the remaining speed gap rather than a fixed direction, so the player still
  reaches (and then holds) the target speed promptly without overshooting or oscillating. On the
  ground the horizontal motor force is capped by the real grip (combined friction x weight - no
  extra calibration factor), so the player's own friction sets how quickly they speed up, stop and
  turn, and the equal and opposite force pushes a finite-mass support the other way. Neither
  `MotorForce` nor `PatrolForce` is scaled by the current medium; a viscous medium (e.g. `Water`)
  resists them only through the passive buoyancy/drag terms above. Ground, climb, hang and wall
  push-offs use `ApplyPushOff`: a bounded impulse toward a support-relative take-off speed, with the
  exact opposite impulse on a finite-mass support. Grip jumps additionally use combined friction and
  the existing grip-force limit over an effective push duration; wall jumps limit their upward
  impulse by friction times the outward impulse. A vertical floor jump is normal to its support, so
  needs no friction. Wall jumps require a fresh press: an overlapping side contact takes priority,
  otherwise the nearest solid collision-rectangle side within `WallJumpReachCells` is used,
  including while moving away. Climb/hang actions and ground jumping retain priority. A pending wall
  push-off is consumed by `AnimationSystem` for the jump sound even when already airborne, without
  duplicating a simultaneous airborne transition. Also resolves the player's stance - the stored,
  deliberately chosen upright/stretched (`Walk`) vs. compact (`Crawl`, shown as `Clamber` while
  hanging) choice, `Player2D.Stance`, toggled by input on the ground only and forced back to `Walk`
  whenever airborne without a climb/hang grip - and its pose, the resolved sprite state
  (`Player2D.ResolvedPose`, derived by `UpdatePose` from stance, situation and equipment: Climb,
  Hang/Clamber, Swim, or Jump while airborne, potentially replaced by an item pose). The player
  placement's optional `AllowedMovement` and equipped item's restrictions both gate controls. It
  engages climbing/hanging (via `IClimberBody`/`IHangerBody`, generically) from the previous frame's
  `IsTouchingClimbable`/`IsTouchingHangable` (set by `CollisionSystem`): climbing requires a
  deliberate up/down key press while touching a climbable surface (grabbable from any side,
  including mid-air) and while already standing (`Stance == "Walk"` - a crawling player must
  explicitly stand up first, as a separate step), and yields to landing on solid ground; while
  climbing with no Left/Right held, the horizontal motor target also pulls the player gently toward
  the climbable's horizontal centre; hanging likewise requires a deliberate grab - Up held (Up only;
  Down means "let go" while hanging) while touching a hangable surface at hand level, from the air
  or the ground - and picks the compact "clamber" pose if the stance was already `Crawl` at the
  moment of grabbing on (a crawling player grabs straight into Clamber). Without a grab, the player
  passes through a hangable. Stance changes on the ground and while hanging are driven by one
  shared, structured up/down "stance sequence": on the ground, Up always means "more upright" (Crawl
  -> Walk) and Down always means "more compact" (Walk -> Crawl); while hanging, the same keys are
  deliberately inverted to match arm position rather than screen direction - Up pulls into the
  compact `Clamber` pose (mirroring Crawl) and Down extends back out to the fully-stretched `Hang`
  pose (mirroring Walk), with a further Down from already-`Hang` meaning an explicit "let go" and
  dropping. `Up` (directional) and `Jump` (action) are always distinct inputs, never equivalent
  anywhere including the ground - see `InputState.IsUpKeyDown`/`IsJumpKeyDown` below - so a Jump
  press instead of Up/Down from `Hang` releases the grip and pushes upward while retaining lateral
  velocity (not available from `Clamber`), and a Jump press while climbing likewise lets go of the
  climbable and launches upward. Ground, climb and hang have their own progressively weaker relative
  take-off speeds; existing lateral velocity is retained. The bounded impulse can fall short when
  effort or grip is insufficient. While climbing, the vertical motor targets a fixed climb speed and
  horizontal input still applies at a slower dedicated speed so the player can step off sideways
  onto a floor or another climbable; while hanging, the grip motor aligns the hands vertically while
  allowing lateral movement at its own dedicated - and slower still while `Clambering` - speed. A
  weak grip may slip out of reach. Neither suspends gravity: the grip motor carries the weight, is
  limited by combined friction x mass x `GripStrengthPerMass`, and measures every target, grip-speed
  check and jump-off relative to the gripped body's `GetCarryVelocity()` (recorded as a
  `ContactType.Climbable`/`Hangable` contact by `CollisionSystem`, which currently discovers
  static/kinematic surfaces), so moving and running climbables/hangables carry the player. A climb's
  pose is `Climb`, or `Shimmy` when the gripped surface's `ClimbStyle` is `Shimmy` and the sprite
  declares that pose (see `Player2D.ResolveClimbPose`). Both climbing and hanging resolve their own
  dedicated poses instead of the "Jump" swap - `Climb` (whose `Facing` is resolved along the
  vertical axis instead of horizontal, since it's a vertically-moving pose - see
  `Facing`/`PoseDefinition` - so its `Idle`/`Up`/`Down` clips distinguish idle head-sway from
  actually climbing purely from whether up/down is currently held, the same role `Left`/`Right` play
  for every horizontally-moving pose) and `Hang`/`Clamber`.
- **`CollisionSystem`** - resolves axis-aligned bounding box collisions: moving bodies against solid
  static terrain, moving bodies against each other, and moving bodies against the world's own bounds
  (a contact-free safety net that clamps and reflects velocity according to restitution),
  hazard/collectable contact (a solid hazard - any moving hazard, or a static one that is not
  passable - is touched only through a solver surface contact; a passable hazard or collectable by
  overlap; climb/hang grip contacts never count; squash = the impact speed recorded for the body's
  bottom contact with the hazard reaching its `KillImpactSpeed`, which takes the killer's
  `StompDamage` off the hazard's health (a survivor bounces the killer off); a thrown
  `ThrowableObject2D` is never hurt by a hazard but hurts a killable one on a fresh contact at its
  `HitSpeed`; an ordinary dynamic object can opt into impact damage at its own speed threshold.
  A loose throwable is picked up by a collector touching it; thrown objects coming to rest land or are
  used up first. `CollisionSystem` queues a dynamic object's or throwable's `HitSound` for meaningful
  physical contacts and world-edge impacts, separately from hazard damage and before throwable landing;
  passable overlaps do not produce impact sounds; impact speeds are stored per contact side so a side hit
  never reads as a landing; detection history only; fall damage = the player's highest non-hazard
  bottom-contact impact speed this step reaching `Player2D.FallDamageImpactSpeed`, checked by
  `ResolveFallDamage` right after hazards/collectables; while `Player2D.Recovery.IsActive`
  (shared post-hit safe window, ticked down at the start of each `Resolve`) or invincibility is active,
  hazard contacts are skipped and not recorded, and fall damage is ignored. Timed pickup state on
  `Player2D` ticks per physics step, carries through portals and clears on respawn; speed boost scales
  player-controlled sustained motor targets and high jump scales jump push-off targets and the fall
  impact-speed threshold while active. `AnimationSystem` applies the player sprite's optional power-up
  tints after other effects, using their
  gameplay timers and the same tint cycle as effect clips. Tint priority is invincibility, speed boost,
  then high jump; an explicit `Normal` phase restores ordinary colors even over an earlier effect.
  What each interaction does - kills, damage
  (including fall damage via `InteractionHandler.OnHardLanding`), lives, score, rings, keys, checkpoints,
  world-end/death transitions, their sounds and effects - is applied by **`InteractionHandler`**.
  Player damage from hazards or falls queues the player's own `HurtSound` or `KillSound` according
  to survival), and any `IClimberBody`/`IHangerBody`'s `IsTouchingClimbable`/`IsTouchingHangable`
  contact against `IsClimbable`/`IsHangable` terrain. Restitution/friction used in any given
  collision response are the combined values (friction: geometric mean, restitution:
  softness-weighted average using `Hardness`, see below `RestingBounceSpeedThreshold`) of both
  contacting bodies' own resolved material properties (see `Body2D.Restitution`/`Friction` below),
  not a single one-sided or type-based value. Solid-collision response (`ResolveAgainstSolid`/
  `ResolveAgainstOtherBody`) treats the solid's own velocity (real for a kinematic body like
  `KinematicObject2D`, zero for ordinary stationary terrain) as the collision's reference frame -
  the normal-relative velocity response and friction both run on the other body's velocity relative
  to the solid, then the solid's velocity is added back - so a moving platform naturally drags a
  resting rider along via friction (more so for a grippy material, less for a slick one) using the
  exact same formulas as stationary terrain. The normal-relative response is a genuine impulse-based
  reflection (`ResolveContact`'s mass-weighted impulse, generalized to an infinite-mass second body
  for solids), and the tangential (along-surface) component is damped via real Coulomb friction
  (`ApplyCoulombFriction`) - capped by the magnitude of the normal impulse just applied at that same
  contact (`|f| <= mu * N`, expressed in velocity terms since impulses here are resolved per-frame
  rather than as a continuous force). Combined with `PhysicsSystem` integrating that velocity into
  `Position` before `Resolve` runs each frame, this carries a resting body - the player included,
  since its own horizontal velocity is force/mass-driven (see `IMotorBody` above) rather than
  overwritten from input every frame - along a moving platform on both axes with no special-casing:
  the platform-carry gap (a platform displacing farther in one frame than a body's own
  velocity-matched motion keeps up with) is closed simply by the ordinary landing-snap correction
  re-running against the platform's current (already-moved) position every frame, so no separate
  carry or re-seat mechanism is needed on either axis (see docs/Decisions.md).
  Moving-body-vs-moving-body resolution (`ResolveAgainstMover`, sharing its math with the solid case
  via the same `ResolveAgainstOtherBody`/`ResolveContact`) splits position correction by relative
  mass and resolves the along-normal velocity response via a standard 1D mass-weighted impulse,
  rather than each body independently reflecting its own velocity. When a body's own collision shape
  has several overlapping rectangles against the same other body/solid in one iteration (e.g. a head
  rect and a torso rect both touching a platform at once), `ResolveAgainstOtherBody` resolves
  exactly one physical contact that iteration, not one per overlapping rectangle: the
  most-deeply-overlapping rectangle's own axis becomes the contact normal, every other overlapping
  rectangle is re-measured along that same normal, and the worst of those depths is what actually
  gets corrected/responded to via one call to `ResolveContact`. Climbing and hanging engagement
  share one generic grip-speed gate, measured relative to the surface's `GetCarryVelocity()` (a body
  moving too fast cannot grab on, matching a jump arc's peak still needing to finish naturally
  rather than instantly catching on a passing platform or climbable/hangable); hanging additionally
  requires the body's top edge to be at or below the surface's top edge (hands at the surface's
  level, whether rising or falling), checked geometrically. An existing hang can remain within
  `HangGripReachCells` below its previously gripped surface as the force-limited motor catches or
  slips; collision applies no hang position or velocity correction. Actual overlap can still
  transfer the grip to another surface. Contacts are tracked per body as explicit `ContactType`
  flags (`SurfaceTop` `Climbable`/`Hangable`, recorded by `CollisionSystem` for the
  climbable/hangable currently gripped and read back by `PhysicsSystem` as the grip's reference
  frame and reaction target; the `IClimberBody.IsTouchingClimbable`/
  `IHangerBody.IsTouchingHangable` flags are kept alongside for engage/release), via
  `Body2D.AddContact`/`HasContact`/`GetContactingBodies`. `Resolve` clears every awake body's
  contacts (via `Body2D.ClearContactsForNewStep`) at the very start of each step (sleeping bodies
  keep theirs), and records each body's horizontal displacement since the end of the previous
  collision pass (`Body2D.MarkResolvedPosition`), excluding collision pushes and distance friction
  takes back (`Body2D.LastStepDisplacementX`/`ReferenceVelocityX`) - the real speed of a finite-mass
  support, which riders (`GetSurfaceVelocityX`) and `ResolveContact`'s friction are judged against
  (static supports use their prescribed `Velocity`). World edges (`ResolveWorldBounds`) are a
  contact-free safety net: all four sides clamp and reflect identically, but record no contact, so a
  body touching only an edge is not grounded. `ResolveContact` then records the reciprocal contact
  pair on both sides as it resolves a landing (e.g. the rider gets `SurfaceBottom` against the
  solid, the solid gets `SurfaceTop` against the rider). `IPhysicsBody.IsGrounded` is a derived,
  read-only property (`HasContact(SurfaceBottom)`); `PhysicsSystem` calls
  `RemoveContact(ContactType.SurfaceBottom)` the instant a jump/climb/hang begins, so the derived
  state reflects "airborne" for that same frame rather than waiting for `Resolve`'s next contact
  pass. Broad-phase uses a per-frame `SpatialGrid<T>` (one instance each for solids and moving
  bodies - `_solidsGrid`/`_movingBodiesGrid`, bucketed by `GridCellSize`) rather than testing every
  solid/mover pair unconditionally, so collision cost scales with nearby objects rather than the
  world's total object count - this bucket-and-candidate-lookup logic is the broad phase in its
  entirety; it only ever reasons about whole AABBs and grid cells, never about a body's actual
  collision rectangles or rendered characters. Everything downstream of a broad-phase candidate list
  - resolving a body against a specific solid or another specific moving body - is the narrow phase.
  Its rectangle-pair overlap is already a fine-grained silhouette check: `CollisionShapeBuilder`
  emits only rectangles made from non-empty character runs, so a second character-grid scan would
  repeat the same work. All of this is resolved generically against capability interfaces, never by
  checking concrete types - the player is just a moving body whose restitution happens to be zero.
- **`CollisionShapeBuilder`** - derives a small set of collision rectangles from a sprite frame's
  actual non-empty glyph shape, so collision follows a sprite's real silhouette instead of its full
  bounding box. Runs two complementary run-length-merge passes and unions their results: a row-run
  pass (merging horizontal runs of non-empty cells, then merging vertically-identical runs across
  rows) and a column-run pass (its exact transpose - merging vertical runs, then merging
  horizontally-identical runs across columns), deduplicating any rectangle the two passes produce
  identically (the common case for a blocky rectangular sprite - a platform, a wall). Every output
  rectangle contains only non-empty glyph cells; the solver can therefore treat an overlapping
  rectangle pair as a true silhouette overlap without rescanning the character grids. Deduplication
  keeps the solver from testing the same rectangle pair twice. `CollisionSystem` does not resolve
  rectangles one by one: per solver iteration it resolves one contact per body pair, choosing the
  direction whose worst-case push separates every overlapping rectangle pair with the least
  correction (see `ResolveAgainstOtherBody`). For a curved/notched silhouette (e.g. a round `Ball`
  sprite), the row-run pass alone produces very short, wide rectangles along the shape's flanks,
  whose shallow vertical overlaps can make a vertical push look cheapest even where the true overlap
  is deep horizontally. The column-run pass's tall, narrow rectangles along those same flanks give
  the shape an accurate horizontal extent there too, so the correct horizontal contact normal wins.
- **`Rect`** - a simple axis-aligned rectangle in world cells, used to describe a piece of a body's
  collision shape and test overlap.
- **`SpatialGrid<T>`** - a small reusable broad-phase spatial hash grid: buckets arbitrary items by
  the world cells their AABB overlaps, then answers "what's near this AABB" without testing every
  item. Used by `CollisionSystem` for both solids and moving bodies; contains no collision-specific
  logic of its own.
- **`SleepSystem`** - run by `CollisionSystem` at the end of each step: groups awake and sleeping
  moving bodies into islands through their surface contacts and puts an island to sleep
  (`Body2D.Sleep`) once every member has rested long enough, or wakes it (`Body2D.Wake`) when any
  member was disturbed. Sleeping bodies are skipped by `PhysicsSystem` integration and by the solver
  except where an awake body or moving solid reaches them; `World2D.ApplyPendingRemovals` wakes
  sleepers that touched a removed body, `World2D.TryOperateGate`/`TryOperateSwitch` change (an
  opened gate or switched flow), and `Body2D` wakes itself when an animation frame changes its
  collision shape.
- **`TipSystem`** - run by `CollisionSystem` at the end of each step, just before `SleepSystem`:
  sets each moving body's `Body2D.TipAccelerationX` from that step's bottom contacts - non-zero when
  its center of mass lies past the edge of what it stands on (beyond `Body2D.LedgeToleranceCells`).
  On the next step `PhysicsSystem` adds it as a sideways force (and gives a tipping player only air
  control), `CollisionSystem` applies no friction to a tipping body's ground contact, and
  `SleepSystem` keeps its island awake.



- **`Camera`** - follows a target's bounding box using a "dead zone": it only scrolls once the
  target nears the edge of the current view, and never scrolls past the world's own bounds. The
  horizontal and vertical edge margins are separate
  (`HorizontalEdgeMarginCells`/`VerticalEdgeMarginCells`), set at startup by `ApplySettings` from
  `Global/Settings.ini` `[Camera]`. `SnapTo` immediately centers on a target with no smoothing (used
  once at world load); `Follow` smoothly catches up each frame afterward.
- **`WorldRenderer`** - turns the visible part of the world into a flat list of positioned glyphs
  frame), resolving each cell's color codes through the palette and converting world positions to
  pixel positions via the camera's current view. A game object's color-resolution chain is: per-cell
  code > its own `ForeColorOverride`/`BackColorOverride` > its sprite's own default color > its
  resolved material's own `ForegroundColor`/`BackgroundColor` (see `MaterialLibrary`) > the world's
  own default color > a hardcoded engine fallback (see `GlyphBuilder.ResolveColor`). A background
  code of `IniValueParser.NoFillColorCode` (`BackgroundColor = None` on a placement, sprite or
  material) stops the chain with no fill. A cell drawn with its sprite's `MaterialChar` placeholder
  is drawn with its resolved material's `Character` instead. The background/foreground layers are
  purely static world data, so their colors are instead resolved once at world load time into
  `World2D.BackgroundForeColors`/
  `BackgroundBackColors`/`ForegroundForeColors`/`ForegroundBackColors` (see `World2D.LoadAsync`'s
  `PrecomputeLayerColors`), and `WorldRenderer` just reads the precomputed color for each visible
  cell every frame instead of re-resolving it. Before the background layer, `AddParallaxGlyphs`
  draws the optional parallax layer on the world's top rows: if it has a backdrop color, one empty
  glyph per visible cell of its rows carrying that color as its fill (limited to the world's
  columns), then the current frame of the tile repeated sideways from origin `camera.X * (1 - Speed)
  + DriftOffset`, skipping characters that would stick out past a visible world edge. Vertically it
  moves with the world. The world itself is never restricted to a grid; this mapping exists purely
  for the visual output. `BuildFrame` only builds glyphs for the background rows/columns and objects
  that actually intersect the camera's current viewport rect, so a world larger than the viewport
  doesn't do per-cell work for the off-screen portion every frame; physics, collision, and animation
  are unaffected by this and keep simulating every body regardless of visibility. World objects are
  drawn in one pass ordered by `WorldRenderer.DrawRank`, derived purely from the object's type (back
  to front): background decorations; static things (terrain, gates, switches, collectables, portals,
  used markers, static hazards); kinematic objects and hazards; dynamic objects and hazards;
  throwables; the player; effects; foreground decorations. Visible bodies from `world.Decorations`
  and then `world.Objects` are sorted into per-rank buckets, so within a rank list order is retained
  and `world.Objects` itself is never reordered. The player's attached equipment is drawn
  immediately before or after the player (`IsEquipmentInFront`). `Passable` only affects collision,
  not draw order. An optional per-world foreground layer (`World2D.ForegroundChars`/
  `ForegroundFore`/`ForegroundBack`, mirroring the background layer but empty by default) is then
  drawn last, on top of every object including foreground decorations - drawn static decoration
  (prison bars, foliage overhang, ...) meant to always read as in front of everything.
- **`Glyph`** - the final, fully-resolved output of the rendering pipeline: a single ASCII character
  plus its already-resolved foreground/background CSS colors, already positioned in pixel space (not
  world/cell coordinates) for one specific frame. Built by
  `GlyphBuilder`/`WorldRenderer`/`UIRenderer`/ `WorldSelectRenderer`/`WorldLoadingRenderer`, then
  `CanvasBridge` for drawing - it carries no reference back to the world cell, sprite, or object it
  came from, so it is purely a draw instruction, never retained or reused across frames.
- **`LightingArea2D`** - a static, non-collidable `ILinkTarget` in `World2D.Objects`. Loaded from
  `Kind = LightingArea`, with positive Width/Height, signed Lighting and optional Link/InitialState;
  it needs no asset or material. On enables its contribution.
- **`LightingRenderer` / `LightingFrame` / `LightingRectangle`** - `BuildOverlay` returns final
  screen-space lighting rectangles. Internal `BuildFrame` gathers `LightingContributions` in
  separate area, gate-daylight and emitted sprite-light channels. `Resolve` collects contribution
  edges into two `HashSet<double>`s (not LINQ's `Concat`/`SelectMany`/`Distinct`/`Order`, which
  would otherwise allocate a fresh array per rectangle and an iterator per frame), sorts them,
  partitions them into non-overlapping regions and combines signed area maxima. `LightOcclusion`
  (own file) gathers the world's blocking collision rectangles (immovable, non-passable, non-hidden
  bodies, or whatever a placement's `Body2D.LightPassable` override says) once per frame and
  lazily; `BuildFrame` asks it for a per-light `LightVisibility` and skips every mask or beam cell
  whose line from the light's origin (`SpriteAsset.LightOriginXFor/YFor`, default mask centre; a
  segment along the body for a `TileAxis` sprite such as `Light/LightBar`, like a gate's opening)
  crosses a solid cell before reaching it, before vertical smoothing. Combined
  daylight/emission strength saturates to remove darkness; separately saturated sprite emission
  alone adds up to 50% glow. `MaximumLightBrightening` holds the tuning constant in C#. No per-pixel
  lighting rules run in JavaScript. Gate beams follow the displayed opening frame. Its
  gate-independent beam helper uses the opening size, direction and two signed outward edge angles
  to build strips that steer, widen or narrow. A narrowing beam stops when its edges meet. Sprite
  light masks follow the active sprite frame, including attached equipment. Placement
  `Body2D.DimLight` (validated on load, default 0) scales sprite light contributions by `1 -
  DimLight / 100`, without modifying shared masks. Fully dimmed masks are skipped; gate beams and
  areas are unaffected. `Body2D.LightColor` stores the optional validated, world-palette-resolved
  `LightColor` RGB value. Emission colors are averaged by strength; the chromatic component survives
  cancellation by darkness and is composed into the resolved mask. Beam strips and sprite masks use
  the same fractional-coverage helper with separate daylight and emission world-cell maps. Default
  sources contribute whole-cell rectangles. Sprite sources use their resolved
  `SpriteClip.VerticalSmoothing` flag; they and opted-in `Gate2D.VerticalSmoothing` sources use
  temporary per-source maps and the shared 75/25 vertical filter to produce half-height rectangles
  and a fade fringe. The filter runs before `Resolve`, preserving color and daylight separation.
  Source coverage includes neighboring viewport rows before screen conversion and clipping.
  Contributions are culled by their own extent and clipped to the world and viewport. `GameLoop`
  retains the world-glyph boundary before appending interface glyphs and sends it with the lighting
  frame in all playing/frozen-world modes.
- **`GlyphBuilder`** - shared color-resolution (a code's first match in a caller-supplied precedence
  list, tried against the palette), cell-to-pixel glyph construction, and box-drawing-border helpers
  used by `WorldRenderer`, `WorldSelectRenderer`, and `UIRenderer` alike, since all three need the
  same few small operations just with different precedence chains/coordinate spaces/placements.
  `GlyphBuilder.DefaultForeColor` (the interface Normal tint once loaded,
  `RenderConstants.DefaultForegroundColor` before that) is the fallback for world content and any
  glyph built without a foreground color; a glyph without a background color has no fill. The canvas
  is filled with the world's `WorldBackdrop`, else `InterfaceColors.Background`.
- **`UIFrame`** / **`UILabel`** / **`UIBar`** - the independent screen-space drawable primitives,
  laid out directly in viewport cell coordinates, unaffected by the camera: a box-drawing border,
  one or more lines of text, and a gauge. Deliberately separate types rather than one bundled
  "panel" object, since neither requires the other (a plain decorative frame needs no text; a
  centered message needs no box) - any screen (world HUD, world-select, or a future screen) can draw
  just one, or several side by side. Each has its own optional foreground/background color (callers
  pass `InterfaceColors` values), falling back to `GlyphBuilder.DefaultForeColor` when unset;
  `UILabel`'s width/line-count caps are fixed rather than auto-sized to its current content, so a
  reserved screen area keeps a stable footprint frame to frame even as the text updates (e.g. a live
  score) - an overly long line or an overflowing line count is simply truncated.
- **`UIRenderer`** - turns a `UIFrame`, `UILabel` or `UIBar` into glyphs, reusing
  `GlyphBuilder.AddBox`/`BuildGlyph`; used by `GameLoop`'s HUD overlay and available to any future
  screen-space overlay. A label with a `HighlightColor` draws text wrapped in `{}` in that color
  (braces not drawn, no space taken; `GetVisibleLength` measures such a line); used for the HUD
  numbers and the menu's control keys, both in the interface Dark tint.
- **`WorldSelectRenderer`** - builds the world-selection screen's glyph list (thumbnails, titles,
  selector box). Unlike `WorldRenderer` it has no camera and no `World2D` - it lays out directly in
  viewport cell coordinates, since the selection screen exists before any world is loaded. Titles
  wider than a thumbnail are truncated, except the selected one, which slides back and forth (equal
  pause at each end) driven by `WorldSelectScreen.TitleScrollSeconds`. The logo is drawn per glyph
  with a vertical gradient of the interface tints (light top two rows, normal middle two, dark
  bottom row), and the scroll chevrons likewise (light top row, normal middle, dark bottom row). The
  selector box is lit right after the selection moves and then glows (`UIRenderer.SelectionColor`,
  shared with the gear ring). Each completed thumbnail has a transparent top-right overlay: its best
  medal alternates glyphs and the medal's two brightest completion-sprite palette colors, or a steady
  checkmark when no medal was earned. A positive high score appears below the selected border, above
  the controls; a zero score is also shown when a medal has been earned. The score starts at the
  thumbnail's left edge unless it must shift left to fit the viewport. A blank row separates it from the single-line
  control hint. While `WorldSelectScreen.IsIntroComplete` is false only the logo is drawn, with
  "ASCII" sliding in from the left and "Hero" from the right
  (`WorldSelectScreen.IntroSeconds`; menu input is ignored until it finishes).
- **`WorldLoadingRenderer`** - creates the "Loading..." `UIBar` (`CreateLoadingBar`) and draws the
  frozen selection layout plus that bar while a world loads (`BuildLoadingFrame`).
- **`WorldTimerRenderer`** - draws an optional top-right 7x4 timer box, matching the gear box,
  with the three-cell `─┐ `, `─┘ `, ` └─`, ` ┌─` clock frames above the `mm:ss` countdown. The
  corners stay centered and frames step every half-second of gameplay, matching the warning cadence.
  At 10 seconds remaining, the border starts the world selector's light/normal/dark/normal glow in
  the chosen interface tint; the icon stays normal and the time uses the same dark tint as other HUD
  numbers. The box uses the world's `InterfaceBackdrop`.
- **`EndScreenRenderer`** - draws the centered end-screen message box (ripple, glow and label) for a
  given text, tint set and elapsed time. An optional footer appears after a blank row below the text
  or medal. It builds glyphs and an optional final-box backdrop; `GameLoop` decides the mode, text,
  colors and timing. HUD, gear ring, message and debug renderers
  collect screen-space black backdrop rectangles using the world's `InterfaceBackdrop` percentage
  (default 25). The canvas composites them with the lighting mask rasterizer after world lighting
  and before UI glyphs; overlapping rectangles do not stack.

- **`AnimationSystem`** - advances every body's animation once per frame (bodies with no animation
  configured, or a single frame, no-op internally), and calls `World2D.Parallax?.Advance` for the
  parallax layer's drift and animation. A time-driven clip advances by elapsed time; a travel-driven
  clip (`CellsPerFrame`) by the distance `Body2D.GetAnimationTravelVelocity` reports - the body's
  velocity relative to its ground/grip/medium (`Player2D` overrides the reference for climbing,
  hanging and swimming; `CurrentFlow` is set by `PhysicsSystem` alongside `CurrentMedium`), a static
  body's `ConveyorVelocity`, or a `FlowZone2D`'s `Flow` - falling back to time when there is none.
  It also ticks the lifetime of any `EffectInstance2D`, queuing it for removal once its effect
  finishes playing (unless configured to persist). It also moves each following effect onto its
  target (plus the clip's offset) and sets the target's temporary `TintColor`, which `WorldRenderer`
  puts first in the foreground color chain. While a world end or death is pending, the player is
  held in its default pose's idle clip without animating.

### Browser

- **`CanvasBridge`** - the sole interop boundary between C# and the browser's Canvas/keyboard APIs
  (via `game-interop.js`). Initializes the canvas with the configured font family, cell size, and
  viewport columns/rows (see `Global/Settings.ini`'s `[Render]` section - `FontWidthPixels`/
  `FontHeightPixels` are the final, already-scaled on-screen cell size, not measured by the
  browser), resizes the canvas element to `columns/rows * cellSize`, and draws a frame's glyphs and
  optional lighting frame. `lighting.js` never receives a `LightingFrame` object:
  `CanvasBridge.Flatten` turns `LightingFrame.Rectangles` into a private `LightingArrays` of
  parallel primitive arrays (one per field, `-1` meaning "no color") before the interop call,
  because serializing one JSON object per rectangle (with a nested, optional color object) is far
  more expensive than serializing a handful of flat number arrays - the same reason glyphs already
  cross as parallel arrays rather than a list of per-glyph objects. An empty/absent frame flattens
  to `null`. It rounds their bounds to pixels and writes the resolved color/opacity or signed
  black/white value in one reusable pixel buffer, with no area/source accumulation or brightness
  tuning. Packed pixel rows are filled in bulk; only the previous mask bounds are cleared and only
  the  current bounds copied into ImageData. A reusable offscreen canvas composites it between world
  and interface glyphs; no world-pixel readback is needed. No lighting work is performed when the
  visible frame has no contributions. Audio and storage use separate browser adapters.
- **`BrowserGameSaveStorage`** - implements `IGameSaveStorage` through `game-storage.js` and browser
  localStorage. `GameSaveStore` validates and writes a versioned JSON document; it logs storage and
  format errors, protects unreadable or unsupported saves from overwrites, and serializes writes.
- **`KeyBindingsPreset`** - loads and validates the ordered control presets in
  `Global/Settings.ini`, including a stable settings ID, labels and physical keyboard codes advertised
  for each gameplay function. Movement labels retain their section order for the world-selection hint.
- **`InputState`** - tracks held keyboard codes and exposes game-oriented queries. The selected
  preset supplements always-active WASD, arrow keys, Space and Tab; Action1 confirms menus, while
  Action2 drops selected resource gear, refillable or not, only in play. Enter also confirms menus.
  `IsUpKeyDown` and `IsJumpKeyDown` remain separate, so `Hang`/`Climb` can distinguish pulling in
  from launching.

### Audio

- **`SoundLibrary`** (Assets) - loads `SoundLibrary.ini` (global, merged with world overrides) into
  `SoundDefinition`s.
- **`ISoundPlayer`** / **`WebAudioSoundPlayer`** - game-facing audio boundary and its JS interop
  implementation (`wwwroot/js/audio.js`, Web Audio synthesis). `GameLoop` calls `PlayQueuedSounds()`
  after physics/collision and animation each frame, forwarding names queued on `World2D`
  (`PlaySound`/`DrainPendingSounds`) by `CollisionSystem` and `AnimationSystem`. At startup
  `GameLoop` registers the global-only `SoundLibrary` so the world-select menu can play `MenuMove`
  when the selection changes and `MenuSelect` when a world is confirmed; each loaded world then
  replaces it with its own merged library.

### Menu

- **`WorldSelectScreen`** world-selection screen (see docs/AssetFormat.md §3.2): which world is
  currently selected, how many thumbnail slots are visible, and the scrolled window (`ScrollOffset`)
  that keeps the selection centered in the middle slot once there are enough worlds on both sides.
  Edge-triggers Left/Right for worlds, Up/Down for control presets and Page Up/Down for interface
  colors (wrapping in either direction). It applies the chosen preset to `InputState`, requests color
  changes from `GameLoop`, and exposes `Confirmed` when a confirm key is pressed. `GameLoop` restores
  saved preferences and progress before making the screen active, then saves changes to local storage.
  Also keeps `TitleScrollSeconds`, reset on each world selection change, a medal animation timer,
  completion, best scores and best earned medals keyed by world identifier. `GameLoop` records scores on completion
  or failure, but not confirmed exit, and medals only on completion; completion is independent of
  score, including zero-point runs and runs finished in sub-worlds. `RecordRun` reports a strictly
  improved high score for the end-screen footer.
- **`EasterEggCode`** recognizes fresh uppercase name keystrokes only after the world-selection intro
  is complete. It recognizes `AMIGA`, `ATARI`, and `BREAKOUT`, maps them to `_EasterEggs/Amiga`,
  `_EasterEggs/Atari`, and `_EasterEggs/Breakout`, resets on a mismatch, and leaves the sequence
  unchanged for Shift or Caps Lock. `GameLoop` passes matched direction keys to menu controls but
  suppresses other matched keys until keyup, ignores repeated keydowns, passes mismatches and unrelated
  keys to normal menu input, and starts the usual asynchronous loading path when a code completes. The nested
  identifier is also used for loading errors and the active world name; the visible thumbnail remains
  the currently selected menu entry while loading.

- **`GearRingScreen`** - state and input for the gear ring (`GameMode.GearRing`): the gear slots on
  the ring, the highlighted `SelectedIndex` and how long it has stood still (`StillSeconds`), and
  the open/close animation (`Openness`, `IsFullyOpen`, `IsClosing`, `IsClosed`). Edge-triggers
  Left/Right (wrapping), number-row and numpad shortcuts for the first nine slots, and cancel
  (Escape); confirms when the gear ring key is released, ignoring keys already held when it opened.
  Drawn by `GearRingRenderer` (Rendering), which places one `UIFrame` box per slot on a circle
  snapped to whole cells, growing out of the HUD's gear box; the highlighted box is lit with
  `UIRenderer.SelectionColor` (see the world-select selector). Its center shows the count and, when
  configured, the held item's resource value in parentheses; the HUD and ring share
  `UIRenderer.FormatGearResource` for the value. Both render each slot's `IconFrame` through
  `UIRenderer.AddMonochromeIcon`, interpreting `^` as the active interface foreground and empty
  foreground cells as the interface background.

### Game loop

- **`GameLoop`** - ties every subsystem above together and drives them once per animation frame.
  Owns one instance of each system (input, physics, collision, camera, renderer, animation) and,
  once past the world-selection screen, one loaded `World2D`. Driven entirely by JavaScript's
  `requestAnimationFrame` calling back into C# - never by Blazor's `StateHasChanged`.
  - Internally a strict `GameMode` state machine (`WorldSelecting` -> `LoadingWorld` -> `Playing` ->
    `WorldComplete`, `GameOver` or `TimeUp` -> back to `WorldSelecting`, plus `ConfirmExit` while the "Exit
    Game?" prompt is open during play and `GearRing` while the gear ring is open) - never more than
    one is active, and `OnFrame` switches on it to decide whether to drive
    `WorldSelectScreen`/`WorldSelectRenderer`, redraw the frozen selection layout plus a filling
    "Loading..." `UIBar` (a world's `World2D.LoadAsync` is in flight), run the normal gameplay tick,
    or freeze gameplay and show a "World Complete!"/"Game Over!"/"Time's Up!" message (see below) before looping
    back to world selection.
  - `OnFrame` is invoked by JS in a fire-and-forget fashion - the next `requestAnimationFrame` call
    is scheduled without waiting for the previous call's `Task` to finish (see game-interop.js) - so
    a frame that spans a genuine async gap (in particular, `World2D.LoadAsync`'s real HTTP fetches
    while confirming a world) could otherwise be re-entered by an overlapping `OnFrame` call before
    it finishes, which would manifest as the selection screen and gameplay both appearing to render
    at once. Two guards prevent this: a blanket `_isProcessingFrame` flag drops any `OnFrame` call
    that overlaps one still in progress, and `GameMode` is flipped to `LoadingWorld` synchronously -
    before the `await World2D.LoadAsync(...)` gap - so the transition itself can never be entered
    twice even if that blanket guard were ever loosened.

## Key flows

### Startup

1. The Blazor host (`ASCII Hero` project's `Program.cs`) configures the web app, registers an
   `HttpClient` for prerendering, and maps the root component with WebAssembly interactive
   rendering.
2. Once the WebAssembly runtime takes over in the browser, the client project's `Program.cs`
   registers its own `HttpClient` (used by `HttpAssetFileProvider` to fetch asset files as static
   web content).
3. The hosting page creates a `GameLoop` and calls `StartAsync`, which:
   - Loads every world's lightweight `WorldSummary` up front via `WorldCatalog.LoadAllAsync`
     (reading `Global/Worlds.ini` for the world list, then each world's title + thumbnail only, not
     a full `World2D`).
   - Loads and validates the control presets from `Global/Settings.ini`; their control labels must
     fit the configured viewport.
   - Initializes `CanvasBridge`, which sets up the canvas at the configured `[Render]` cell size and
     returns it as `CellMetrics`.
   - Loads saved progress and preferences, builds the initial `WorldSelectScreen`, restores the
     selected color and preset (or their configured defaults), and applies the preset to `InputState`
     before putting `GameLoop` into its `WorldSelecting` `GameMode`.
4. From here, `OnFrame` drives the world-selection screen (see below) until the player confirms a
   world, at which point `GameLoop` switches to its `LoadingWorld` `GameMode`, creates a `UIBar`
   sized to `World2D.LoadStepCount` (`WorldLoadingRenderer.CreateLoadingBar`), and loads that
   world's `World2D` via `World2D.LoadAsync` (reading settings, palette/materials, background,
   object definitions, and every object placement, resolving each placement's sprite through
   `SpriteLoader`) - so gameplay never stalls mid-frame waiting on a network fetch. `LoadAsync`
   reports its progress after each of those logical steps via an `IProgress<double>` callback, which
   fills in the bar's `CurrentValue`; every `OnFrame` tick that lands while still in `LoadingWorld`
   redraws the (`WorldLoadingRenderer.BuildLoadingFrame`) instead of leaving the canvas showing a
   stale frame. Once loading completes, `GameLoop` snaps the camera immediately onto the world's
   designated camera target (the player by default, or another body if a world opts one in), and
   finally switches to its `Playing` `GameMode`, running the normal per-frame gameplay tick from the
   next frame on.

### Per-frame tick

Driven by the browser's `requestAnimationFrame` calling `GameLoop.OnFrame` once per frame, with the
elapsed time since the last frame (clamped to avoid large jumps after e.g. a tab switch):

Before physics, `OnPlayingFrameAsync` advances the run's optional timer by the clamped frame delta
(unless WorldEnd has already been picked up). Expiry clears any pending transition and opens the
blue `TimeUp` screen before any further physics or player action. In its final 10 seconds, the game
loop alternates `TimerTick` and `TimerTock` from the world's sound library on half-second countdown
boundaries. It emits at most the latest crossed beat per frame, never at zero, and retains its last
beat across respawns and portals. Gear/exit pauses and loading do not advance the timer or ticks;
death and portal effects during Playing do. A new main-world load resets it, while respawn and
`ResetForNewActiveWorld` preserve it across sub-world visits.

1. **Physics + Collision (fixed timestep)** - a single real frame's elapsed time varies frame to
   frame, both from ordinary timing jitter and occasionally far more than ordinary after a real
   hitch (a GC pause, a slow JS interop round-trip, a dropped/re-entrant frame). Integrating a
   variable amount directly through `PhysicsSystem.Step`/`CollisionSystem.Resolve` is unsafe two
   ways: an oversized single step risks a body moving far enough to jitter erratically or tunnel
   through a wall before collision ever reacts (neither uses continuous/swept detection), and even
   an ordinary but inconsistent step size can, on its own, visibly perturb collision/pose resolution
   right at a grounded/airborne boundary (the exact instant contact is gained/lost shifts with the
   immediately preceding step's size). `GameLoop.OnPlayingFrameAsync` therefore drives
   Physics/Collision with a fixed-timestep accumulator (the standard "fix your timestep" pattern,
   via `_physicsAccumulatorSeconds`): each frame's elapsed time is added to the accumulator, which
   is then drained in however many whole steps of exactly `PhysicsConstants.FixedPhysicsStepSeconds`
   are currently available, leaving any remainder (always strictly less than one fixed step) for
   next frame rather than folding it into an odd-sized partial step this frame - so each fixed step
   has the same duration regardless of how the frame rate fluctuates, before any subdivision. When
   the fastest moving body would travel more than `PhysicsConstants.MaxStepTravelCells` in one step,
   that fixed step is split into equal substeps (`GameLoop.CountSubsteps`, at most `MaxSubsteps`),
   each running the full Physics/Collision/removals sequence below. This reduces tunneling risk, but
   the estimate and substep cap do not guarantee prevention. Each step runs `PhysicsSystem.Step`
   (resolves player jump/stance/pose input, feeding the player's own force-based ground/climb/hang
   locomotion, see `IMotorBody` above; consumes lit portable-light resources once per substep;
   applies gravity to affected bodies; and integrates every moving body's position from its
   accumulated forces) and then `CollisionSystem.Resolve` (resolves overlaps: moving bodies against
   solid terrain and world bounds, moving bodies against each other, hazard/collectable contact -
   including collector pickups (collectables and loose throwables), killer/killable stomp contacts,
   thrown-object hits and opt-in dynamic-object impacts on killable hazards (through
   `InteractionHandler.DamageHazard`), each of which may spawn a cosmetic `EffectInstance2D` - and
   any `IClimberBody`/`IHangerBody`'s `IsTouchingClimbable`/`IsTouchingHangable` contact against
   `IsClimbable`/`IsHangable` terrain,
   both speed-gated, with hanging additionally requiring hands at surface level or an existing grip
   within reach) once per fixed step - not once for the whole frame - so a large catch-up delta
   can't let a body integrate several times before ever being collision-checked. Collectable pickup
   itself branches on `Collectable2D.Type` (`CollectableType`): all variants are removed on pickup.
   `Diamond` adds 1 to `Player2D.Score`; `Ring` increments `Rings`, adds 5 to `Score` and, every
   `World2D.RingsPerLife` rings, resets `Rings` and adds a life; `Checkpoint` records
   `World2D.RespawnPoint`; `WorldEnd` sets `World2D.PendingTransition` to `WorldEnd` for `GameLoop`
   to act on. A collectable with `EffectPersists = true` leaves its effect clip behind as a
   permanent passable static marker in its place; other effect clips play as a self-removing effect.
   `World2D.ApplyPendingRemovals` (removes anything queued for removal - a picked-up collectable, a
   killed hazard, an expired effect - deferred from the systems above so nothing mutates the object
   list mid-iteration) likewise runs after every fixed step, not just once at the end, so a later
   step's collision pass never sees a body that should already be gone. `_physicsAccumulatorSeconds`
   is reset to `0` when a new world finishes loading, so no leftover time from a previous world (or
   time spent loading) is burned through as extra steps on the new world's very first frame. At the
   same moment the pending-transition timer is cleared and `PhysicsSystem`, `CollisionSystem` and
   `AnimationSystem` each `Reset()` the state they carry between frames (held-key edges, active
   hazard contacts, previous airborne state), so nothing from the previous world leaks into the new
   one.
2. **Animation** - `AnimationSystem.Update` advances every body's animation, decorations included,
   and the parallax layer's drift and animation (by time, or by travel using the velocities and
   contacts the physics steps just produced) and ticks down any active effect's remaining lifetime.
   Runs once per real frame (using the frame's full elapsed time, not the fixed fraction any one
   Physics/Collision step used), not once per fixed step, since it is purely presentational and
   already tolerant of a larger delta.
3. **Camera** - `Camera.Follow` smoothly scrolls toward the current camera target's position,
   respecting its dead zone and the world's bounds. Also runs once per real frame, for the same
   reason as Animation above.
4. **Render** - `WorldRenderer.BuildFrame` converts the current world and camera view into a flat
   glyph list - culled to the camera's current viewport rect (see Rendering above)
   - in the same parallax / background / ranked objects / foreground draw order described under
     Rendering above. `LightingRenderer.BuildFrame` collects visible area, gate-beam and
     sprite-light contributions. `GameLoop` records the world-glyph count and then appends the HUD's
     own glyphs (`UIRenderer.AddFrame`/`AddLabel`/`AddBar` for `_hudBox`/ `_hudText`/`_hudBar`) to
     that same list, so the HUD is always drawn last - on top of the foreground layer and everything
     else - before `CanvasBridge.DrawFrameAsync` sends the complete list to JavaScript to paint onto
     the canvas (`drawFrame` first fills the whole canvas with the world's `WorldBackdrop`, if set,
     then fills backgrounds as cell rectangles and copies each character from a cache of
     pre-rendered images, one per character/color combination, cleared when the font or cell size
     changes). At the world-glyph boundary, the separate lighting mask is composited before any
     interface glyph is drawn. `_hudText` is refreshed every `Playing` frame from
     `World2D.Player.Lives`/`.Rings`/`.Score` on its first row; its second row is a "Health:"
     caption followed by the `_hudBar` gauge (`Player2D.Health`). If the run has a timer,
     `WorldTimerRenderer.AddTimer` adds its box at the top right on all in-world screens; its time
     and icon freeze outside Playing. Debug overlays move below it to avoid overlap. A separate gear box
     (`_hudGearBox`/`_hudGearLabel`) right of the HUD box always shows `Player2D.SelectedGear`'s
     `icon` clip in the normal interface tint and a dimmed `x` count, or the selected item's
     resource percentage or amount as configured. Pressing `Tab` during play switches to
     `GameMode.GearRing`: like `ConfirmExit`, the frozen world frame is redrawn, with the HUD and
     `GearRingRenderer.AddRing` on top, while `GearRingScreen.Update` handles the keys; releasing
     `Tab` selects compatible gear as the ring starts closing (an incompatible selection plays
     `CannotEquip` and retains the old slot). Once it has closed, Action1, Action2, Escape and gear
     ring key edges are re-seeded from the held keys and `Playing` resumes. A later fresh Action1
     press uses selected healing gear to restore only missing health, unless already full; unused
     resource remains until later use, and a non-refillable item is dropped on depletion. A selected
     portable light instead toggles on a fresh Action1 press (after switch/gate/healing priority);
     holding or releasing it does not retoggle. Gear-ring and confirmation pauses consume no oil
     because simulation steps do not run. A successful Action2 container drop queues the item's
     optional `DropSound`; blocked and automatic drops do not. A dev/testing FPS overlay
     (`InputState.IsFpsToggleKeyDown`, bound to `F`) can be toggled on top of the HUD, showing a
     smoothed frames-per-second reading based on raw browser timestamps between accepted frames,
     including dropped callback intervals (not the fixed Physics/Collision step size), right-aligned
     using the rendered text's own length (leading with the number, e.g. "144 FPS") so it stays
     pinned to the top-right corner regardless of digit count; off by default so it never appears
     for an ordinary player. A second dev/testing overlay
     (`InputState.IsObjectCounterToggleKeyDown`, bound to `O`) stacks directly under the FPS
     overlay, showing `World2D.Objects`'s live count (e.g. "42 Obj") - same
     right-aligned-by-rendered-length approach, also off by default. A temporary dev/testing key
     (`InputState.IsParallaxCycleKeyDown`, bound to `P`, only while playing) calls
     `World2D.CycleParallax` to show the next of the world's loaded parallax variants
     (`World2D.ParallaxVariants`) and from then on names the shown one (e.g. "Dusk") under the
     object-count overlay.

Portals: `CollisionSystem.ResolvePortals` (after hazards/collectables) fires a `Portal2D` the player
has just started overlapping through `InteractionHandler.OnPortalEntered` (which plays the player's
`PortalEnteredSound` and shows the player's `PortalEnteredEffectClip`). `GameLoop` configured it
first waits `PortalTransitionSeconds` (physics frozen, effect animating); then
`EnterPortalTargetAsync` loads the target with `World2D.LoadAsync(..., subWorld: n)` (or reuses it
from `_sessionWorlds`, cleared when a world starts), copies the progress with
`Player2D.CarryOverFrom`, places the player with `World2D.EnterAt(entry)`, then
`InteractionHandler.OnPortalArrived` plays the player's `PortalArrivedSound` and
`PortalArrivedEffectClip` (an effect freezes play for `PortalTransitionSeconds` through
`PendingTransition.Arrive`, counted down in `AdvancePendingTransition`), and
`ResetForNewActiveWorld` resets the systems, arms the portals the player already overlaps and snaps
the camera. A load failure is logged and play continues. `World2D.Entries` holds the named player
placements.

When `CollisionSystem` sets `World2D.PendingTransition` (`WorldEnd` on a `CollectableType.WorldEnd`
pickup, `Death` when hazard damage empties `Player2D.Health`
   - see above), the Playing tick skips Physics/Collision (Animation, Camera and Render keep
     running, so the player's own `WorldEndReachedEffectClip`/`DiedEffectClip` plays) until
     `PendingTransitionSeconds` have passed. `GameLoop.AdvancePendingTransition` then carries it
     out: `WorldEnd` switches to `GameMode.WorldComplete`; `Death` calls `World2D.Respawn()` and
     play continues if `Player2D.Lives` is above 0, otherwise it switches to `GameMode.GameOver`. On
     world completion, `World2D.GetCompletionRating` compares the run's score with the world's
     Bronze/Silver/Gold thresholds and returns a `WorldCompletionRating` (`None`, `Bronze`, `Silver`
     or `Gold`); for a medal, `GameLoop` selects the matching global `CompletionMedal` sprite clip
     (stepped with the shared `FrameAnimator`). All three medals have four face widths (8, 6, 4
     and 2 cells), played in `PingPong` mode at 0.15 seconds per frame. Only the width changes:
     the visible height stays fixed, with a stationary ribbon and fixed 8x6 canvas.
     `EndScreenRenderer` draws its current frame in screen space using the world's color palette,
     with at least 80% black backdrop inside the box border; the border keeps the world's
     `InterfaceBackdrop`. A strictly improved high score appears as the last line, separated by a
     blank row from the message or medal. In all end modes gameplay is frozen;
     `GameLoop.DrawEndScreenAsync` redraws the world and HUD behind the centered message for both
     result screens and the exit prompt. `EndScreenRenderer.AddMessage` draws a trail of shrinking
     `UIFrame` boxes, then the `UILabel` appears with the configured translucent backdrop:
     green for World Complete, red for Game Over and blue for Time's Up; the exit prompt is amber.
     Once settled, the border glows through its tints while the text stays put. For result screens,
     after one second all confirm keys must be released before a fresh press returns `GameLoop` to
     `GameMode.WorldSelecting`. The exit prompt has no minimum wait.

### Asset loading (global vs. world fallback)

Sprites, colors, and materials are resolved with a consistent "world overrides global" rule (see
[AssetFormat.md](AssetFormat.md) §1.1 for the full reference):

- A sprite is loaded from a world-local `Sprites/{AssetName}/` folder if one exists there; otherwise
  from the shared `Global/Sprites/{AssetName}/` folder. The mere presence of the world-local folder
  is the override signal - no explicit flag is needed.
- A world's own optional `ColorPalette.ini`/`MaterialLibrary.ini` is merged over the global one,
  with world entries taking precedence for same-named codes/sections, while anything only defined
  globally still applies.

Resolution happens per asset/code/section, not per world, so overriding one thing never hides the
rest of the globals - e.g. an ice-themed world could add a world-local `Sprites/Player/` reskin, an
icy `ColorPalette.ini` recolor, and a low-friction `Ice` entry in `MaterialLibrary.ini`, while every
other sprite, color, and material it uses still resolves to the global ones.

### Coordinate system

Game entities use floating-point world coordinates ("cells"), not integer grid indices - the ASCII
character grid is a rendering concept applied only at draw time (via the camera transform), so
movement and physics stay smooth regardless of the grid-based visual language. See
[Architecture.md](Architecture.md#coordinate-system) for the full rationale.
