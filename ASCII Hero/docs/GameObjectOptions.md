# ASCII Hero — Game object options

Looking for a platform, a moving hazard, or a switch? This reference describes the available object
kinds and the settings you can use when placing them in a world. For the file formats themselves,
see the [asset format reference](AssetFormat.md).

Conventions used below:

- `Key = value` shows the default after the `;` when one exists. `(required)` means loading fails
  without it.
- `(optional)` means the key can be omitted; the surrounding description explains what happens.
- Bool values are `true`/`false`. Distances are in world cells and speeds are in cells per second,
  unless otherwise stated. Some invalid optional values fall back to their defaults rather than
  causing a load error, so check your spelling even when the world loads.
- Directions are `Left`, `Right`, `Up` or `Down` (Y grows downward).
- Each section is mapped from a placement code in `[ObjectCodes]`. Write `Kind` values with the
  exact casing shown here, for example `StaticObject`.
- Examples illustrate individual options, not complete worlds. Some asset, sound and link names are
  placeholders: define them or replace them with names available in your world.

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
[Asset format reference](AssetFormat.md#25-tileable-assets).

Materials-only: a uniformly filled rectangle with no sprite files. Its kind and interaction flags
determine whether it is solid or passable.

```ini
[Example]
Kind = StaticObject
Material = Stone             ; (required) a material from MaterialLibrary.ini
Width = 4                    ; (required) whole cells, 1 or more
Height = 2                   ; (required) whole cells, 1 or more
Character = #                ; (optional) overrides the material's glyph; required if material has none
```

### 1.2 Appearance overrides

These apply to ordinary sprite placements and decorations, except where noted below. Player
placements support `DimLight` and `LightColor`, but not the foreground, background or
`LightPassable` overrides shown here. Arrival spots have no visible sprite.

```ini
ForegroundColor = G          ; (optional) palette color code
BackgroundColor = B          ; (optional) color code, None (no fill) or WorldBackdrop
DimLight = 0                 ; percentage removed from sprite light masks: 0 unchanged, 50 half, 100 none
LightColor = N               ; (optional) palette code tinting emitted sprite light; default white
LightPassable = true         ; (optional) true lets light through a solid object, false blocks it
```

`DimLight` must be finite and between 0 and 100. `LightColor` must be a defined single-character
code (`0`-`9` or `A`-`Z`) in the merged palette with a `#RGB` or `#RRGGBB` value. Both apply to the
placement's sprite light across its clips and frames, without changing artwork or shared assets. A
gear item's settings stay with that item when carried; the player's settings do not override them.
Neither affects generated gate beams (use `LightStrength`) or lighting areas, and neither is accepted
on player arrival spots. `LightPassable` must be `true` or `false`; by default only solid, immovable
objects block light. Decorations reject it.

### 1.3 Material and physics overrides (all Kinds)

```ini
Material = Stone             ; (optional) replaces the asset's default material
Density = 1.0                ; (optional) default: from the material
Friction = 0.5               ; (optional) default: from the material
Restitution = 0.2            ; (optional) default: from the material (bounciness)
Hardness = 2                 ; (optional) positive value; otherwise uses the material's hardness
```

### 1.4 Interaction flags (all Kinds except Player)

```ini
Passable = true              ; allows bodies to pass through
Climbable = false            ; default: false
ClimbStyle = Climb           ; (optional) Climb or Shimmy; only valid with Climbable = true
Hangable = false             ; default: false
Medium = false               ; default: false; marks a volume for buoyancy and drag
```

`Passable` defaults to `true` for static, kinematic and timed hazards, collectables, switches,
flow zones, and portals. It defaults to `false` for other applicable kinds; gates follow their
open or closed state instead. Climbing and hanging contacts are detected only on static or kinematic
bodies; setting these flags on a dynamic body does not make it grippable. A medium volume must be
passable, immovable for collision purposes, and neither climbable nor hangable. Its material
determines the medium's physical properties.

A passable dynamic body still collides with solid terrain, but normally skips collisions with other
moving bodies. Pickups are an exception: a collector can overlap them while other moving bodies can
still push a dynamic pickup.

A climbable is usually passable so it does not also block horizontal movement. The player grips it
with Up or Down; without sideways input, the player is gently pulled toward its horizontal center.
A hangable is usually passable too; the player holds Up as their hands reach it. Grip depends on the
materials of both player and surface. For `ClimbStyle`, use `Climb` for ladder-style artwork or
`Shimmy` for pole-style artwork. The style chosen when the grip begins remains in use for that climb;
if the player sprite has no Shimmy pose, it uses Climb. The style changes artwork, not physics.
An unknown style, or a style without `Climbable = true`, is a load error.

### 1.5 Conveyor surface (StaticObject, Gate, Switch, Device, FlowZone, Portal, Collectable, StaticHazard, KinematicObject, KinematicHazard)

Not allowed on free-moving bodies (`DynamicObject`, `ThrowableObject`, `DynamicHazard`, or a
collectable with `Motion = Dynamic`).

```ini
ConveyorDirection = Left     ; (optional) Left/Right/Up/Down; if only ConveyorSpeed is set, taken from the clip-name suffix (_left, _right, _up, _down)
ConveyorSpeed = 3            ; default: 3 (when a direction is given)
```

A conveyor moves the surface relative to the object. Friction or grip can carry bodies that stand
on or hold it, while the player can move with or against it. Being carried past the end of a
gripping surface releases the grip rather than placing the player on a ledge. Provide a safe
landing where appropriate.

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
ExtraLifeEffectClip = ...            ; (optional) Player only, when rings earn a life
PortalEnteredEffectClip = ...        ; (optional) Player only
PortalArrivedEffectClip = ...        ; (optional) Player only
```

---

## 2. Player

### 2.1 The player

At most one unnamed player placement is allowed per world. `Kind = Player` activates standard movement pose/folder
conventions; no normal `[Poses]` or `[ClipFolders]` declarations are needed in its sprite settings.
Equipment's own `[Equipment] PlayerArtwork` selects optional player artwork without changing
movement poses or sounds. See [Asset format reference](AssetFormat.md#26-poses-and-facing-poses) for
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
AllowedMovement = Walk, Jump, Climb ; optional movement allow-list
FallDamage = 0.2             ; default: 0.2 (health lost on a hard landing)
FallDamageImpactSpeed = 28.3 ; default: about 28.3 (landing speed that causes fall damage; equals a 10-cell fall at default gravity)
StompDamage = 1.0            ; default: 1.0 (damage dealt by landing on a hazard)
HurtSound = Name             ; (optional) played when the player survives damage
KillSound = Name             ; (optional) played when the player loses a life
ExtraLifeSound = Name        ; (optional) played when the player earns a life from rings
PortalEnteredSound = Name    ; (optional)
PortalArrivedSound = Name    ; (optional)
CameraTarget = false         ; default: false
```

`AllowedMovement` accepts `Walk`, `Crawl`, `Jump`, `Climb`, `Hang`, `Clamber`, and `Swim`.
Omit it to allow all movements; carried equipment can restrict them further. The list must contain
at least one movement, and every name must be recognized. Set `FallDamage = 0` or
`FallDamageImpactSpeed = Infinity` to disable fall damage. Landing on a hazard is handled as a stomp
or hazard hit instead.

### 2.2 Named entry point

Arrival spot for portals; no player is created. Even though the entry is invisible, its referenced
sprite and clip are loaded using the player loading rules. The sprite therefore also needs the
required player poses described in the [asset format reference](AssetFormat.md#26-poses-and-facing-poses).

```ini
[EntryNorth]
Kind = Player
Asset = Player
Clip = walk_idle
Entry = North                ; (required for this variant) unique name within the world
```

---

## 3. StaticObject

Solid or decorative object that never moves (platforms, walls, scenery).

```ini
[Platform]
Kind = StaticObject
Asset = Platform
Clip = ancient
Span = 8                     ; (optional)
```

Static objects use the common keys from section 1. For example, these placements make a
climbable ladder, a hangable pipe and a moving climbing surface. Their sprite and clip names are
examples; use assets available in your world.

```ini
[Ladder]
Kind = StaticObject
Asset = Ladder
Clip = vertical
Passable = true
Climbable = true

[HangingPipe]
Kind = StaticObject
Asset = Pipe
Clip = horizontal
Passable = true
Hangable = true

[MovingSurface]
Kind = StaticObject
Asset = Conveyor
Clip = vertical_up
Passable = true
Climbable = true
ConveyorDirection = Up
ConveyorSpeed = 3
```

---

## 4. Two-state objects (Gate, Switch, Device, FlowZone, TimedHazard)

All have an off/on state. Extra keys shared by these:

```ini
ClipWhenOn = open            ; (optional) clip shown in the On state
InitialState = Off           ; default: Off (set On to start on)
OnSeconds = 2                ; (optional) switches itself off after this many seconds on; 0/absent = no timer
OffSeconds = 2               ; (optional) switches itself on after this many seconds off; default: OnSeconds
```

With a positive `OnSeconds`, the object alternates on and off by itself (`OnSeconds = 2` alone
gives 2 s on, 2 s off); `InitialState` sets which phase it starts in. A gate, device or flow zone
can combine a timer with a `Link`: when its switch changes the state, the timer starts the new
state's phase afresh. A timed hazard is not a switch target. Use a positive `OffSeconds` when
specifying a separate off duration.

At load time, a switch's initial state is applied to its linked targets, overriding their own
initial states. Automatic changes affect the timed object itself. A switch's timer does not operate
its targets, and a gate's timer does not perform the obstruction check used when a key or switch
closes it. Avoid relying on these timers to synchronize linked objects or safely close a gate around
movers.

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
VerticalSmoothing = true     ; optional: soften vertical beam edges
OperateSound = DoorMove      ; (optional) played when operated by a key or switch
```

The matching key (`Kind = Collectable`, `Type = Key`, `Lock = RedDoor`) takes `CollectSound` and
`UseSound` (played together with the gate's `OperateSound`). The key is never used up. Its
`CollectSound` can play on contact even if the key cannot be picked up because its lock name or gear
slot is missing. Lock names match case-insensitively. With the Key slot selected, the player can
operate a matching gate within one cell of their collision shape. A key- or switch-operated gate
refuses to close over a solid moving body; if any linked gate is blocked, the entire switch operation
is refused. A gate may instead use one timed, one-shot `Clip` and omit `ClipWhenOn`: its first frame
is closed, its last is open, and it plays between them in either direction. `OpenDirection` optionally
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
Link = Bridge1               ; opened by a switch with the same link name
```

A gate cannot have both `Lock` and `Link`. Opening direction and beam direction are independent.
For animation, beam geometry, angles and light blending, see the gates section of the
[asset format reference](AssetFormat.md#34-world1_objectsini).

### 4.3 Switch, toggling

The player can operate a switch within one cell of their collision shape; enemies do not operate
switches. Each switch needs a `Link` shared by at least one target in the same world. One switch can
control several targets, but two switches cannot use the same link; a linked target without a
matching switch is also a load error.

```ini
[Lever]
Kind = Switch
Asset = Lever
Clip = off
ClipWhenOn = on
Link = Bridge1               ; required: matching target link
Latching = false             ; default: false (each operation toggles on/off)
```

### 4.4 Switch, latching

```ini
[Lever]
Kind = Switch
Asset = Lever
Clip = off
ClipWhenOn = on
Link = Bridge1               ; required: matching target link
Latching = true              ; manual operation turns it on, not off
```

A timer, if configured, can still change the switch's own state as described above.

### 4.5 Device, unlinked moving surface

An unlinked device's moving surface starts running even if the device's initial state is off. A
timer can subsequently change its state and surface movement.

```ini
[Belt]
Kind = Device
Asset = Belt
Clip = default
ConveyorDirection = Right    ; (optional)
ConveyorSpeed = 3            ; default: 3
```

### 4.6 Device, switched

Its switch sets the device's state and moving surface. A timer on the device can also change the
state independently, as described above.

```ini
[Belt]
Kind = Device
Asset = Belt
Clip = off
ClipWhenOn = on
Link = Belt1                 ; required for switching: matching switch link
ConveyorDirection = Right    ; (optional)
ConveyorSpeed = 3            ; default: 3
```

### 4.7 FlowZone, fixed direction

An area such as wind or a water current. Set `Medium = true` and choose a suitable material so
bodies experience the flow. An unlinked flow zone starts off unless `InitialState = On` is set.

```ini
[Wind]
Kind = FlowZone
Asset = Wind
Clip = default
Material = Air
Medium = true
InitialState = On
FlowDirection = Right        ; (required unless the clip name ends in _left/_right/_up/_down)
FlowSpeed = 12               ; default: 12
```

### 4.8 FlowZone, switched

Its switch sets whether the medium flows. A timer on the flow zone can also change its state
independently.

```ini
[Updraft]
Kind = FlowZone
Material = Air
Width = 7
Height = 11
Medium = true
Link = Fan1                  ; matching switch link
FlowDirection = Up           ; required here because there is no directional clip
FlowSpeed = 12               ; default: 12
```

The material-only placement defines the air volume. You can link a separate animated `Device`
representing a fan to the same switch.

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

A `DynamicObject` can also damage killable hazards when it hits them. Set `ImpactDamage` to a
finite, non-negative value; zero or omission disables impact damage. `ImpactHitSpeed` sets the
minimum impact speed in cells per second (default `5`) and requires `ImpactDamage`. Each fresh
contact applies damage once, subject to the hazard's health and recovery. Solid contacts use normal
closing speed; passable overlaps use relative speed. This does not make the object throwable.
`HitSound` can name a sound for physical impacts.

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
PatrolMinX = 10              ; (optional) default: 0 when only PatrolMaxX is set
PatrolMaxX = 30              ; (optional) default: world width minus object width
PatrolInitialDirectionX = Right ; (optional) Left or Right; default: inferred
```

Patrol bounds refer to the object's position, not its far edge. An omitted maximum uses the world
width or height minus the object's corresponding size, so its initial footprint fits at that bound.
Bounds must be finite and non-negative, with each minimum no greater than its maximum. The same
rules apply to kinematic patrols. Setting a bound enables patrol unless `Patrol = false`; without an
explicit initial direction, the object starts toward the farther bound.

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

Vertical patrol force defaults to zero. Give `PatrolMaxForceY` a positive value; with gravity
on, a value above 1 lets the object climb against gravity.

```ini
[Flyer]
Kind = DynamicObject
Asset = Flyer
Clip = fly
GravityAffected = true
PatrolMinY = 5               ; (optional) default: 0 when only PatrolMaxY is set
PatrolMaxY = 15              ; (optional) default: world height minus object height
PatrolMinX = 10              ; (optional) adds X patrolling
PatrolMaxX = 30              ; (optional)
PatrolInitialDirectionY = Down ; (optional) Up or Down; default: inferred
PatrolMaxForceY = 2          ; enough thrust to climb against gravity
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

When patrol is enabled, cruise speeds and force multipliers must be finite and non-negative; force
caps and blocked-turn time may also be `Infinity`. Invalid values for these active patrol settings
fail loading; patrol tuning keys are not applied when patrol is disabled. The force multiplier
controls how quickly patrol approaches its cruise speed; the force cap limits its strength in
multiples of the body's weight. Finite caps are scaled by the world's gravity, even when
`GravityAffected = false`: in zero gravity a finite cap produces no force, while `Infinity` remains
unlimited. On an axis without a patrol range, a dynamic body tries to return to its spawn position
if its force cap allows it.

A blocked patrol turns after `PatrolBlockedTurnTime` while touching an obstacle in its direction of
travel; flow or drag alone does not trigger a turn. Set the time to `Infinity` to keep trying.
`PatrolStayOnPlatform` follows one static or kinematic support at a time; while the body has no
suitable support, it keeps its last range.

---

## 6. ThrowableObject

A loose object the player can pick up and throw.

```ini
[Rock]
Kind = ThrowableObject
Asset = Rock
Clip = small
Gear = Rock                  ; (required) gear slot name from Global/Settings.ini [Gear]
Damage = 0.5                 ; default: 0.5
HitSpeed = 5                 ; default: 5 (minimum impact speed at which it hurts a Killable hazard)
Reusable = true              ; default: true (false = used up on a qualifying hit or after coming to rest)
ThrowSpeed = 20              ; default: 20
ThrowAngle = 30              ; default: 30 (degrees)
CollectSound = Name          ; (optional) played on pickup
UseSound = Name              ; (optional) played when thrown
HitSound = Name              ; (optional) physical impact at 1 cell/second or more
GravityAffected = true       ; default: true
InitialVelocityX = 0         ; default: 0
InitialVelocityY = 0         ; default: 0
```

A loose throwable is picked up on contact only if its gear slot exists. Action1 throws it from the
side the player last faced, provided no higher-priority action succeeds and there is room to throw.
The player's velocity is added to the configured throw speed. In flight it damages a killable hazard
on a qualifying fresh contact; its own `HitSound` instead reports solid impacts and world edges.
Passable hazards can take damage without producing an impact sound. Once loose, the throwable is not
pushed by moving hazards. A reusable object can be collected again after it comes to rest. A
single-use object's optional `EffectClip` plays when it is used up; the sprite must provide that clip.

---

## 7. Hazards

Keys shared by DynamicHazard, KinematicHazard and StaticHazard:

```ini
Damage = 1.0                 ; default: 1.0 (negative values fall back to the default)
Health = 1.0                 ; default: 1.0 (must be above 0; stomps and thrown objects each remove some, at 0 the hazard dies)
RecoverySeconds = 0.5        ; default: 0.5 (time between hits)
Killable = false             ; default: false (true allows stomps and qualifying impacts to damage it)
KillImpactSpeed = 5          ; default: 5 (minimum downward landing speed for a stomp to count; only applies to stomps, gentler touches are ordinary contact)
EffectClip = pop             ; (optional) played when killed
EffectPersists = false       ; default: false (true leaves the effect behind permanently, e.g. a dead husk)
HurtEffectClip = hurt        ; (optional)
HurtSound = Name             ; (optional)
KillSound = Name             ; (optional)
```

`Damage = 0` makes ordinary contact harmless, without hurt feedback or a recovery window; a
killable hazard can still be damaged. A qualifying stomp takes the attacker's `StompDamage` from
its health unless the hazard is recovering. A survivor bounces the stomper away and can still hurt
the player; a hit outside its recovery window also plays hurt feedback and restarts that window.
Impact-enabled dynamic objects and thrown objects can also damage a killable hazard. A defeated
hazard plays its kill sound; a configured persistent effect leaves harmless remains.

### 7.1 StaticHazard

Spikes, fire. Never moves; passable by default (hurts on contact).

```ini
[Spikes]
Kind = StaticHazard
Asset = Spike
Clip = up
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
GravityAffected = true
PatrolMinY = 5
PatrolMaxY = 15
PatrolMaxForceY = 2          ; enough thrust to climb against gravity
```

All patrol keys from 5.7 apply to `DynamicHazard`. A patrolling hazard can also pursue the player:

```ini
Attacker = true              ; default: false; requires a patrol
AttackRange = 8              ; positive detection distance, in character widths
RetreatRange = 10            ; greater than AttackRange; default: AttackRange * 1.25
```

Both ranges must be finite. Distance is measured between the centers of the player and hazard,
with one row counted as two character widths. The hazard starts chasing within `AttackRange` and
gives up beyond `RetreatRange`. It can detect the player again while returning to its patrol.

The hazard aims at the top center of the player's head and may leave its patrol bounds while
chasing. `PatrolStayOnPlatform` still limits horizontal movement to its current support. Walkers
pursue horizontally; flying hazards can also pursue vertically. Patrol speeds and forces govern
both pursuit and return. A blocked attacker keeps trying until the player escapes. It cannot jump
or find a route around obstacles, and it does not check line of sight. It does not teleport if
terrain prevents its return.

### 7.7 KinematicHazard, constant drift or fixed in place

Not moved by physics. Without patrol keys it keeps moving at its initial velocity forever (0 = fixed
in place, e.g. a static saw). On a patrolled axis the initial velocity is only a starting value that
the patrol then overrides.

```ini
[Chainsaw]
Kind = KinematicHazard
Asset = Chainsaw
Clip = horizontal
InitialVelocityX = 0         ; default: 0 (constant speed in cells/second; non-zero makes it drift)
InitialVelocityY = 0         ; default: 0
```

### 7.8 KinematicHazard, patrolling

Follows a prescribed path, slowing near its bounds and accelerating after turning. Collisions do
not change its own motion.

```ini
[Chainsaw]
Kind = KinematicHazard
Asset = Chainsaw
Clip = horizontal
PatrolMinX = 10              ; (optional) X path; default: 0 if only Max set
PatrolMaxX = 30              ; (optional) default: world width minus object width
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

Moves along a prescribed path, unaffected by gravity or collision response. Its motion can carry
bodies standing on it. With an optional `Link`, a switch with the same link name starts or stops the
object; without a link it always runs. Stopping sets velocity to zero. A patrolled axis accelerates
again when restarted, but a constant drift on an unpatrolled axis is not restored automatically.
Patrol moves each configured axis back and forth between bounds; arbitrary authored paths are not
supported. Kinematic objects are not constrained by world edges, so choose bounds or drift carefully.

### 8.1 Fixed or constant drift

Without patrol keys it keeps moving at its initial velocity (0 = fixed in place). On a patrolled
axis the initial velocity is only the starting value; the patrol then steers the velocity (usually
leave it out there). On an un-patrolled axis it stays as a constant drift.

```ini
[Platform]
Kind = KinematicObject
Asset = Platform
Clip = ancient
InitialVelocityX = 0         ; default: 0 (cells/second)
InitialVelocityY = 0         ; default: 0
```

### 8.2 Moving platform (horizontal)

```ini
[MovingPlatform]
Kind = KinematicObject
Asset = Platform
Clip = ancient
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
Clip = ancient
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
Clip = ancient
Patrol = true
```

---

## 9. Portal

Leads between the main world and its numbered sub-worlds.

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

Collectables are picked up on contact. `Motion` defaults to `Static`; it can also be `Kinematic`
or `Dynamic`. The latter can fall and be pushed; it accepts `GravityAffected` (default `true`).
A placed kinematic collectable starts stationary: `InitialVelocityX` and `InitialVelocityY` do not
set a collectable's starting velocity. `Type` determines the pickup's effect; an absent or unknown
type gives no pickup effect, even though the body can still participate in physics.

Shared keys:

```ini
Type = Diamond               ; (required for an effect) see variants
CollectSound = Name          ; (optional) pickup sound; see key exception below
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

Adds five points and one ring. When the ring count reaches the world's `RingsPerLife` threshold
(default 25), it resets to zero and grants an extra life, without restoring health. The player's
optional extra-life effect and sound can celebrate the award.

```ini
[Ring]
Kind = Collectable
Asset = Ring
Clip = default
Type = Ring
```

### 10.3 Power-ups

`Invincibility` blocks hazard and fall damage; `SpeedBoost` doubles sustained player-controlled
movement without changing jump impulses or equipment thrust. `HighJump` multiplies ground, climb,
hang and wall jump target speeds by 1.4, for roughly twice the height under constant gravity;
grip and effort limits still apply. It also multiplies the fall-damage impact-speed threshold by
1.4 while active. The normal threshold returns immediately when it expires, even in midair.

Each power-up lasts 8 seconds by default. `DurationSeconds` accepts a positive finite duration for
the placement. Picking up another of the same type restarts its timer with the new duration, rather
than adding time. Power-ups can be active together; tint priority is invincibility, speed boost, then
high jump. Timers pause with gameplay, carry through portals and clear on respawn. Player tint
settings are described in the [asset format reference](AssetFormat.md#24-settingsini-sections-per-asset).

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

Sets the respawn point. In this example, `EffectPersists = true` leaves the effect as a used marker.

```ini
[Checkpoint]
Kind = Collectable
Asset = Checkpoint
Clip = default
Type = Checkpoint
EffectClip = reached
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

Carried in the Key gear slot; opens a Gate with the same `Lock`. Without a non-empty lock name or
an available Key slot, the key stays in the world and cannot be picked up, although its configured
`CollectSound` can still play on contact.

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
separation without being immediately dropped again. Dropped items retain their contents and remain
in their sub-world during the run; starting a new run resets the world.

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

A dropped item keeps the player's facing and velocity. Its artwork is centered horizontally on the
player and aligned near their feet, subject to world bounds. Placed and dropped gear use world
artwork rather than carried clips. For facing variants, drop alignment and light-mask guidance, see
[gear artwork](AssetFormat.md#gear-artwork-placed-dropped-and-carried).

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

See the [asset format reference](AssetFormat.md#44-globalsettingsini) for container sprite settings.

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
preserved; the signed white-light value is limited to -100 through 100. The asset format reference
describes [sprite light masks](AssetFormat.md#sprite-light-masks-_lighttxt) and the
[lighting rules](AssetFormat.md#35-lighting-areas). A `Device` with off/on clips can switch a
sprite light source through its existing `Link`, independently of any area.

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
the applicable appearance overrides (section 1.2); any other key is a load error. For climbable
scenery, use a `StaticObject` with the appropriate interaction flags. For a switchable object, use
a kind that supports links, such as a `Device`. For the full draw order, see the
[asset format reference](AssetFormat.md#36-decorations-and-draw-order).

## 13. Kind summary

| Kind | Moves | Hurts | Special keys |
| --- | --- | --- | --- |
| Player | Yes (input) | Killable hazards by stomping | Entry, WalkSpeed, CrawlSpeed, FallDamage... |
| StaticObject | No | No | Span |
| Gate | No | No | Lock, Link, OpenDirection, LightDirection, LightDepth, LightStrength, LightAngleTop/Bottom/Left/Right, ClipWhenOn, InitialState |
| Switch | No | No | Link, Latching, ClipWhenOn, InitialState |
| Device | No | No | Link, Conveyor*, ClipWhenOn, InitialState |
| FlowZone | No | No | FlowDirection, FlowSpeed, Link |
| LightingArea | No | No | Width, Height, Lighting, Link, InitialState |
| BackgroundDecoration | No | No | Appearance keys only |
| ForegroundDecoration | No | No | Appearance keys only |
| DynamicObject | Physics | Optional impact damage | Patrol*, GravityAffected, InitialVelocity*, ImpactDamage, ImpactHitSpeed |
| ThrowableObject | Physics | Yes (thrown) | Gear, Damage, HitSpeed, ThrowSpeed |
| DynamicHazard | Physics | Yes | Patrol*, Attacker, AttackRange, RetreatRange, hazard keys |
| KinematicObject | Fixed path | No | Patrol* (speed based), Link |
| KinematicHazard | Fixed path | Yes | Patrol* (speed based), hazard keys |
| StaticHazard | No | Yes | hazard keys |
| TimedHazard | No | Yes, while on | Damage, ClipWhenOn, OnSeconds, OffSeconds |
| Portal | No | No | TargetWorld, TargetEntry |
| Collectable | Optional | No | Type, Motion, Lock, EffectClip, Facing (equipment only), InitialState (light capability only) |
