# ASCII Hero — Program structure

Use this map to find your way around the solution and its main runtime flows. For system boundaries,
see [architecture](Architecture.md); for rationale, see [decisions](Decisions.md).

## Projects and folders

- `ASCII Hero\ASCII Hero` is the Blazor host used for local development.
- `ASCII Hero\ASCII Hero.Client` contains the browser client, game code and `wwwroot` assets.
- `ASCII Hero\ASCII Hero.Tests` contains MSTest tests for browser-independent behavior.

The client's `Game` folder contains the folders below. The examples are useful classes or files to
look at first; they are not complete inventories or formal application entry points.

| Folder | Example classes or files | Responsibility |
|---|---|---|
| `Assets` | `WorldCatalog`, `SpriteLoader`, `IAssetFileProvider` | Read and interpret world and sprite data. |
| `Audio` | `ISoundPlayer` | Define the sound playback interface. |
| `Browser` | `CanvasBridge`, `WebAudioSoundPlayer`, `BrowserGameSaveStorage` | Connect game code to browser drawing, input, audio and storage. |
| `Constants` | `GameDefaults`, `PhysicsConstants`, `RenderConstants` | Hold gameplay defaults and physics and rendering constants. |
| `Menu` | `WorldSelectScreen`, `GearRingScreen` | Manage menu state and selections. |
| `Physics` | `PhysicsSystem`, `CollisionSystem`, `InteractionHandler` | Advance motion, resolve contacts and apply interaction outcomes. |
| `Rendering` | `WorldRenderer`, `AnimationSystem`, `Camera`, `LightingRenderer` | Update animation and prepare world, lighting and interface output. |
| `Storage` | `GameSaveStore` | Validate and manage saved game data. |
| `World` | `World2D`, `World2D.Loading.cs`, `Body2D`, `Player2D` | Hold world, object, player and interaction state. |

`GameLoop.cs`, directly inside `Game`, ties these pieces together. The developer guide links to the
separate asset-reference maintenance tools.

### Asset and world state

`IAssetFileProvider` supplies text by relative path; `HttpAssetFileProvider` treats a 404 as
missing but reports other request failures. When a published asset manifest is available, it avoids
requests for files not in the manifest. `AssetPathResolver` chooses sprite folders, while
`IniDocument`, `IniValueParser` and `AssetTextReader` parse settings and layer grids. `SpriteLoader`
builds `SpriteAsset`, `SpriteClip` and `SpriteFrame` data shared by placements. `SpriteFrameTiler`,
`SpriteComponentComposer` and `SyntheticSpriteFactory` handle repeated artwork, assembled pieces
and material-only objects respectively.

`World2D` keeps bodies, including lighting areas and temporary effects, in `Objects`; purely visual
decorations are stored separately. `Body2D` tracks each object's frame, geometry and contacts;
specialized bodies and capability interfaces add behavior. `Player2D` owns the player's status and
`Gear2D` slots; a carried item retains its own resource state. `TwoStateObject2D` supplies the shared
state and timing used by gates, switches, devices, flow zones and timed hazards. `WorldTimer` tracks
the run's optional countdown. The loader's `ResolveLinks` connects switches to their targets after
placements have been created.

For movement and interaction behavior, start with these world types:

| Types | Responsibility |
|---|---|
| `StaticObject2D`, `DynamicObject2D`, `KinematicObject2D` | Stationary terrain, force-driven objects and objects with prescribed motion. |
| `StaticHazard2D`, `DynamicHazard2D`, `KinematicHazard2D`, `TimedHazard2D` | Hazard behavior paired with the corresponding motion or timed state. |
| `Collectable2D`, `Key2D`, `ThrowableObject2D`, `ItemResource` | Pickups, carried keys and equipment, throwable items and individual resource amounts. |
| `Gate2D`, `Switch2D`, `Device2D`, `FlowZone2D`, `LightingArea2D` | State and effects that switches can operate; targets, but not switches themselves, expose `ILinkTarget`. |
| `Portal2D`, `PendingTransition`, `EffectInstance2D` | Travel and delayed outcomes, with their temporary visual effects. |

