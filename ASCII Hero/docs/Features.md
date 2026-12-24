# ASCII Hero — Feature overview

AsciiHero is a browser-based retro platform game. Everything you see is ASCII, but movement,
physics and scrolling are smooth and modern.

This page is a tour of what the engine lets you build. For exact syntax, see
[AssetFormat.md](AssetFormat.md). For internals, see [Structure.md](Structure.md) and
[Architecture.md](Architecture.md).

## Why you might like it

- **Everything is plain text.** Sprites, worlds, colors, materials and sounds are `.txt`/`.ini`
  files that you can edit in Notepad, without a dedicated editor.
- **Smooth, not blocky.** The character grid determines the artwork, while movement and scrolling
  remain fluid instead of snapping to cells.
- **Light sets the mood.** Dark rooms, flickering lamps and daylight through opening gates are
  configured in text assets.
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
  title. Worlds are listed in `Worlds.ini`. Up/Down changes the control preset; Page Up/Down changes
  the interface color. Both choices are saved in browser local storage when available. Presets and
  colors are editable in `Global/Settings.ini` and `Global/InterfaceColors.ini`, respectively.
- **Timed worlds.** Give a world a countdown timer by adding `Timer = 02:30` under `[World]` in its
  settings file. Leave it out for no time limit. Reach the finish flag before time runs out, or the
  run ends with a "Time's Up!" screen. The clock glows and ticks during the last 10 seconds. Time
  carries across lost lives and sub-worlds, but pauses in the gear and exit menus.
- **Completion medals.** Finish a world with 10 points for Bronze, 50 for Silver or 100 for Gold.
  Worlds can set their own targets with `[World] BronzeScore`, `SilverScore` and `GoldScore`. The
  completion screen shows your animated medal; below Bronze, there is no medal. World selection
  remembers each world's best earned medal in browser local storage when available.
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

Collectables serve different purposes, depending on their `Type`:

- **Rewards:** `Diamond` adds 1 to the score. `Ring` adds 5 to the score and counts a ring; every
  25 rings by default (configurable per world) give an extra life, but do not heal.
- **Power-ups:** `Invincibility` blocks hazard and fall damage; `SpeedBoost` doubles sustained
  movement speeds without changing jump impulses or JetPack thrust; `HighJump` increases ground,
  climbing, hanging and wall jump push-offs for roughly twice the height under constant gravity and
  raises the fall-damage threshold while active. Power-up glows cycle through each pickup's two colors
  and normal colors. Invincibility's glow has
  priority, followed by SpeedBoost and HighJump. Each lasts 8 seconds by default; `DurationSeconds`
  overrides the duration per placement. Another pickup refreshes its timer. Power-ups pause with
  gameplay, carry through portals and clear on respawn.
- **Progress markers:** `Checkpoint` sets the player's respawn point; `WorldEnd` finishes the world.
- **Gear:** `Key` opens a gate with the same `Lock`; `Container` provides a carried item such as a
  health pack, JetPack, torch or flashlight.
- **Supplies:** `Resource` replenishes matching refillable gear, such as a torch's oil or a
  flashlight's battery. Supplies are not carried as separate gear.

See [Gear and throwable objects](#gear-and-throwable-objects) for how carried items are used.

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

### Gear and throwable objects

- **Gear and selection.** Carried items occupy slots listed in `Global/Settings.ini` `[Gear]`.
  Hold `Tab` to pause and open the gear ring, choose with Left/Right or `1`-`9`, and release `Tab`
  to select; `Esc` cancels. Empty slots remain visible with a dim count. The HUD gear box and ring
  show each slot's icon and can display its resource amount or percentage.
- **Using and dropping.** Action1 uses the selected gear; Action2 drops selected resource gear.
  Drops persist between sub-worlds but reset on a new world selection. A refillable item remains
  carried when empty; other resource gear drops automatically when depleted. Supplies remain in the
  world until a matching carried item has room, even if it is not selected.
- **Keys.** Select a key and use Action1 beside a gate with a matching `Lock`. Keys are not used up.
- **Throwable objects.** Walk into a `ThrowableObject` to pick it up; Action1 throws it (when no
  switch is in reach) in the direction the player last faced, at its own speed and angle. It bounces
  and settles by its material, and hurts an enemy it hits fast enough. Once it lies loose, enemies
  walk through it instead of pushing it along. A reusable object can be picked up again after it
  lands; a single-use one is gone after its first hit or landing.
- **Health pack.** One non-refillable pack can be carried, even at full health. Action1 restores
  only the health needed, retaining unused healing. An empty pack can be picked up and moved or
  replaced by a usable pack.
- **JetPack.** One refillable pack can be carried; hold Action1 for thrust. It can be refilled with
  matching fuel, dropped at any fill level and picked up again with its contents intact. A usable
  pack can replace an empty one. While carrying it, the player can walk and climb but cannot jump,
  crawl, hang, clamber or swim.
- **Torch.** One portable torch can be carried. Action1 toggles it; a lit torch continues burning
  when dropped. It starts off and holds two minutes of refillable oil. A lit torch stays lit when
  refilled, but selecting other gear switches it off; reselecting or refilling an extinguished torch
  does not relight it. Oil consumption pauses with the simulation.
- **Flashlight.** One directional flashlight can be carried. Action1 toggles it and battery
  pickups replenish its charge. Like the torch, it switches off when other gear is selected and
  does not automatically relight when reselected or refilled.
- **Carrying lights.** While carrying a torch or flashlight, the player can walk, jump and
  climb/shimmy, but cannot crawl, hang, clamber or swim, even when the light is empty. The light is
  drawn in front of upright and jumping poses and behind climb and shimmy poses.
- **Authoring resource gear.** A sprite's `[Resource] ResourceType` makes it refillable with matching
  supplies; without one, it drops automatically when depleted. Each gear slot references a
  monochrome icon clip drawn with the active interface colors.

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
- **Fast-moving objects.** Fast bodies use extra collision checks to reduce the chance of passing
  through thin walls. Very extreme speeds can still escape a wall.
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
- A short safe window after surviving a hazard hit or hard landing, protecting against both until it ends.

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

## Current limitations

- Attacking hazards do not use line of sight, jump, or navigate around obstacles when chasing.
- Kinematic objects patrol between bounds (braking smoothly at each end) or move at constant
  velocity. Arbitrary movement paths are not supported.
- Running surfaces (conveyors, running ropes) only move in a straight line (Left, Right, Up or
  Down); when they carry the player past their end, the player simply lets go.
- Buttons and levers are operated only by the player; enemies cannot flip them.
- Respawn has no invulnerability window.
