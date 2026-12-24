# ASCII Hero — Architecture

## Platform

- .NET 10, C#
- Blazor Web App with WebAssembly interactivity
- HTML5 Canvas as the rendering surface
- The game runs entirely client-side in WebAssembly.

## Architecture boundary

Blazor provides the application host and surrounding UI (navigation, layout, pages). The game itself
is an independent C# game system that does not depend on Blazor's component rendering model.

## Coordinate system

- Game entities use floating-point world coordinates ("cells"), not integer grid cells.
- The ASCII character grid is a rendering concept only — physics and movement must never be
  quantized to it.
- World coordinates are converted to screen/pixel coordinates during rendering via the camera
  transform, enabling smooth sub-cell movement.

## Game loop

The game loop is independent of Blazor component rendering and is responsible for: reading input,
updating game state/physics, updating the camera, and rendering the current frame.

`StateHasChanged` is never used as the real-time game loop. Instead, the loop is driven by
JavaScript's `requestAnimationFrame`, which calls back into C# once per frame.

## Rendering

- HTML5 Canvas is the only rendering surface — no DOM elements or Razor components are used to
  render the game world.
- The renderer converts game state into ASCII glyphs and draws them on Canvas at pixel positions
  derived from the camera transform, so glyphs can move smoothly even though the visual language is
  grid-based.
- A separate, reusable in-memory lighting mask composites black, white or colored adjustments after
  world glyphs and foreground decoration, before the interface. C# supplies visible lighting
  rectangles, gate beams scaled to their displayed opening animation, and animated sprite light
  cells. Gate daylight and emitted sprite light accumulate separately by fractional coverage of
  whole world character cells before the camera transform and viewport clipping. Optional
  source-specific vertical smoothing blends each cell with its vertical neighbors into uniform
  upper/lower halves; other sources retain whole-cell adjustments. Both strengths combine to remove
  darkness, but only emitted sprite light adds glow; gate beams never exceed daylight on their own.
  C# resolves area overlap, source saturation and weighted emission colors into non-overlapping mask
  rectangles. A separate screen-space mask reuses the same rasterizer for translucent black
  interface panels, after world lighting and before interface glyphs. JavaScript only rasterizes and
  composites the masks; it owns no lighting rules. Lighting never changes physics or collision
  geometry.
- The game renders using a single bundled bitmap font (WebPlus IBM VGA 8x16, a CP437 superset with
  extra Unicode glyphs), scaled to a fixed pixel cell size configured in `Global/Settings.ini`
  (`[Render] FontWidthPixels`/`FontHeightPixels`) and confirmed back to C# as `CellMetrics`, so the
  world grid stays consistent.

## JavaScript interop

- Interop is limited to browser capabilities that are impractical in C# (Canvas 2D context, keyboard
  events, `requestAnimationFrame`, audio and local storage).
- Interop is isolated behind C# adapters (`CanvasBridge`, `WebAudioSoundPlayer` and
  `BrowserGameSaveStorage`); game logic must never depend directly on JavaScript APIs.

## Input

Keyboard input is captured at the browser boundary and exposed to the C# game as game-oriented input
state. Gameplay code never depends directly on DOM keyboard events. JavaScript forwards both the
physical `KeyboardEvent.code` and the character-producing `KeyboardEvent.key`, plus repeat state;
C# uses `code` for gameplay edge detection and `key` for text-like recognition. This keeps keyboard
layout and modifier handling separate. Tab browser focus movement and Page Up/Down page scrolling are
also suppressed at the browser boundary.

World selection accepts a small sequence of text-like uppercase key presses only after the menu
intro has completed: `AMIGA`, `ATARI`, and `BREAKOUT` each map to a nested hidden world under
`Worlds/_EasterEggs`. Matching letters still operate menu directions, but other matching keys are
consumed so they cannot confirm a world. Repeated keys are ignored until keyup, and a mismatch
resets the sequence while still reaching normal menu input. Shift and Caps Lock do not interrupt
entry. This recognition is menu-only and does not alter the
normal `WorldSelecting`/`LoadingWorld`/`Playing` state transitions.

## Physics