Capabilities include `IPhysicsBody` for physics participants, `ICollectorBody` and `ICollectableBody` for pickup,
`IHazardBody` and `IKillableBody` for hazards, and `IClimberBody`, `IHangerBody` and `ISwimmerBody`
for movement. Their interfaces and the corresponding systems are useful entry points for tracing
behavior; some interaction rules also distinguish concrete body types.

`WorldCatalog` reads the authored selection list and lightweight `WorldSummary` data without loading
full worlds. `ColorPalette`, `MaterialLibrary` and `SoundLibrary` hold the resolved libraries;
`IniOverrideLoader` merges applicable world entries over global ones. `InterfaceColors` holds the
separate interface tints. `FrameAnimator` provides shared frame-stepping rules for animated clips.

`EquipmentDefinition` and `ResourceDefinition` read sprite-authored equipment and resource
settings; `HealingDefinition`, `ThrustDefinition` and `LightSourceDefinition` describe their use
capabilities. Player loading collects the required movement clips and any available equipment-art
overrides; a missing required clip or malformed override fails loading rather than silently
replacing it. The asset format reference describes the
[player clip conventions](AssetFormat.md#26-poses-and-facing-poses) and
[gear settings](AssetFormat.md#44-globalsettingsini).

### Simulation and browser adapters

`PhysicsSystem` integrates movement, `CollisionSystem` resolves contacts, and `InteractionHandler`
applies outcomes such as damage and pickups. `CollisionShapeBuilder` derives collision rectangles
from occupied cells; `Body2D` also tracks their physical bounds for mass, drag, balance and world
edges. `SpatialGrid<T>` narrows collision candidates. `Vector2D` represents world
positions and velocities, and `Rect` represents collision geometry. `Body2D` records surface and
grip contacts, including impact speeds used by interactions. `TipSystem` and `SleepSystem` support
balancing and resting objects.

`AnimationSystem` advances animation and effects, `WorldRenderer` builds world glyphs, and
`LightingRenderer` prepares lighting. `LightOcclusion` finds blockers for individual sources;
`LightingFrame` carries the resolved rectangles to the browser. `GlyphBuilder` and `UIRenderer`
support shared glyph and interface drawing; `UIFrame`, `UILabel` and `UIBar` represent screen-space
widgets. Specialized renderers build the world-selection, gear, loading, timer and end screens. The
completion medal reuses `SpriteLoader`, `SpriteClip`, `FrameAnimator` and palette resolution, but
`EndScreenRenderer` draws it in screen coordinates without the world camera. `CanvasBridge` sends
glyphs and lighting rectangles as parallel arrays,
avoiding a separate serialized object for every glyph or rectangle. Its `game-interop.js` module
handles the canvas, keyboard events and animation-frame callbacks. On coarse-pointer or touch-capable
browsers it creates the isolated `touch-controls.js` adapter: a transparent, Shadow DOM overlay with
an eight-way D-pad, Jump, Action1, Action2, gear ring, Escape and a side-flip button. The adapter fits the
canvas and overlay to the visual viewport with aspect-preserving letterboxing, including resize and
orientation changes; desktop canvas sizing is unchanged. Each key-emitting control captures one pointer
and releases its keys on cancellation, capture loss, focus loss, canvas refitting, layout changes and
disposal. A touch keeps the codes it started with until release; preset changes apply to the next touch,
so a held control stays lit without producing a fresh key press. The side-flip button tracks pointer
release or cancellation with window listeners rather than capture.
`game-interop.js` tracks keyboard and touch holds separately so releasing one source cannot release
another's held key; both forward the same `OnKeyDown(code, key, repeat)` and `OnKeyUp(code)` callbacks.
Touch sends an empty character value, avoiding text-entry and uppercase development shortcuts.
`InputState` turns keyboard state and the selected `KeyBindingsPreset` into gameplay queries and is
unchanged by touch input.

`CanvasBridge.ConfigureTouchControlsAsync` sends the active preset's four movement codes, Jump,
Action1, Action2 and GearWheel plus the independent `TouchLayout` (`Left` or `Right`). Startup and every
preset change refresh that mapping. Jump has its own zone, separate from Action1 and Action2; there
is no touch-specific key-binding preset.
`GameLoop.ToggleTouchLayout` flips the D-pad side, refreshes the overlay and saves the choice through
`GameSaveStore`; the default is `Left`. The optional `touchLayout` field in version 1 saves uses the
same stable enum names. Older saves without it use `Left`; an invalid value protects the save from
overwrite just like other invalid settings.

Audio and storage use separate adapters: `WebAudioSoundPlayer` calls `audio.js`, and
`BrowserGameSaveStorage` calls `game-storage.js`. Audio initialization immediately attempts to resume
playback if browser policy permits it. Capture-phase keyboard, pointer and touch gesture listeners
retry activation and recover suspended or interrupted contexts; no asynchronous .NET round-trip
precedes gesture activation. `GameSaveStore` validates versioned browser
progress and serializes writes. If existing data is unreadable or has an unsupported format, it logs
an error and does not overwrite that data during the session. `WorldSelectScreen` and
`GearRingScreen` hold menu state separately from their renderers; `EasterEggCode` handles Easter egg
input during world selection.

The local host serves the Blazor shell; the standalone client uses its own `wwwroot/index.html`.
The GitHub Pages workflow publishes the client and generates the asset manifest. See the
[developer guide](DeveloperGuide.md#release-performance) for local Release builds and performance.

## Startup and world loading

1. On its first render, `Home.razor` creates the browser adapters, asset provider and `GameLoop`,
   then calls `StartAsync`. The loop reads global settings and initializes audio before loading
   catalog metadata and interface assets, so gestures during loading can activate sound. It initializes
   the canvas, restores saved choices, and prepares world selection. It then configures touch controls
   with the restored key codes and layout, so the first control gesture can unlock audio.
   The catalog reads titles and thumbnails, not full playable worlds.
2. Confirming a world starts asynchronous loading and displays progress. `World2D.LoadAsync` reads
   settings and shared libraries, parses one object grid for both world dimensions and placements,
   loads assets, creates placements, and resolves links between switches and targets. Parallax art
   comes from the world folder or its explicitly selected shared set; its settings remain world-local.
   The grid can end with `//end`.
3. On success, the loop initializes the active world and enters play. It resets the physics,
   collision and animation systems, snaps the camera to its target, and seeds key-edge state from
   keys already held so those keys do not become fresh presses. On failure it logs the error and
   returns to selection rather than entering a partially loaded world.

## A playing frame

`GameLoop.OnPlayingFrameAsync` handles exit and gear-menu requests first. It advances the optional
world timer, handles equipment actions, and runs fixed physics steps when no transition is pending.
Each substep calls `PhysicsSystem.Step`, `CollisionSystem.Resolve`, then applies queued removals.
The player motor uses the preceding substep's side contacts to suppress airborne force into an
immovable wall; collision still resolves impacts and friction normally and refreshes the contacts.
The loop processes sounds and pending transitions, updates animation and follows the camera target's
occupied bounds, then builds the world and interface for drawing. A transition that completes during
the frame can end that sequence before rendering the normal playing frame.

The loop also owns the loading, world-selection, gear, exit-confirmation and result modes. Gear and
exit menus pause the playing frame. Portal travel loads a sub-world on first entry and reuses it
during the run; `Player2D.CarryOverFrom` transfers progress, and `World2D.EnterAt` selects the
arrival position. The camera and cross-frame system state reset on entering the target. A failed
portal load is logged and leaves play in the source world.

Death and completion transitions are handled after a fixed delay, not when an effect finishes:
death respawns the player if lives remain, while completion records the score and rating. During an
active transition, physics stops but feedback continues to animate. The countdown continues during
death and portal feedback; it does not advance in menus or while loading. `GameLoop` guards against
overlapping animation-frame callbacks during asynchronous operations, including world loading, so a
second frame does not re-enter an unfinished one.

When `Home.razor` is disposed, it first calls `GameLoop.Stop()` and then disposes the browser
adapters. The loop checks its stopped flag around asynchronous work to avoid starting further
browser calls; an interop call already in flight can still complete or fail.
