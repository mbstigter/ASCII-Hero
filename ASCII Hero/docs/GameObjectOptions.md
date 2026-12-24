# ASCII Hero — Game object options

Overview of every object `Kind` that can be placed through a world's `{World}_objects.ini`, with its
variants and all keys each one accepts. For the full file-format rules see
[AssetFormat.md](AssetFormat.md).

Conventions used below:

- `Key = value` shows the default after the `;` when one exists. `(required)` means loading fails
  without it.
- `(optional)` means the key has no default; omitting it turns the feature off.
- Bool values are `true`/`false`. Numbers are in world cells (speeds in cells/second).
- Directions are `Left`, `Right`, `Up` or `Down` (Y grows downward).
- Each section is mapped from a placement code in `[ObjectCodes]`.

```ini
[ObjectCodes]
P = Player
```

---

## 1. Common keys (every Kind except where noted)

`LightingArea` is the purely visual exception to these common keys; it accepts only the settings
listed in section 11 below. `BackgroundDecoration` and `ForegroundDecoration` accept only the
appearance keys of sections 1.1 and 1.2 (see section 12).

### 1.1 Appearance source (one of two styles is required)

Sprite-based: uses an authored asset.

```ini
[Example]
Kind = StaticObject          ; (required) see sections below
Asset = MyAsset              ; (required unless Material + Width + Height)
Clip = default               ; default: "default"
Span = 8                     ; (optional) tiles a tileable asset to this many cells
```