The physics system has one core (force integration, collision detection and resolution, ambient
medium) shared by every body regardless of category, and a thin layer of per-category behavior
(player input, hazard patrol AI, kinematic platform scripting) that only ever plugs into that core
by implementing a capability interface — it never reimplements or bypasses the core's own
force/collision/medium math.

- Physics operates on continuous world coordinates.
- Collision detection operates on game-world geometry, not rendered ASCII characters.
- Every body in the world — static or moving, player or otherwise — lives in one generic
  `World2D.Objects` list. `PhysicsSystem`, `CollisionSystem`, and `WorldRenderer` iterate this
  single list and filter by capability interface (`IPhysicsBody`, `IGravityAffected`, `IHazardBody`,
  `ICollectableBody`, `ICollectorBody`) rather than by concrete type or by maintaining separate
  per-category collections — adding a new object category (e.g. a moving hazard) does not require
  touching every system's iteration logic.
- World edges are a contact-free safety net, not physical surfaces: they clamp moving bodies and
  reflect incoming velocity using restitution, but have no material, friction or contacts. Worlds
  provide their own floors and walls.
- Every body's physical properties — `Density`, `Friction`, `Restitution` — are resolved once at
  spawn time from a named material (`Body2D.MaterialName`, selected from the placement, initial
  clip, then sprite default) looked up in `World2D.Materials` (a `MaterialLibrary` that merges
  `Global/MaterialLibrary.ini` with an optional world-local override, mirroring `ColorPalette`'s
  Global+World pattern); `Mass` is always computed once at spawn from the resolved `Density` and the
  body's spawn footprint (`Density * Size.X * Size.Y`) and stays fixed when the pose changes, rather
  than being independently overridable. A world placement's ini section can override the resolved
  material name via `Material`, or just the resulting `Restitution` via `Restitution`, without
  needing a distinct sprite asset. `CollisionSystem` combines two contacting bodies' `Friction` as
  the geometric mean and `Restitution` as a `Hardness`-weighted average favoring the softer body
  (`CombineFriction`/`CombineRestitution`, see docs/Decisions.md), with no bounce below a small
  resting impact speed.
- Every moving body — the player included — integrates via a per-frame, mass-scaled force
  accumulator (`PhysicsSystem.StepMovingBodyWithForces`). Gravity enters as `mass * world.Gravity`
  by default; `GravityAffected = false` is reserved for deliberately weightless objects. A normal
  body that stays aloft must oppose gravity with buoyancy, patrol thrust or another real force. A
  body's own `IPatrolBody.PatrolForce`/`IMotorBody.MotorForce` (e.g. the player's
  proportional-to-speed-gap locomotion "motor" force computed by `PhysicsSystem.UpdateMotorForce`)
  are summed into a net force, converted to acceleration via `a = F / mass`, and integrated into
  velocity — for a gravity-only body this is numerically identical to a direct `velocity.Y +=
  gravity * dt`, but it is the extension point for any non-gravity force source. Walking/crawling is
  limited by the real grip (combined friction x weight) and pushes a movable support the other way.
  Climbing/hanging use the same motor, limited by combined friction times a mass-scaled clamping
  strength independent of gravity, and relative to the gripped surface's carry velocity. Gravity
  remains a load on the grip. Hanging uses the same force-limited motor to catch and align the hands
  rather than directly resetting position or velocity. Ground, grip and wall jumps use bounded
  instantaneous push-off impulses relative to the support, with an equal and opposite reaction on
  finite-mass supports. Grip limits climb, hang and upward wall impulses; a straight ground jump
  acts normal to the floor and does not require friction. There is no separate constraint-solver
  "normal force" term; a resting body's velocity along the contact normal is instead resolved by
  `CollisionSystem`'s own impulse-based response each frame it remains in contact (see below). The
  exception is a sleeping body (a group of movable objects that has come to rest, see
  `SleepSystem`): it is not integrated or re-resolved until something disturbs it.
