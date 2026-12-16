# ASCII Hero — Feature overview

AsciiHero is a browser-based retro platform game engine built with C# and .NET 10 (Blazor
WebAssembly). Everything you see is ASCII, but movement, physics and scrolling are smooth and
modern.

This page is a tour of what the engine lets you build. For exact syntax, see
[AssetFormat.md](AssetFormat.md). For internals, see [Structure.md](Structure.md) and
[Architecture.md](Architecture.md).

## Why you might like it

- **Everything is plain text.** Sprites, worlds, colors, materials and sounds are `.txt`/`.ini`
  files that you can edit in Notepad. There are no binary formats, no editor tools and no
  recompiling.
- **Data-driven.** Most new content is a new file, not new code.
- **Smooth, not blocky.** The ASCII grid is only how the game is drawn. Physics and movement use
  continuous coordinates.
- **Light sets the mood.** Dark rooms, flickering lamps and daylight through opening gates, all
  configured in text assets rather than code.
- **Runs anywhere a browser does.** It is published as a static site, with no server needed.

## World design

- **Freely sized worlds** with smooth horizontal and vertical camera scrolling.
- **Layered world files.** A background layer is drawn in characters, foreground colors and
  background colors. A separate object layer places things in the world.
- **Parallax layer.** An optional strip along the top of a world, such as a starry night sky,
  repeats sideways and scrolls slower than the world for a sense of depth. It is drawn and colored
  like a sprite, can animate like one (twinkling stars) and can drift by itself (passing clouds).
  Optional day and night versions, or dawn, day, dusk and night versions, follow the player's local
  time of day.
- **Decorations.** `BackgroundDecoration` and `ForegroundDecoration` placements add purely visual
  scenery behind or in front of everything, including the player. They can animate and give off
  light, and never take part in physics.
- **Draw order by kind.** Objects overlap in a fixed order of kinds: background decorations, static
  things, kinematic, dynamic, throwables, the player, effects, then foreground decorations. No
  per-object depth setting is needed.
- **Simple placement codes.** Put a single-character code in the object grid, such as a digit
  (`0`-`9`) or a letter (`A`-`Z`), and map each code to an object type in the world's `objects.ini`.
  A marker is needed only at an object's anchor cell, however large the object is.
- **Reusable object types.** Each code defines an object type that can be placed any number of
  times. Digits and letters provide 36 codes; additional symbols can extend this. Every placement
  shares its type's tuning. Give one instance its own code to make it special, for example a faster
  enemy.