For `StaticObject`, `DynamicObject`, `KinematicObject`, `BackgroundDecoration` and
`ForegroundDecoration`, optional `StartAsset` / `StartClip` and `EndAsset` / `EndClip` assemble
fixed ends around the `Asset` / `Clip` repeatable middle. The total `Span` includes the ends.
Component constraints and single-sprite fixed ends are described in
[AssetFormat.md](AssetFormat.md#25-tileable-assets).

Materials-only: a solid block with no sprite files.

```ini
[Example]
Kind = StaticObject
Material = Stone             ; (required) a material from MaterialLibrary.ini
Width = 4                    ; (required) whole cells, 1 or more
Height = 2                   ; (required) whole cells, 1 or more
Character = #                ; (optional) overrides the material's glyph; required if material has none
```

### 1.2 Appearance overrides (all Kinds)

```ini
ForegroundColor = G          ; (optional) palette color code
BackgroundColor = B          ; (optional) color code, None (no fill) or WorldBackdrop
DimLight = 0                 ; percentage removed from sprite light masks: 0 unchanged, 50 half, 100 none
LightColor = N               ; (optional) palette code tinting emitted sprite light; default white
LightPassable = true         ; (optional) true lets light through a solid object, false blocks it
```

`DimLight` must be finite and between 0 and 100. `LightColor` must be a defined single-character
code (`0`-`9` or `A`-`Z`) in the merged palette with a `#RGB` or `#RRGGBB` value. Both follow all
clips/frames and carried gear, without changing artwork or shared assets. Neither affects generated
gate beams (use `LightStrength`) or lighting areas, and neither is accepted on player arrival spots.
`LightPassable` must be `true` or `false`; by default only solid, immovable objects block light.
Decorations reject it.

### 1.3 Material and physics overrides (all Kinds)

```ini
Material = Stone             ; (optional) replaces the asset's default material
Density = 1.0                ; (optional) default: from the material
Friction = 0.5               ; (optional) default: from the material
Restitution = 0.2            ; (optional) default: from the material (bounciness)
Hardness = 2                 ; (optional) must be above 0; default: from the material
```

### 1.4 Interaction flags (all Kinds except Player)

```ini
default: true for StaticHazard, KinematicHazard, TimedHazard, Collectable,
Climbable = false            ; default: false
ClimbStyle = Climb           ; (optional) Climb or Shimmy; only valid with Climbable = true
Hangable = false             ; default: false
Medium = false               ; default: false (true = water-like volume that gives buoyancy/drag; needs a static, Passable = true object)
```

### 1.5 Conveyor surface (StaticObject, Gate, Switch, Device, FlowZone, Portal, Collectable, StaticHazard, KinematicObject, KinematicHazard)

Not allowed on free-moving bodies (DynamicObject, ThrowableObject, DynamicHazard).

```ini
ConveyorDirection = Left     ; (optional) Left/Right/Up/Down; if only ConveyorSpeed is set, taken from the clip-name suffix (_left, _right, _up, _down)
ConveyorSpeed = 3            ; default: 3 (when a direction is given)
```

### 1.6 Camera

```ini
CameraTarget = false         ; default: false; true makes the camera follow this body (physics bodies only)
```

### 1.7 Effect clips (sprite-based sections only)

Names of clips in the asset that play as cosmetic effects.

```ini
EffectClip = pop                     ; (optional) the object's own effect (kill, pickup, throwable hit...)
HurtEffectClip = hurt                ; (optional)
CheckpointReachedEffectClip = ...    ; (optional) Player only
WorldEndReachedEffectClip = ...      ; (optional) Player only
DiedEffectClip = ...                 ; (optional) Player only
HealedEffectClip = ...               ; (optional) Player only
PortalEnteredEffectClip = ...        ; (optional) Player only
PortalArrivedEffectClip = ...        ; (optional) Player only
```

---

## 2. Player

### 2.1 The player

One unnamed placement per world. `Kind = Player` activates standard movement pose/folder
conventions; no normal `[Poses]` or `[ClipFolders]` declarations are needed in its sprite settings.
Equipment's own `[Equipment] PlayerArtwork` selects optional player artwork without changing
movement poses or sounds. See [AssetFormat.md](AssetFormat.md#26-poses-and-facing-poses) for
required art, optional Shimmy and explicit authored exceptions.

```ini
[Player]
Kind = Player
Asset = Player
Clip = walk_idle
RecoverySeconds = 1.0        ; default: 1.0 (invulnerable time after being hurt)
MotorForceMultiplier = 22    ; default: 22 (how strongly the player accelerates)
WalkSpeed = 12               ; default: 12
CrawlSpeed = 6               ; default: 6
FallDamage = 0.2             ; default: 0.2 (health lost on a hard landing)
FallDamageImpactSpeed = 28.3 ; default: about 28.3 (landing speed that causes fall damage; equals a 10-cell fall at default gravity)
StompDamage = 1.0            ; default: 1.0 (damage dealt by landing on a hazard)
HurtSound = Name             ; (optional) played when the player survives damage
KillSound = Name             ; (optional) played when the player loses a life
PortalEnteredSound = Name    ; (optional)
PortalArrivedSound = Name    ; (optional)
CameraTarget = false         ; default: false
```

### 2.2 Named entry point

Arrival spot for portals; no player is created.

```ini
[EntryNorth]
Kind = Player
Asset = Player
Entry = North                ; (required for this variant) unique name within the world
```

---

## 3. StaticObject

Solid or decorative object that never moves (platforms, walls, scenery).

```ini
[Platform]
Kind = StaticObject
Asset = Platform
Clip = default
Span = 8                     ; (optional)
```

Takes only the common keys from section 1.

---

## 4. Two-state objects (Gate, Switch, Device, FlowZone, TimedHazard)

All have an off/on state. Extra keys shared by these:

```ini
ClipWhenOn = open            ; (optional) clip shown in the On state
InitialState = Off           ; default: Off (set On to start on)
OnSeconds = 2                ; (optional) switches itself off after this many seconds on; 0/absent = no timer
OffSeconds = 2               ; (optional) switches itself on after this many seconds off; default: OnSeconds
```

With `OnSeconds` set, the object alternates on and off by itself (`OnSeconds = 2` alone gives 2 s
on, 2 s off); `InitialState` sets which phase it starts in. A timer can be combined with a `Link`,
but a switch then only flips the state, and the timer carries on from there.

### 4.1 Gate, opened by a key

```ini
[LockedGate]
Kind = Gate
Asset = Gate
Clip = default
Lock = RedDoor               ; (optional) opened and closed by a Key collectable with the same lock name
OpenDirection = Left         ; (optional) Left/Right/Up/Down; omission keeps the top-left fixed
LightDirection = Right       ; (optional) Left/Right/Up/Down beam beside the closed doorway
LightDepth = 6               ; required with LightDirection; positive beam length in cells
LightStrength = 80           ; required with LightDirection; finite percentage from 0 to 100
LightAngleTop = 15           ; (optional) angle the upper edge outward; negative points inward
LightAngleBottom = 0         ; (optional) keep the lower edge level
OperateSound = DoorMove      ; (optional) played when operated by a key or switch
```

The matching key (`Kind = Collectable`, `Type = Key`, `Lock = RedDoor`) takes `CollectSound` (played
on pickup) and `UseSound` (played together with the gate's `OperateSound`). The key is never used
up. A gate may instead use one timed, one-shot `Clip` and omit `ClipWhenOn`: its first frame is
closed, its last is open, and it plays between them in either direction. `OpenDirection` optionally
changes the expansion anchor. A beam needs all three `LightDirection`, `LightDepth` and
`LightStrength` settings; it fades from the closed doorway and follows the displayed animation
progress. Switches and their linked gates, devices, flow zones and kinematic objects can also have
`OperateSound`; timer-driven changes are silent.

### 4.2 Gate, opened by a switch

```ini
[SwitchGate]
Kind = Gate
Asset = Gate
Clip = default
Link = Bridge1               ; (optional) opened by a Switch with the same link name
```

A gate cannot have both `Lock` and `Link`. Omitting `OpenDirection` preserves the sprite's top-left
anchor: shared doors expand Right and hatches Down. Explicit Left keeps the closed right edge fixed;
Up keeps the closed bottom edge fixed. No alternate sprite or reversed frame order is needed.
Opening direction is independent of beam direction. Omitting all beam settings produces no light;
supplying only part of the required `LightDirection`/`LightDepth`/`LightStrength` group is a load
error. Optional `LightAngleTop`/`LightAngleBottom` apply to horizontal beams; vertical beams instead
use `LightAngleLeft`/`LightAngleRight`. Each defaults to 0 (parallel), requires a beam and uses
degrees: positive points that edge outward, negative points inward. All angles must be finite and
strictly between -90 and 90; wrong-axis keys are load errors. The calculation assumes cells twice as
tall as wide, so a 45-degree edge shifts one row per two columns horizontally, or two columns per
row vertically. The first strip remains the opening's size; later strips shift, widen or narrow. A
narrowing beam stops where its edges meet. Spreading adds no extra dimming beyond the existing depth
fade. Like sprite masks, light resolves onto world character cells; partial coverage weakens edge
cells. `DimLight` affects sprite masks, not gate beams.

To steer a horizontal beam downward without widening, use `LightAngleTop = -15` and
`LightAngleBottom = 15`. To spread only above a floor, use `LightAngleTop = 15` and
`LightAngleBottom = 0`. For symmetrical spreading below an opening, use:

```ini
LightDirection = Down
LightDepth = 10
LightStrength = 80
LightAngleLeft = 10
LightAngleRight = 10
```

### 4.3 Switch, toggling

```ini
[Lever]
Kind = Switch
Asset = Lever
Clip = off
ClipWhenOn = on
Link = Bridge1               ; (optional) the link name it controls
Latching = false             ; default: false (each operation toggles on/off)
```

### 4.4 Switch, latching

```ini
[Lever]
Kind = Switch
Asset = Lever
Clip = off
ClipWhenOn = on
Link = Bridge1               ; (optional)
Latching = true              ; stays on after being pressed
```

### 4.5 Device, always on

A machine (e.g. a conveyor) that is not linked, so it always runs.

```ini
[Belt]
Kind = Device
Asset = Belt
Clip = default
ConveyorDirection = Right    ; (optional)
ConveyorSpeed = 3            ; default: 3
```

### 4.6 Device, switched

Runs only while its linked switch is on.

```ini
[Belt]
Kind = Device
Asset = Belt
Clip = off
ClipWhenOn = on
Link = Belt1                 ; (optional) link name of the switch controlling it
ConveyorDirection = Right    ; (optional)
ConveyorSpeed = 3            ; default: 3
```

### 4.7 FlowZone, fixed direction

An area (wind, water current) that pushes bodies inside it.

```ini
[Wind]
Kind = FlowZone
Asset = Wind
Clip = default
FlowDirection = Right        ; (required unless the clip name ends in _left/_right/_up/_down)
FlowSpeed = 12               ; default: 12
```

### 4.8 FlowZone, switched

Flows only while its linked switch is on.

```ini
[Fan]
Kind = FlowZone
Asset = Fan
Clip = off_up
ClipWhenOn = on_up
Link = Fan1                  ; (optional)
FlowDirection = Up           ; (optional) taken from the clip suffix if omitted
FlowSpeed = 12               ; default: 12
```

### 4.9 TimedHazard

A hazard (e.g. a retracting spike) that hurts only while on. Passable by default. Takes `Damage`; it
is not killable and plays no effects. The player's damage sounds play when it is hurt.

```ini
[Spike]
Kind = TimedHazard
Asset = Spike
ClipWhenOn = up              ; clip shown while out and dangerous
OnSeconds = 2                ; 2 s out, then 2 s hidden, and so on
InitialState = Off           ; default: Off (starts hidden)
Damage = 0.5
```

Leave `Clip` out and the hazard is invisible while off.

---

## 5. DynamicObject

Moves under physics (gravity, collisions). Can optionally patrol.

Keys shared by all DynamicObject-like Kinds (DynamicObject, ThrowableObject, DynamicHazard):

```ini
GravityAffected = true       ; default: true
InitialVelocityX = 0         ; default: 0
InitialVelocityY = 0         ; default: 0
```

### 5.1 Plain physics object

Pushable crate, ball or similar.

```ini
[Crate]
Kind = DynamicObject
Asset = Crate
Clip = default
GravityAffected = true
Restitution = 0.2            ; (optional)
```

### 5.2 Bouncing / floating object

Ignores gravity and bounces off things.

```ini
[BouncingBall]
Kind = DynamicObject
Asset = Ball
Clip = medium
GravityAffected = false
Restitution = 1.0
InitialVelocityX = 14
InitialVelocityY = 10
```

### 5.3 Patrolling, full world width

Patrols on X when `Patrol = true` and no bounds are given.

```ini
[Walker]
Kind = DynamicObject
Asset = Walker
Clip = walk_right
Patrol = true
```

### 5.4 Patrolling between two points (X)

```ini
[Walker]
Kind = DynamicObject
Asset = Walker
Clip = walk_right
PatrolMinX = 10              ; (optional) default: 0 (world left edge) when only PatrolMaxX is set
PatrolMaxX = 30              ; (optional) default: world right edge when only PatrolMinX is set
PatrolInitialDirectionX = Right ; (optional) Left or Right; default: inferred
```

### 5.5 Patrolling until the platform edge

Turns around at the end of the surface it stands on.

```ini
[Walker]
Kind = DynamicObject
Asset = Walker
Clip = walk_right
Patrol = true
PatrolStayOnPlatform = true  ; default: false
```

### 5.6 Patrolling vertically or on both axes (flying)

Use with `GravityAffected = false`. Vertical force defaults to 0, so give `PatrolMaxForceY` a value.

```ini
[Flyer]
Kind = DynamicObject
Asset = Flyer
Clip = fly
GravityAffected = false
PatrolMinY = 5               ; (optional) default: 0 when only PatrolMaxY is set
PatrolMaxY = 15              ; (optional) default: world bottom edge when only PatrolMinY is set
PatrolMinX = 10              ; (optional) adds X patrolling
PatrolMaxX = 30              ; (optional)
PatrolInitialDirectionY = Down ; (optional) Up or Down; default: inferred
PatrolMaxForceY = 0          ; default: 0 (set higher to allow vertical thrust)
```

### 5.7 Patrol tuning keys (all patrolling DynamicObject and DynamicHazard)

```ini
Patrol = true                ; (optional) true forces patrol; false disables it even if bounds are set
PatrolMinX = ...             ; (optional) see above
PatrolMaxX = ...             ; (optional)
PatrolMinY = ...             ; (optional)
PatrolMaxY = ...             ; (optional)
PatrolInitialDirectionX = Left ; (optional) Left or Right
PatrolInitialDirectionY = Up ; (optional) Up or Down
PatrolCruiseSpeedX = 6       ; default: 6
PatrolCruiseSpeedY = 6       ; default: 6
PatrolForceMultiplierX = 33  ; default: 33 (how fast it reaches cruise speed)
PatrolForceMultiplierY = 33  ; default: 33
PatrolMaxForceX = Infinity   ; default: unlimited (cap on horizontal force)
PatrolMaxForceY = 0          ; default: 0 (cap on vertical force)
PatrolStayOnPlatform = false ; default: false
PatrolBlockedTurnTime = 1.0  ; default: 1.0 (seconds blocked before turning around)
```

---

## 6. ThrowableObject

A loose object the player can pick up and throw.

```ini
[Rock]
Kind = ThrowableObject
Asset = Rock
Clip = default
Gear = Throwable             ; (required) gear slot name from Global/Settings.ini [Gear]
Damage = 0.5                 ; default: 0.5
HitSpeed = 5                 ; default: 5 (minimum impact speed at which it hurts a Killable hazard)
Reusable = true              ; default: true (false = used up on hit)
ThrowSpeed = 20              ; default: 20
ThrowAngle = 30              ; default: 30 (degrees)
CollectSound = Name          ; (optional) played on pickup
UseSound = Name              ; (optional) played when thrown
HitSound = Name              ; (optional) physical impact at 1 cell/second or more
EffectClip = hit             ; (optional)
GravityAffected = true       ; default: true
InitialVelocityX = 0         ; default: 0
InitialVelocityY = 0         ; default: 0
```

---

## 7. Hazards

Keys shared by DynamicHazard, KinematicHazard and StaticHazard:

```ini
Damage = 1.0                 ; default: 1.0 (negative values fall back to the default)
Health = 1.0                 ; default: 1.0 (must be above 0; stomps and thrown objects each remove some, at 0 the hazard dies)
RecoverySeconds = 0.5        ; default: 0.5 (time between hits)
Killable = false             ; default: false (true = it can be damaged by the player landing on it, or by thrown objects; false = it is only ever harmful)
KillImpactSpeed = 5          ; default: 5 (minimum downward landing speed for a stomp to count; only applies to stomps, gentler touches just hurt the player)
EffectClip = pop             ; (optional) played when killed
EffectPersists = false       ; default: false (true leaves the effect behind permanently, e.g. a dead husk)
HurtEffectClip = hurt        ; (optional)
HurtSound = Name             ; (optional)
KillSound = Name             ; (optional)
```

### 7.1 StaticHazard

Spikes, fire. Never moves; passable by default (hurts on contact).

```ini
[Spikes]
Kind = StaticHazard
Asset = Spikes
Clip = default
Span = 3                     ; (optional)
Damage = 1.0
```

### 7.2 DynamicHazard, standing still

Falls and bounces under physics but does not patrol.

```ini
[Boulder]
Kind = DynamicHazard
Asset = Boulder
Clip = default
GravityAffected = true
InitialVelocityX = 0
InitialVelocityY = 0
```

### 7.3 DynamicHazard, patrolling full width

```ini
[Creature]
Kind = DynamicHazard
Asset = Creature
Clip = walk_right
Patrol = true
```

### 7.4 DynamicHazard, patrolling between points

```ini
[Creature]
Kind = DynamicHazard
Asset = Creature
Clip = walk_right
PatrolMinX = 10
PatrolMaxX = 30
PatrolInitialDirectionX = Right ; (optional)
```

### 7.5 DynamicHazard, patrolling until an edge

```ini
[Creature]
Kind = DynamicHazard
Asset = Creature
Clip = walk_right
Patrol = true
PatrolStayOnPlatform = true  ; default: false
PatrolBlockedTurnTime = 1.0  ; default: 1.0
```

### 7.6 DynamicHazard, flying

```ini
[Bat]
Kind = DynamicHazard
Asset = Bat
Clip = fly
GravityAffected = false
PatrolMinY = 5
PatrolMaxY = 15
PatrolMaxForceY = 0          ; default: 0
```

All patrol keys from 5.7 apply to DynamicHazard.

### 7.7 KinematicHazard, constant drift or fixed in place

Not moved by physics. Without patrol keys it keeps moving at its initial velocity forever (0 = fixed
in place, e.g. a static saw). On a patrolled axis the initial velocity is only a starting value that
the patrol then overrides.

```ini
[Chainsaw]
Kind = KinematicHazard
Asset = Chainsaw
Clip = spin
InitialVelocityX = 0         ; default: 0 (constant speed in cells/second; non-zero makes it drift)
InitialVelocityY = 0         ; default: 0
```

### 7.8 KinematicHazard, patrolling

Follows a fixed path at a constant speed, ignoring collisions.

```ini
[Chainsaw]
Kind = KinematicHazard
Asset = Chainsaw
Clip = spin
PatrolMinX = 10              ; (optional) X path; default: 0 if only Max set
PatrolMaxX = 30              ; (optional) default: world right edge if only Min set
PatrolMinY = ...             ; (optional) adds a vertical path
PatrolMaxY = ...             ; (optional)
PatrolSpeedX = 6             ; default: 6
PatrolSpeedY = 6             ; default: 6
PatrolInitialDirectionX = Right ; (optional) Left or Right
PatrolInitialDirectionY = Down  ; (optional) Up or Down
```

Using `Patrol = true` with no bounds patrols the full world width.

---

## 8. KinematicObject

Moves along a fixed path, unaffected by gravity or collisions. Carries bodies standing on it. Takes
`Link` (optional) in addition to the common keys: when set, a Switch with the same link name
starts/stops the movement, and the object starts stopped. Without `Link` it always runs.

### 8.1 Fixed or constant drift

Without patrol keys it keeps moving at its initial velocity (0 = fixed in place). On a patrolled
axis the initial velocity is only the starting value; the patrol then steers the velocity (usually
leave it out there). On an un-patrolled axis it stays as a constant drift.

```ini
[Platform]
Kind = KinematicObject
Asset = Platform
Clip = default
InitialVelocityX = 0         ; default: 0 (cells/second)
InitialVelocityY = 0         ; default: 0
```

### 8.2 Moving platform (horizontal)

```ini
[MovingPlatform]
Kind = KinematicObject
Asset = Platform
Clip = default
Link = Lift1                 ; (optional)
PatrolMinX = 10
PatrolMaxX = 30
PatrolSpeedX = 6             ; default: 6
PatrolInitialDirectionX = Right ; (optional)
```

### 8.3 Moving platform / climbable (vertical)

```ini
[Elevator]
Kind = KinematicObject
Asset = Elevator
Clip = default
PatrolMinY = 5
PatrolMaxY = 20
PatrolSpeedY = 6             ; default: 6
PatrolInitialDirectionY = Up ; (optional)
Climbable = true             ; (optional) e.g. a moving rope or ladder
```

### 8.4 Moving platform (both axes)

```ini
[Diagonal]
Kind = KinematicObject
Asset = Platform
Clip = default
PatrolMinX = 10
PatrolMaxX = 30
PatrolMinY = 5
PatrolMaxY = 20
PatrolSpeedX = 6             ; default: 6
PatrolSpeedY = 6             ; default: 6
```

### 8.5 Moving full world width

```ini
[Platform]
Kind = KinematicObject
Asset = Platform
Clip = default
Patrol = true
```

---

## 9. Portal

Leads to another world.

```ini
[FloorPortal]
Kind = Portal
Asset = Portal
Clip = horizontal
Span = 6                     ; (optional) repeat the horizontal unit across this length
TargetWorld = 2              ; (required) world number, 0 or more
TargetEntry = North          ; (optional) named Player Entry in the target world; default: its default spawn
```

Portal sounds belong to the player (`PortalEnteredSound` and `PortalArrivedSound`).

---

## 10. Collectable

Picked up on touch. `Type` decides the effect; an absent or unknown `Type` makes an inert
collectable.

Shared keys:

```ini
Type = Diamond               ; (required for an effect) see variants
CollectSound = Name          ; (optional) played on pickup
EffectClip = fade            ; (optional)
EffectPersists = false       ; default: false
```

### 10.1 Diamond

Adds 1 to the score.

```ini
[Diamond]
Kind = Collectable
Asset = Diamond
Clip = default
Type = Diamond
```

### 10.2 Ring

Adds a ring; every set number of rings grants an extra life.

```ini
[Ring]
Kind = Collectable
Asset = Ring
Clip = default
Type = Ring
```

### 10.3 Power-ups

`Invincibility` blocks hazard and fall damage; `SpeedBoost` doubles sustained player-controlled
movement without changing jump impulses or equipment thrust; `HighJump` increases ground, climb,
hang and wall jump push-offs and raises the fall-damage impact-speed threshold while active. The
normal threshold returns immediately when it expires, even in midair. Each lasts 8 seconds by default.
`DurationSeconds` accepts a positive finite duration for the placement. Picking up another of the same type restarts its timer with the
new duration, rather than adding time. Power-ups can be active together; tint priority is invincibility,
speed boost, then high jump. Timers pause with gameplay, carry through portals and clear on respawn.
Player tint settings are described in [AssetFormat.md](AssetFormat.md).

```ini
[ProtectionPickup]
Kind = Collectable
Asset = PowerUp/Invincibility
Clip = default
Type = Invincibility
DurationSeconds = 12         ; (optional) default: 8

[SpeedPickup]
Kind = Collectable
Asset = PowerUp/SpeedBoost
Clip = default
Type = SpeedBoost
DurationSeconds = 12         ; (optional) default: 8

[JumpPickup]
Kind = Collectable
Asset = PowerUp/HighJump
Clip = default
Type = HighJump
DurationSeconds = 12         ; (optional) default: 8
```

### 10.4 Checkpoint

Sets the respawn point; the effect stays behind as a used marker.

```ini
[Checkpoint]
Kind = Collectable
Asset = Checkpoint
Clip = default
Type = Checkpoint
EffectClip = used
EffectPersists = true
```

### 10.5 WorldEnd

Ends the world.

```ini
[Goal]
Kind = Collectable
Asset = WorldEnd
Clip = default
Type = WorldEnd
```

### 10.6 Key

Carried in a gear slot; opens a Gate with the same `Lock`.

```ini
[RedKey]
Kind = Collectable
Asset = Key
Clip = default
Type = Key
Lock = RedDoor               ; (optional) a key without a lock name does nothing
```

### 10.7 Healing containers

A container sprite with `[Capability.Healing] HealthPerResource` restores missing health on Action1.
It spends only the needed resource and does nothing at full health or when empty. The shipped health
pack has capacity 1 and restores 1 health per resource unit, enough for a full health bar.
`CollectSound` plays on pickup; optional `UseSound` plays when health is restored. For example:

```ini
[HealingItem]
Kind = Collectable
Asset = HealingItem
Clip = default
Type = Container
Gear = HealingItem
UseSound = HealingUse
```

### 10.8 Resource gear and supplies

A `Container` requires `Gear` naming its slot and sprite `[Resource]` settings with `Capacity` and
`EmptyClip`; `ResourceType` is optional. `[Capability.Healing]`, `[Capability.Thrust]` or
`[Capability.Light]` on the sprite defines its use capability, independently of its slot name. One
item fits in the slot; a usable pickup swaps for a carried empty container in that slot at its
pickup position. Action2 drops the selected resource item, preserving its contents; optional
`DropSound` plays only when that drop succeeds. Automatic depletion drops and blocked drops are
silent. An item with `ResourceType` remains carried when depleted and can be refilled; without it,
the item is automatically dropped when depleted by use. Empty items can be picked up again after
separation without being immediately dropped again.

#### Placing and dropping gear

| Placement option | Values | Default | Available on |
|---|---|---|---|
| `Facing` | `Idle` (toward the viewer), `Left`, `Right` | `Idle` | Collectables whose sprite defines equipment |
| `InitialState` | `Off`, `On` | `Off` | Collectables whose sprite defines a light capability |

For example, to place a portable light already shining right:

```ini
[PortableLight]
Kind = Collectable
Asset = PortableLight
Clip = off
Type = Container
Gear = PortableLight
Facing = Right
InitialState = On
```

The referenced sprite must supply the equipment, resource and light settings. Omit `Facing` and
`InitialState` to place it facing the viewer and switched off. `Clip` supplies the unlit base
artwork; switching on uses the sprite's `WorldOnClip`, and depletion uses its `EmptyClip`. Selecting
lit artwork alone does not switch the light on. An item starting On consumes resource while the
world runs.

Placed and dropped gear use world artwork, not `_carried_` clips. Each state first chooses its base
clip, then an optional `_idle`, `_left` or `_right` variant. Missing variants reuse the
direction-independent base clip. Direction-independent items need no facing variants.

Dropping keeps the player's facing: a right-facing lit item uses its right-facing lit variant if
supplied. Idle or vertical facing uses idle artwork. Later state changes keep that facing. Facing
changes artwork and beam direction, not the side on which the item is dropped. The drop is centered
on the player and inherits the player's movement.

Use compact world artwork: blank columns count when centering a drop and can leave its visible glyph
off-center. Keep hand-alignment padding in carried clips. For naming examples and light-mask
alignment guidance, see [AssetFormat.md](AssetFormat.md), **Gear artwork: placed, dropped and
carried**.

Action1 toggles it while equipped, and optional `UseSound` plays on either toggle. A lit drop
continues consuming resource; depletion or selecting another gear switches it off. Refilling or
reselecting does not switch it back on; refilling a lit container does not extinguish it. Static
fixtures using the same sprite are unaffected.

#### Resource supplies

One-shot `Resource` pickups require `ResourceType` matching the item's resource type and a positive
`Amount`. They refill the first matching carried item with room in gear-slot order, regardless of
selection, discarding excess, and stay in the world if no matching item has room. Matching is
case-insensitive. Define the supply amount in the world object definition, not the supply sprite's
settings. For example:

```ini
[Supply]
Kind = Collectable
Asset = Supply
Type = Resource
ResourceType = Fuel
Amount = 100
```

See AssetFormat §4.4 for container sprite settings.

---

## 11. LightingArea

A rectangular signed lighting adjustment, placed through the usual object grid. It has no sprite,
material or collisions and accepts no common appearance/physics keys.

```ini
[RoomLighting]
Kind = LightingArea
Width = 24                   ; required: whole cells, 1 or more
Height = 8                   ; required: whole cells, 1 or more
Lighting = 80                ; required: -100 (white) through 0 (normal) to 100 (black)
InitialState = On            ; default: On; Off disables the adjustment
Link = RoomLighting          ; optional: existing switch link; switch On enables this contribution
```

Overlapping areas use the strongest darkness and strongest brightening, combined. Sprite and
gate-beam strengths add up to 100%; their combined strength proportionally removes positive area
darkness. Only sprite emission, independently saturated at 100%, adds glow, white by default or
tinted by `LightColor`. Gate beams alone never exceed daylight. Negative area adjustments are
preserved; the signed white-light value is limited to -100 through 100. For sprite light masks and
offsets, see AssetFormat section 2.1; for the full lighting rules, see section 3.5. A `Device` with
off/on clips can switch a sprite light source through its existing `Link`, independently of any
area.

## 12. BackgroundDecoration and ForegroundDecoration

Purely visual scenery that is never part of physics: it does not block, carry, hurt, switch or get
picked up. A `BackgroundDecoration` is drawn behind every other object (in front of the world
background layer); a `ForegroundDecoration` in front of every object, the player included (behind
the world foreground layer). Both animate, are darkened and lit like other objects, and can give off
light from their sprite's light mask.

```ini
[DistantTower]
Kind = BackgroundDecoration
Asset = Tower
Clip = default               ; default: "default"
Span = 8                     ; (optional)
```

Accepts only the appearance source keys (section 1.1, including components and materials-only) and
the appearance overrides (section 1.2); any other key is a load error. Use a `StaticObject` with
`Passable = true` for scenery that must switch, be climbed or otherwise take part in the game. For
the full draw order of all kinds, see AssetFormat section 3.6.

## 13. Kind summary

| Kind | Moves | Hurts | Special keys |
| --- | --- | --- | --- |
| Player | Yes (input) | No | Entry, WalkSpeed, CrawlSpeed, FallDamage... |
| StaticObject | No | No | Span |
| Gate | No | No | Lock, Link, OpenDirection, LightDirection, LightDepth, LightStrength, LightAngleTop/Bottom/Left/Right, ClipWhenOn, InitialState |
| Switch | No | No | Link, Latching, ClipWhenOn, InitialState |
| Device | No | No | Link, Conveyor*, ClipWhenOn, InitialState |
| FlowZone | No | No | FlowDirection, FlowSpeed, Link |
| LightingArea | No | No | Width, Height, Lighting, Link, InitialState |
| BackgroundDecoration | No | No | Appearance keys only |
| ForegroundDecoration | No | No | Appearance keys only |
| DynamicObject | Physics | No | Patrol*, GravityAffected, InitialVelocity* |
| ThrowableObject | Physics | Yes (thrown) | Gear, Damage, HitSpeed, ThrowSpeed |
| DynamicHazard | Physics | Yes | Patrol*, hazard keys |
| KinematicObject | Fixed path | No | Patrol* (speed based), Link |
| KinematicHazard | Fixed path | Yes | Patrol* (speed based), hazard keys |
| StaticHazard | No | Yes | hazard keys |
| Portal | No | No | TargetWorld, TargetEntry |
| Collectable | No | No | Type, Lock, EffectClip, Facing (equipment only), InitialState (light capability only) |