- Every body lives in an ambient medium (`Body2D.CurrentMedium`), resolved fresh each frame by
  `PhysicsSystem` — `Air` by default, overridden to whichever overlapping `Medium = true` placement
  (e.g. a `Water` volume) has the highest material `Density`. Any `IMediumAffected` body then
  receives two further terms in the same force accumulator: buoyancy (Archimedes' principle — the
  medium's density times the body's own resolved volume, opposing gravity) and drag (a quadratic,
  velocity-squared force scaled by the medium's `Viscosity`, physically correct for fluid drag at
  ordinary speeds, and by the body's own frontal area, so a bigger body of the same material feels
  proportionally more resistance than a smaller one). Both terms are further scaled by the body's
  own submerged fraction (how much of its vertical extent actually overlaps the resolved medium
  volume, 0 to 1), so a body only grazing a medium's surface receives proportionally less force than
  one fully submerged — this is what keeps a surface-floating body from visibly bouncing at the
  waterline. This is deliberately distinct from `Friction`/`Restitution`, which only act at
  solid-contact time — buoyancy/drag act continuously while immersed, independent of any contact.
- A body's own actively-generated force/impulse (walk/patrol motor force, jump-off velocity kicks)
  is never scaled by the medium; a medium resists it only through the passive buoyancy/drag above.
- Collision resolution between two finite-mass moving bodies (`CollisionSystem.ResolveAgainstMover`,
  sharing its math with solid-vs-mover resolution via `ResolveAgainstOtherBody`/`ResolveContact`)
  splits position correction by relative mass (a heavier body yields less ground than a lighter one)
  and resolves the along-normal velocity response via a standard 1D mass-weighted impulse (`j =
  -(1+e) * relativeVelocity / (1/mA
  + 1/mB)`), rather than each body independently reflecting its own velocity. The tangential
    (along-surface) component is then damped via real Coulomb friction (`ApplyCoulombFriction`),
    capped by the normal impulse magnitude just resolved at that same contact.
- Platform collision and moving-body-vs-moving-body collision (e.g. the player and a dynamic object)
  are both resolved against `IPhysicsBody` generically — there is no per-concrete-type collision
  method. Their collision response uses the materials of both contacting bodies.
- A kinematic body (`KinematicObject2D`, e.g. a moving platform) is immovable
  (`MotionMode.Kinematic`, `IsImmovable`: immune to collision response — nothing corrects its own
  position/velocity) while also implementing `IPhysicsBody` with a real, self-driven `Velocity`.
  `CollisionSystem`'s solid-collision math (`ResolveAgainstOtherBody`/`ResolveContact`) treats that
  solid's own velocity as the collision's reference frame — computing the normal-impulse response
  and Coulomb friction on the other body's velocity *relative to* the solid, then adding the solid's
  velocity back — rather than assuming every solid is stationary. For ordinary terrain (velocity
  zero) this reduces to exactly the prior math; for a moving platform, friction naturally drags a
  resting rider along toward matching the platform's own velocity (a grippy material carries the
  rider more than a slick one).
- That velocity-matching, combined with `PhysicsSystem` integrating velocity into `Position` each
  frame *before* `CollisionSystem.Resolve`, carries a rider along a moving platform on both axes
  with no special-casing: the ordinary landing-snap correction re-running against the platform's
  current (already-moved) position every frame closes the platform-carry gap on its own. No separate
  carry or re-seat mechanism is needed (see docs/Decisions.md).
- Hazard contact is resolved generically: any `IPhysicsBody` overlapping any `IHazardBody` in
  `World2D.Objects` is detected, with no concrete-type checks on either side. A fresh hit on the
  player removes the hazard's `Damage` (a share of the health bar) and an empty bar costs a life
  (see docs/Decisions.md).
- Collectable pickup is resolved similarly, but narrower: only a body implementing `ICollectorBody`
  (e.g. the player) overlapping an `ICollectableBody` triggers a pickup — a non-collector moving
  body (the bouncing ball, a hazard) can physically collide with a collectable without consuming it.
  A picked-up collectable is queued for removal via `World2D.QueueRemoval` and actually removed from
  `Objects` once per frame via `World2D.ApplyPendingRemovals` — removal is always deferred to
  end-of-frame so no system mutates `Objects` while iterating it.
- Numeric values parsed from world/asset `.ini` files always use `CultureInfo.InvariantCulture`,
  never the current culture — otherwise a decimal point in a value like `1.0` can be silently
  misread as a thousands separator under some locales, corrupting the value.