- **Tileable pieces.** Use `Span` to repeat a small unit, optionally preserving fixed ends and a
  matching light mask. A placement can also assemble reusable static sprite components into one
  object; see [AssetFormat.md](AssetFormat.md#25-tileable-assets).
- **Materials-only objects.** Declare a `Material`, `Width` and `Height` to get a solid block with
  no sprite files.
- **Per-placement overrides.** Reuse one sprite with a different material, colors or glyph for each
  placement. `Material`, `Friction`, `Restitution` and `Density` can each be overridden
  independently.
- **Behavior flags on any object.** `Passable` makes solid-looking terrain walk-through, for example
  a secret passage. `Climbable` lets the player climb it (e.g. an upright ladder, pipe or rope).
  `Hangable` lets the player hang from it (e.g. a lying-flat pipe, ladder or rope). Combine them
  freely.
- **Room darkness and sprite lighting.** Signed `LightingArea` rectangles darken or brighten parts
  of the world. Animated sprite `_light.txt` masks illuminate local areas, follow moving or carried
  objects, and can flicker with their artwork. Existing switches control areas and light-producing
  devices; the interface stays unaffected. Solid level structure blocks sprite light and gate
  daylight.
- **Configurable display.** `Settings.ini` sets the font, cell size and viewport size in columns and
  rows.
- **Camera control.** The camera follows the player by default. Mark any body with `CameraTarget =
  true` to follow that instead.
- **World-selection screen.** Each world can ship an optional (animated) ASCII thumbnail and a
  title. Worlds are listed in `Worlds.ini`. Up/Down changes the control preset; preset definitions
  are editable in `Global/Settings.ini`.
- **Timed worlds.** Give a world a countdown timer by adding `Timer = 02:30` under `[World]` in its
  settings file. Leave it out for no time limit. Reach the finish flag before time runs out, or the
  run ends with a "Time's Up!" screen. The clock glows and ticks during the last 10 seconds. Time
  carries across lost lives and sub-worlds, but pauses in the gear and exit menus.
- **Per-world overrides.** A world can override or extend sprites, the color palette, materials and
  sounds. It needs only its own files, and everything else falls back to `Global/`.

## Lighting

- **Dark rooms and bright areas.** Place `LightingArea` rectangles with signed percentages: positive
  darkens toward black, negative brightens toward white, and zero leaves the world unchanged.
- **Shaped, animated lights.** Optional sprite `_light.txt` grids describe circles, beams or other
  shapes independently of visible artwork and collision size. Masks follow the active frame, so a
  flame and its light flicker together, and lights move with loose or carried objects.
- **Character-grid lighting.** Beams and sprite lights share a world-cell grid. Partial coverage
  blends brightness across neighbouring cells while artwork and camera movement stay smooth.
- **Switchable lighting.** Existing switches can enable lighting areas or swap a lamp's off/on
  clips. A source can reveal only part of a dark room without removing the room's darkness.
- **Daylight through gates.** Doors and hatches can cast distance-fading light, optionally tilted,
  widened or narrowed independently at each edge, that brightens and dims with the displayed opening
  animation. Opening direction and light direction are independent; doors can expand left or right,
  hatches up or down.
- **Placement dimming and tinting.** Reuse the same sprite with `DimLight`: 0 preserves its light
  masks, 50 halves every cell's strength, and 100 removes their effect. `LightColor` optionally
  tints emitted light using the world palette. Gate beams use `LightStrength` and remain untinted.
- **Predictable blending.** Overlapping darkness uses the strongest value rather than stacking; gate
  daylight and sprite emission add together up to full strength to remove local darkness. Only
  sprite emission adds glow, white by default; overlapping colors blend by strength. Gate beams
  alone never exceed daylight. Current oil torches are dimmed by 50% for a softer flame, leaving
  undimmed headroom for brighter lamps. Negative lighting areas retain their authored brightening.
  Lighting affects the world, not the HUD or menus. Solid objects cast shadows from each light
  separately; ambient lighting areas are not shadowed and light blocking is not material-based.

## Object types (`Kind`)

| Kind | What it is |
|---|---|
| `Player` | Spawn point and hero sprite |
| `StaticObject` | Immovable terrain such as platforms and walls |
| `DynamicObject` | Moves under gravity or its own velocity, for example a bouncing ball |
| `ThrowableObject` | A loose object (for example a stone) the player picks up and throws at enemies |
| `KinematicObject` | Moves on a predefined path, never affected by gravity, so it suits moving platforms; riders are carried along |
| `StaticHazard` | Non-moving danger such as spikes or toxic plants |
| `DynamicHazard` | A hazard that moves like a `DynamicObject`, such as a patrolling creature or a flying insect |
| `KinematicHazard` | A hazard that moves like a `KinematicObject`, such as a saw blade or laser |
| `Collectable` | A non-solid pickup with a configurable effect |
| `Gate` | A door or hatch: solid while closed, passable while open. Opened by a key or a switch |
| `Switch` | A button or lever the player operates with Action1 |
| `Device` | A machine such as a fan, lamp or pump that a switch turns on and off |
| `FlowZone` | A moving medium, such as a river or a wind tunnel |
| `LightingArea` | A purely visual rectangle that darkens or brightens the world, optionally switch-controlled |
| `BackgroundDecoration` | Purely visual scenery drawn behind every other object; can animate and give off light |
| `ForegroundDecoration` | Purely visual scenery drawn in front of every object, the player included |

### Collectables (`Type`)

- `Diamond` adds 1 to the score (diamonds).
- `Ring` counts a ring and adds 5 to the score; every 25 rings (per world by default) give an extra
  life. Does not heal.
- **Completion medals.** Finish a world with 10 points for Bronze, 50 for Silver or 100 for Gold.
  Worlds can set their own targets with `[World] BronzeScore`, `SilverScore` and `GoldScore`. The
  completion screen shows your animated medal; below Bronze, there is no medal. Medals aren't saved
  after the run.
- `Checkpoint` sets the player's respawn point.
- `WorldEnd` finishes the world.
- `Key` opens the gate with the same `Lock` (see below).
- One shipped HealthPack can be carried, even at full health. Its container's `[Capability.Healing]`
  restores only the health needed, retaining unused healing. The non-refillable pack drops
  automatically when depleted but can be picked up and moved; Action2 also drops it. A usable pack
  replaces a carried empty one.
- One shipped JetPack can be carried; its container's `[Capability.Thrust]` uses fuel while Action1
  is held. The jetpack is refillable, remains carried when empty, and accepts matching fuel
  supplies. A usable jetpack replaces a carried empty one. Action2 drops it at any fill level; it
  keeps its contents and can be picked up again.
- One portable torch can be carried, off by default, with two minutes of refillable Oil. Action1
  toggles it and Action2 drops it; a lit drop continues burning. Selecting another gear switches it
  off; reselection or refill does not ignite an extinguished torch. Refilling an already lit torch
  keeps it burning. Empty torches remain carried. Walk, jump and climb/shimmy are allowed; crawl,
  hang, clamber and swim are blocked, including when empty. It is drawn in front of the upright/idle
  and jumping player, behind climb and shimmy poses. Oil consumption pauses with simulation; the
  gear icon shows only the fixture. Pickup plays a subtle rising chime; dropping plays the matching
  reversed pitch sweep. A LampOil can on the right-hand building's roof in Ancient's main world
  supplies 120 Oil, enough for a full refill. It is collected only when a carried torch has room,
  even if unselected.
- Resource gear is refillable when its sprite's `[Resource]` has a `ResourceType`; otherwise it
  drops automatically when depleted by use. Supplies stay put when no matching carried item has
  room. Drops persist between sub-worlds but reset on a new world selection.

Add `EffectClip` to play an animation on pickup. Add `EffectPersists = true` to leave the effect
behind as a permanent "already used" marker, for example a lit checkpoint.

### Gates, keys and switches

- **Gates.** A gate can use separate closed/open clips or one timed, one-shot `Clip`, with the first
  frame closed and the last frame open. It becomes passable while open and uses the closed frame's
  shape for closing collision, refusing to close over a solid moving object. Optional
  `OpenDirection` changes its expansion anchor; optional `LightDirection`, `LightDepth` and
  `LightStrength` add a beam beside the closed doorway that follows displayed opening progress;
  optional `LightAngleTop`/`Bottom` or `LightAngleLeft`/`Right` steer, widen or narrow its edges.
- **Keys.** A key carries a `Lock` name and toggles a matching gate when the player selects the Key
  gear and presses Action1 beside it. The key is never used up.
- **Switches.** A switch drives every gate, device, flow zone, lighting area or kinematic object
  with the same `Link` name. Switches can toggle or latch on; a blocked linked gate prevents the
  whole operation.

### Enemies and moving hazards

- **Patrol behavior** with `Patrol = true`, using force-based movement.
- **Bounded patrol ranges** with `PatrolMinX`/`PatrolMaxX` and `PatrolMinY`/`PatrolMaxY`. X and Y
  can be combined for diagonal patrols. If you set no range, the hazard patrols the full world
  width.
- **Tunable feel** with `PatrolForceMultiplierX`/`Y`, cruise speed keys and `PatrolMaxForceX`/`Y`
  force caps.
- **Flying enemies** by giving a hazard vertical force with `PatrolMaxForceY`; gravity stays on.
- **Attacking hazards.** A patrolling dynamic hazard can set `Attacker = true` to chase a nearby
  player, even beyond its patrol bounds, and return to patrol when the player escapes. `AttackRange`
  defaults to 8 character widths; `RetreatRange` defaults to 1.25 times that distance. The distance
  calculation accounts for character cells being twice as tall as they are wide, so one row counts
  as two character widths. Walkers chase horizontally; fliers can also chase vertically. A hazard
  configured to stay on its platform remains limited to that platform.
- **Automatic facing.** Hazards turn to face their direction of travel and play their
  `move_left`/`move_right` clips.
- **Stompable enemies.** A killable hazard is squashed when the player lands on top hard enough
  (`KillImpactSpeed`); a gentler landing, or running into its side however fast, hurts instead. The
  defeated hazard can play its `KillSound`; when the player is hurt, the player's own `HurtSound` or
  `KillSound` plays instead.
- **Enemy health.** A killable hazard has `Health` (default 1), just like the player. A squash or a
  thrown object takes some of it; a hit it survives plays its `HurtEffectClip` and `HurtSound` and
  gives it a short safe moment, and a squashed survivor bounces the player off. When its health runs
  out it is defeated for good, leaving its `died` clip behind as harmless remains; a flying or
  falling enemy's remains drop to the floor and stay, and everything passes through them.

### Throwing and gear

- **Throwable objects.** Walk into a `ThrowableObject` to pick it up; Action1 throws it (when no
  switch is in reach) in the direction the player last faced, at its own speed and angle. It bounces
  and settles by its material, and hurts an enemy it hits fast enough. Once it lies loose, enemies
  walk through it instead of pushing it along.
- **Reusable or single-use.** A reusable object (a stone) can be picked up again after it lands; a
  single-use one is gone after its first hit or landing.
- **Gear.** Carried items are kept as gear, listed game-wide in `Global/Settings.ini` `[Gear]`. Each
  slot references a monochrome sprite clip; the HUD gear box and ring render the same icon with the
  active interface colors. The gear box can show a resource percentage or amount; the ring shows it
  alongside the count. Action1 interacts with the selected gear; Action2 drops selected resource
  gear, whether refillable or not.
- **Gear ring.** Hold `Tab` to pause the game and open a ring of all listed gear out of the box.
  Left/Right or number keys `1`-`9` highlight gear; release `Tab` to take it or press `Esc` to
  cancel. Empty slots remain visible with a dim count.

## Sprites and animation

- **Layered sprite files.** Each clip has characters and optional foreground/background color and
  light layers. Materials are selected per object, not drawn as a layer. Sizes are inferred from the
  content; light masks may extend beyond the artwork.
- **Multiple clips per sprite**, such as `idle`, `walk_left` and `walk_right`.
- **Multi-frame animation**, with frames separated by `//end` in the file.
- **Playback modes:** `Loop`, `PingPong` and `Once`, with configurable frame duration and start
  frame.
- **Idle animation**, so characters need not be static. For example, a player can blink while
  standing.
- **Static shape variants.** Frames without animation can describe interchangeable silhouettes.
- **Stance and pose system.** A sprite can define Walk, Crawl, Climb, Hang, Clamber and Swim poses,
  with facing-aware clips.
- **Clip folders.** Complex sprites can group clips into per-stance subfolders.
- **Effect clips.** Play effect animations for events such as taking a hit or reaching a checkpoint.

## Color

- **Colors are part of the ASCII language.** Each cell has a foreground and a background color.
- **One-character color codes** (`0`-`9`, `A`-`Z`) map to a shared palette in `ColorPalette.ini`. A
  preview page is included.
- **Layered defaults:** a per-cell code, then an asset default, then a world default, then the
  interface color. A sprite can therefore be one color with no color files at all.
- **World palettes.** A world can add or recolor codes, for example icy blues for a winter world.

## Materials and physics

- **Named materials** in `MaterialLibrary.ini` define `Density`, `Friction` and `Restitution`, plus
  an optional glyph and colors.
- **Whole-object materials.** Set a `DefaultMaterial` per sprite or initial clip; combine materials
  by placing separate objects.
- **Realistic contact response.** Bounce and friction come from both bodies' materials combined.
  Slick ice and grippy rubber behave differently. Slow impacts settle instead of bouncing forever,
  and a body with enough grip stays put when pushed.
- **Mass from material.** A body's mass is its material's density times its size, so a crate made of
  a heavier material is harder to push.
- **Riding and pushing.** Friction drags whatever stands on a moving body. Walking and jumping push
  back on a movable support.
- **Stacking.** Dynamic bodies such as crates can be stacked into towers and pyramids. A body only
  stays put while its center of mass is over what it stands on; one hanging too far over an edge
  slides off and falls. The player keeps its footing a little further out, with about half a foot on
  the edge.
- **Fluids and media.** Bodies in `Water`-like materials get buoyancy and quadratic drag. Swimming
  through a viscous medium is harder than walking on land.
- **Flowing media.** A `FlowZone` makes a medium move, such as a river or a wind tunnel.
- **Reduced tunnelling.** Fast-moving bodies are simulated in smaller steps to reduce the risk of
  passing through thin walls; extreme speeds can still exceed the substep limit.
- **Tunable per placement:** `Restitution`, `InitialVelocityX`/`Y`, and the exceptional
  `GravityAffected` opt-out; gravity is enabled by default on dynamic bodies.
- **Custom materials.** Add your own, for example a low-friction `Ice`, to the global library or to
  a single world.

## Player abilities

- Walk and crawl, with configurable `WalkSpeed` and `CrawlSpeed`; `MotorForceMultiplier` sets how
  quickly the player reaches its target speed in any movement.
- Jump from the ground, a climbable, a hanging surface, or while airborne against or very close to a
  solid wall. Grip limits climb, hang and upward wall push-offs; a slippery wall gives less upward
  lift.
- **Climb** climbable objects, from any side including mid-air, with sideways step-off.
- **Hang and shimmy** from hangable objects. Pull up into a compact clamber pose, swing off with a
  jump, or let go.
- **Swim** through water and other fluids.
- Lives, a health bar with per-hazard damage, rings, respawn and checkpoints.
- Gentle fall damage when landing from too high (configurable `FallDamage` and
  `FallDamageImpactSpeed`).
- A short safe window after a hazard hit, so the same or another hazard can't hit again right away.

Climbable and hangable surfaces are ordinary terrain objects marked with `Climbable = true` or
`Hangable = true` in their `objects.ini` section. They are usually also marked `Passable = true`.

## Sound

- **Synthesized audio.** No audio files are needed. Sounds are described in `SoundLibrary.ini` with
  a waveform (`Square`, `Triangle`, `Sawtooth`, `Sine` or `Noise`), a pitch slide, a duration, a
  volume, an attack and an optional vibrato.
- **Reference by name** from event-specific placement keys: `CollectSound`, `UseSound`, `DropSound`,
  `HitSound`, `OperateSound`, `HurtSound`, `KillSound`, `PortalEnteredSound` and
  `PortalArrivedSound`, or from a sprite's `[Sounds]` section. The damaged player's or hazard's own
  `HurtSound` or `KillSound` plays for non-fatal or fatal damage, including falls. A throwable's
  `HitSound` plays on solid impacts, independently of hazard damage.
- **Per-pose footstep sounds.** `[Sounds]` maps a pose (`Walk`, `Crawl`, `Climb`, `Shimmy`, `Hang`,
  `Clamber`, `Swim`) to a sound played on each animation frame step. `Jump` plays once on upward
  take-off or wall push-off; `Land` plays when the airborne player lands.
- **Pickup cues.** Supplies (including LampOil and JetFuel) share the very subtle `Pickup` sound,
  with no matching drop sound. Gear items, diamonds and rings retain their distinct pickup cues;
  checkpoint and world-completion cues are also separate.
- **Built-in sounds** in the global library include `Pickup`, `DiamondPickup`, `RingPickup`,
  `KeyPickup`, `KeyTurn`, `DoorMove`, `HatchMove`, `ButtonPress`, `LeverPull`, `Checkpoint`,
  `WorldEnd`, `PlayerHurt`, `PlayerKill`, `HazardKill`, `ThrowableUse`, `Jump`, `Land`, `Step`,
  `SoftStep`, `Grab`, `SoftGrab` (a softer grip for Clamber), `Splash`, `PortalEnteredWoosh`,
  `PortalArrivedWoosh`, `MenuMove` and `MenuSelect` (subtle sounds for moving through the world
  selection menu and choosing a world).
- **Per-world sound overrides.** A world can replace or add sounds with its own `SoundLibrary.ini`.
- **Global switches.** `Settings.ini` has `Enabled` and `MasterVolume` for sound.
- **Silence is a valid choice.** A sound that is not named is never played.

## Authoring workflow

1. Draw the sprite in `{Asset}_{clip}_characters.txt`, plus optional color layers.
2. Describe it in `{Asset}_settings.ini`.
3. Give it a code in your world's `objects.ini`.
4. Type the code into `objects.txt`.
5. Reload the browser.

## Under the hood

- Game logic is independent of the Blazor UI. The real-time loop does not use component rendering.
- JavaScript interop is minimal and isolated.
- It uses no game engines or third-party packages.
- Assets are loaded over HTTP and fall back from world to global by asset name.

## Known limitations and planned work

- Attacking hazards do not use line of sight, jump, or navigate around obstacles when chasing.
- Kinematic objects patrol between bounds (braking smoothly at each end) or move at constant
  velocity. Arbitrary movement paths are not supported yet.
- Running surfaces (conveyors, running ropes) only move in a straight line (Left, Right, Up or
  Down); when they carry the player past their end, the player simply lets go.
- Buttons and levers are operated only by the player; enemies cannot flip them yet.
- Respawn has no invulnerability window.

See [Design.md](Design.md#planned--future-work) for the full list.