## Camera

- The camera follows an explicit target (`World2D.CameraTarget`), not a hardcoded reference to the
  player. A world's object placement data can designate a different body (e.g. a dynamic object) as
  the camera target; see [AssetFormat.md](AssetFormat.md).
- Camera scrolling uses a "dead zone": the camera only moves once its target approaches within a
  margin of the current viewport's edge (separate horizontal and vertical margins, set game-wide in
  `Global/Settings.ini`), rather than re-centering on every frame of target movement.
- The camera's position is always clamped to the world's own bounds, so it never reveals space
  beyond the world and a target near a world edge can reach the true edge of the screen instead of
  the camera trying (and failing) to keep it centered.

## World identity and asset paths

A world name is a relative folder identifier beneath `Assets/Worlds`, using `/` separators. For
example, `_EasterEggs/Amiga` identifies `Assets/Worlds/_EasterEggs/Amiga`, while `Amiga` remains
that world's file stem for `Amiga_settings.ini`, `Amiga_objects.*`, thumbnails, art layers,
parallax files and sub-world prefixes. `WorldCatalog` and `World2D.LoadAsync` therefore keep the
full identifier for folder and world-local resolution, but call `AssetPathResolver.GetFileStem` for
asset filenames. Sub-world paths and sprite resolution use the same nested-folder rule.

`Global/Worlds.ini` is an authored catalog of visible selection entries, not a filesystem discovery
list. Hidden worlds can remain nested under `Assets/Worlds` and are omitted by the catalog; the
deploy asset manifest recursively includes their files. Nested identifiers allow the hidden worlds
to use the normal catalog metadata, world loader, sprite, palette and material fallback paths even
though they do not appear on the selection screen.

## Build and performance

The game is CPU-bound (physics, glyph building, interop), and the browser only runs it at full speed
when it is compiled ahead of time:

- `ASCII Hero.Client.csproj` sets `RunAOTCompilation`, which compiles the app to native WebAssembly.
  It applies **only to `dotnet publish`**; F5, `dotnet run` and `dotnet watch` interpret the IL
  instead.
- The published build is `dotnet publish "ASCII Hero/ASCII Hero.Client/ASCII Hero.Client.csproj" -c
  Release -p:StandaloneBuild=true` - the same command as the GitHub Pages workflow
  (`.github/workflows/deploy-gh-pages.yml`). Publishing needs the WebAssembly workload
  (`wasm-tools`), which the workflow restores.
- Frame rate must be judged only in the published Release build, never in an F5/debug run: the
  interpreted build was measured at roughly a tenth of the published speed (e.g. ~16 FPS versus a
  steady ~60 FPS in the same world). The `F` overlay shows the FPS.
- `tools/Run-ReleaseLocal.ps1` publishes that Release build locally, writes `Assets/manifest.txt`
  the way the workflow does, serves it at `http://127.0.0.1:8090/ASCII-Hero/` and opens it in an
  Edge app window. The standalone build uses a `base href` of `/ASCII-Hero/`, so it must be served
  under that path; served at the server root it stays on "Loading...". In Visual Studio, pick the
  **Release (AOT)** launch profile (the arrow next to the green Start button) and use Start Without
  Debugging (Ctrl+F5); it runs this script in a PowerShell window.
- A browser can still run the published game slowly: Edge's Enhanced Security (Settings > Security,
  "Enhance your security on the web") disables the JavaScript JIT for non-localhost sites, which
  dropped the hosted game to ~6-17 FPS while the same files ran at 60 FPS on localhost, in Chrome
  and in a fresh profile. If the hosted game is slow in Edge only, turn that setting off (or add
  the site as an exception) before suspecting the game.
- Per-frame hot paths avoid allocation-heavy constructs (LINQ chains, per-item objects across
  interop). Glyphs and lighting cross the C#/JS boundary as flat parallel arrays (see
  `CanvasBridge`).

## Dependencies

Prefer built-in .NET and Blazor platform APIs. Do not add game engines, frameworks, or NuGet
packages unless there is a concrete, explicitly justified architectural reason.

