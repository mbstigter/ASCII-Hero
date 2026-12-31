# ASCII Hero — Asset file format reference

Sprites, worlds, colors, materials, and sounds are described in text files you can edit directly.
This reference explains how those files fit together. If you're new to world building, start with
the [world-building guide](WorldBuildingGuide.md); for placement options, see
[game object options](GameObjectOptions.md).

## 1. Folder structure

```
Assets/
	Global/
		Settings.ini
		ColorPalette.ini
		ColorPalette.htm
		SpriteLibrary.htm
		InterfaceColors.ini
		InterfaceColors.htm
		SoundLibrary.ini
		SoundLibrary.htm
		MaterialLibrary.ini
		MaterialLibrary.htm
		Worlds.ini
		Parallax/
			SkySet/
				SkySet_parallax_day_characters.txt
				SkySet_parallax_day_foregroundcolors.txt
				...                       (other time-of-day artwork)
		Sprites/
			Hero/
				Hero_settings.ini
				Walk/
					Hero_walk_idle_characters.txt
					Hero_walk_idle_foregroundcolors.txt
					Hero_walk_idle_backgroundcolors.txt
					Hero_walk_left_characters.txt
					Hero_walk_left_foregroundcolors.txt
					Hero_walk_left_backgroundcolors.txt
				Crawl/
					Hero_crawl_idle_characters.txt
					...
			Wall/
				Wall_settings.ini
				Wall_default_characters.txt
				Wall_default_foregroundcolors.txt
				Wall_default_backgroundcolors.txt
	Worlds/
		World1/
			World1_settings.ini
			World1_background_characters.txt
			World1_background_foregroundcolors.txt
			World1_background_backgroundcolors.txt
			World1_parallax_characters.txt        (optional, far-background strip at the top)
			World1_parallax_foregroundcolors.txt  (optional)
			World1_parallax_backgroundcolors.txt  (optional)
			World1_parallax_day_characters.txt    (optional time-of-day variant; also _dusk_, _dawn_, _night_)
			World1_objects.txt
			World1_objects.ini
			World1_thumb_characters.txt        (optional, world-selection screen preview)
			World1_thumb_foregroundcolors.txt  (optional)
			ColorPalette.ini      (optional, world-specific overrides/additions)
			MaterialLibrary.ini   (optional, world-specific overrides/additions)
			SoundLibrary.ini      (optional, world-specific overrides/additions)
			Sprites/
				WorldHazard/         (optional, world-specific sprite - a hazard unique
									 to this world, for example)
						WorldHazard_settings.ini
						WorldHazard_idle_characters.txt
						...
```

- **`Global/`** holds shared resources: the color palette, material library, game-wide default
  settings, reusable sprites and explicitly selected shared parallax sets. This is the default place
  to put a new sprite unless it's genuinely one-world-only.
- **`Worlds/{WorldName}/`** holds one folder per world, containing that world's own
  background/object-placement files, plus optional world-specific `Sprites/`, `ColorPalette.ini`,
  and `MaterialLibrary.ini` for anything that only makes sense within that one world (a unique
  hazard sprite, a world-specific color not used anywhere else, a special material only this world's
  puzzle needs). A world may be nested below `Worlds/`, for example
  `Worlds/WorldGroup/World1/`. Its identifier is the relative folder path using `/`, while the
  world's file prefix is the last folder name, such as `World1` in `WorldGroup/World1`. Local
  overrides and sub-worlds stay inside that world folder.

Asset paths are case-sensitive on the published site: folder names and filenames must exactly match
their references, including clip names and `[ClipFolders]` values. Windows may hide casing
mismatches locally. Before publishing a case-only rename, verify the exact folder and filename
casing on the published asset path.

### 1.1 Override/fallback resolution

For a world, local sprite files take precedence over shared sprites, while the local color, material
and sound libraries merge over their global counterparts:

- **Sprites**: `Worlds/{WorldName}/Sprites/{AssetName}/` is checked before
  `Global/Sprites/{AssetName}/`. This lets a world override a global sprite (e.g. a world-specific
  reskinned platform) by placing its settings file in a same-named local folder. The presence of the
  world-local settings file selects the entire local sprite. Overriding one sprite leaves every other
  sprite from `Global/Sprites/` as normal.
- **Group folders**: related sprites may be grouped under a shared folder by including it in the
  asset name, e.g. `Asset = Group/Variant` reads `Sprites/Group/Variant/`. Each grouped sprite is a
  complete asset with its own settings, and its files keep the plain variant name as their prefix
  (`Variant_settings.ini`, `Variant_{clipName}_characters.txt`).
- **Colors**: a local `ColorPalette.ini` replaces matching global color codes; other global codes
  remain available.
- **Materials**: a local `MaterialLibrary.ini` replaces each matching global material **section as
  a whole**, not just the keys it names. Include every property you want to retain in the local
  section; omitted properties use their normal defaults, not values from the global section. Other
  global materials remain available.
- **Sounds**: a local `SoundLibrary.ini` likewise replaces matching sound sections as a whole;
  omitted properties do not inherit their global values. Other global sounds remain available.

This keeps the common case (everything shared globally) requiring zero extra files, while still
allowing full per-world customization when actually needed.

**Example**: an ice-themed world could add `Worlds/IceWorld/Sprites/Player/` with a winter-clothed
reskin of just the `Player` sprite, plus a local `ColorPalette.ini` recoding a color to icy blues
and a local `MaterialLibrary.ini` adding a low-friction `Ice` material - while every other sprite,
color, and material the world uses still resolves to the global ones untouched.

Naming case convention: global shared files use capitalized names (`Settings.ini`,
`ColorPalette.ini`, `MaterialLibrary.ini`). Sprite names and folders preserve the asset's chosen
capitalized name, including internal capitals (e.g. `AirPack`). Clip names and layer suffixes are
lowercase: for example, `Hero_airpack_idle_characters.txt` combines the sprite name `Hero` with the
clip `airpack_idle`. A `[ClipFolders]` mapping such as `airpack = AirPack` can place that clip in a
capitalized subfolder; its value must match the folder exactly.

## 2. Sprite files

Each sprite asset lives in its own folder, with per-clip layer files named
`{AssetName}_{clipName}_{characters|foregroundcolors|backgroundcolors|light}.txt`. Its
`{AssetName}_settings.ini` supplies settings shared by its clips. A global sprite can omit that
file and use defaults, but a world-local sprite needs its settings file to select the local folder
instead of the global one (see §1.1).

- A sprite placement requests `default` when it omits `Clip`. The exception is a timed hazard
  with `ClipWhenOn`, which can omit `Clip` to be invisible while off. Player placements also request
  a clip at load time, even though movement poses select the player's displayed clips afterward.
- Each clip has its own layer files (`walk_idle`, `walk_left`, ...), whether it is static or animated.
- The asset name's last path segment supplies `AssetName`; a missing required layer fails loading.

Use lowercase clip names and, where applicable, order their parts as style, orientation, state,
`carried`, then facing or direction: for example `ancient_off`, `horizontal_on_up`, or
`on_carried_left`. Omit parts that do not apply. Use `on` and `off` for distinct device states and
`empty` for an exhausted item; names such as `firing` may describe equipment activity more
precisely. `idle` means the neutral facing of a posed character or carried item, not an inactive
device. These are authoring conventions: placement and equipment settings explicitly choose clip
names; they do not automatically select `on` or `off`. Gates may instead use one animated transition
clip, and a timed hazard may be invisible while off. A trailing `_left`, `_right`, `_up` or `_down`
can also supply a flow or conveyor direction where the placement does not specify one.

### 2.1 Layers

| File suffix                | Contents                                                            |
|------------------------------|----------------------------------------------------------------------|
| `_characters.txt`           | The visible glyph for each cell. Required, except for a glow-only effect clip (see `TintColor`). |
| `_foregroundcolors.txt`     | Foreground color code per cell (see `Global/ColorPalette.ini`). Optional.  |
| `_backgroundcolors.txt`     | Background color code per cell (see `Global/ColorPalette.ini`). Optional.  |
| `_light.txt`                | Light strength per cell, with independent dimensions. Optional; see below. |

Each character frame determines its own dimensions from its longest line and line count. Short
lines are padded on the right with `EmptyChar`. Corresponding color frames are padded or truncated
to those dimensions; missing frames, rows or files are treated as empty. A light layer instead has
its own dimensions and must have the same number of frames as the character layer.

In each frame-based artwork file, end every frame except the last with a line containing only
`//end frame`. End the final frame and the file with a line containing only `//end`, including for
single-frame files; do not add an extra empty line after it. For example:

```text
ABC
DEF
//end frame
GHI
JKL
//end
```

This is an authoring convention, not a loader requirement: a final marker may be omitted, and the
loader accepts either marker as a frame boundary for compatibility with existing assets. Consecutive
markers represent an empty frame. Markers end frames, not clips: each clip has its own files. Color
frames are matched to character frames by order, so their marker lines need not occur at the same line
numbers. For predictable artwork, author each color frame to match its character frame and make its
rows the same width, including any `EmptyChar` padding. These markers apply to sprite, thumbnail,
parallax and static world artwork layers; object-placement grids also use a final `//end` as described
in §3. They do not apply to settings files.

A multi-frame clip can animate over time or in response to travel, using settings in `[Animation]`
or `[Animation.{clipName}]`. It can instead hold a static frame when it has no applicable timing or
its mode is `Off`. `DefaultFrame` normally chooses the starting or held frame and can be set for the
asset or an individual clip. See §2.4 for timing, playback modes and the temporary-effect exception.

#### Sprite light masks (`_light.txt`)

An optional `{AssetName}_{clipName}_light.txt` describes the light produced by the current sprite
frame. A literal space means no light; `1` through `9` contribute 10% through 90% light, and `0`
contributes 100%. No other characters, including tabs, are valid. These are strengths, not palette
codes. The sprite's `EmptyChar` does not apply to this layer.

Each mask frame has its own dimensions, inferred from its content; short rows are padded with
spaces. It may extend beyond the artwork, including over empty character cells, without changing the
object's size or collisions. A light file must have exactly the same number of frames as its character
file. The active clip/frame supplies both artwork and light, so existing animation timing and facing
changes also animate or redirect the light. Omit the file on an unlit clip. A frame with no light can
be an empty line before its frame or file end marker. For example, a door's closed frame can have an
empty mask, followed by progressively stronger masks as it opens. The same
masks fade out automatically when its animation reverses. The light adds no visible artwork and does
not change the door's collision shape.

Position every clip's mask using one optional section in the sprite's settings file:

```ini
[Light]
OffsetX = -4
OffsetY = -2
```

Both offsets are whole world cells, defaulting to zero, relative to the artwork's anchor. A clip
whose mask sits differently from the others, such as the four facings of a light bar, can override
either offset in its own `[Light.{clipName}]` section; it falls back to the `[Light]` value for any
offset it leaves out:

```ini
[Light.on_right]
OffsetX = 2
OffsetY = -3
```

There are no placement overrides. For ordinary tiling, `Span` repeats artwork only and the light
mask stays anchored once. A sprite with fixed ends can instead repeat its light mask's middle
together with its artwork (see §2.5). Light masks work on fixed, moving and attached sprites, but
not UI icons or thumbnails. Their strength proportionally removes local area darkness and adds a
restrained glow, white by default: full strength removes all darkness and adds 50% white
brightening, including in daylight. By default, solid structure blocks light: a fixed or platform
object that is not passable lights its face towards the light and casts a shadow behind it. The
player, crates, other movable objects, passable objects and hidden or open gates do not block by
default. Each light is blocked separately, so another light can still reach a shadowed cell. A
placement can override the default with
`LightPassable = true` (a solid object that lets light through, such as a grille) or `LightPassable =
false` (a passable or movable object that blocks light, such as a dense bush). The value must be
`true` or `false`; omit it to follow the default. Player placements do not apply this override;
decorations never block light and reject the key.

The light shines from the middle of its mask unless the sprite's `[Light]` section names a different
spot, in whole or fractional cells from the sprite's top-left corner:

```ini
[Light]
OriginX = 0.5
OriginY = 0.5
```

Each origin is optional and must be a finite number. Use it when the mask is lopsided around the
light, such as a beam that only extends to one side. A clip can override either origin in its own
`[Light.{clipName}]` section, just like the offsets (for example `OriginX = 1.5` on a right-facing
bar whose full-block column is the right one of two cells). A sprite with a horizontal or vertical
`TileAxis`, such as a light bar, shines along its whole length instead of from one point: the
`OriginX/Y` value on the cross axis says how far from the bar's edge the light sits, and each cell
is lit from the nearest point along the bar. Shadows behind an object next to the bar therefore
run straight out from the bar, exactly as wide as the object.

By default, light is resolved onto the world character grid, with one uniform adjustment per world
cell. A moving mask cell shares its strength among the world cells it overlaps, proportional to
area: a strength-80 cell halfway across both axes contributes 20 to each of four cells. Neighbouring
mask cells and independent sources add together before source strength saturates at 100%. Artwork
still moves freely; the light blends between world cells without snapping the object or cutting
across individual world cells. Camera scrolling does not change the coverage or brightness.

Optional `[Light] VerticalSmoothing` lists the facings whose light masks soften vertical
transitions, without changing mask format, dimensions or offsets:

```ini
[Light]
VerticalSmoothing = Left, Right
```

The comma-separated names `Idle`, `Left`, `Right`, `Up` and `Down` are case-insensitive. Omission or
an empty value disables smoothing; booleans, numbers and unrecognized names are invalid. The final
`_idle`, `_left`, `_right`, `_up` or `_down` clip suffix selects the facing for both world and
carried sprites. Clips without a recognized final suffix never smooth, even when `Idle` is listed.
There are no per-clip overrides: `VerticalSmoothing` in `[Light.{clipName}]` is an error. After
whole-world-cell coverage is computed, the upper half uses 75% of the current cell's strength plus
25% of the cell above; the lower half uses 75% plus 25% of the cell below. Missing neighbors have
zero strength, producing a half-character fade fringe beyond the mask.
Each half is uniformly lit, with no horizontal smoothing or pixel blur. Narrow peaks soften;
constant-strength interiors retain their brightness. Frame counts and authored rows stay unchanged.

A placement may set `DimLight = 50` to remove 50% of every sprite light cell's strength. The default
is 0 (unchanged); 100 emits no sprite light. Values must be finite numbers from 0 to 100, without a
percent sign. Fractional strengths are retained. This applies across the placement's clips and frames
without modifying shared masks, artwork or collisions. A gear item retains its own dimming when
carried; the player's dimming does not override it. The setting does not dim `LightingArea` rectangles
or generated gate beams (which use `LightStrength`). Arrival spots do not accept `DimLight`.

A sprite placement may also set `LightColor = N` to tint its emitted light. The value must be one
defined single-character code (`0`-`9` or `A`-`Z`) in the merged global/world palette, with a `#RGB`
or `#RRGGBB` color. Omission gives white. It applies across that placement's clips without changing
the sprite or artwork. A carried item retains its own light color, independent of the player's. It
does not color lighting areas or gate beams, and is not accepted on arrival spots. Overlapping sprite
colors mix by their actual, unsaturated strengths, including white sources; dimming and fractional
cell coverage therefore affect the mix. Tint remains visible in darkness.

### 2.2 Empty space

By default, a plain space character (`' '`) means "no cell here" in the character and color layers.
This covers the common case directly: sprites can have blank padding around their silhouette, for
example at the corners of a round ball's bounding box. Light masks always use spaces for no light,
regardless of the setting below.

You can choose a different marker per asset in its settings file. For example, using a dot allows
literal spaces in the character layer to represent occupied cells:

```ini
[Layout]
EmptyChar = '.'
```

A character-layer cell containing `EmptyChar` is not part of the object and is excluded from
collision. The same marker means no authored value in the color layers; values at empty character
cells do not make those cells part of the sprite.

### 2.3 Materials

An asset's material is set for the whole object in its `settings.ini`:

```ini
[Physics]
DefaultMaterial = Stone
```

A clip can override the asset default with `[Physics.{clipName}] DefaultMaterial`. A placement's
`Material` takes precedence over both. The initial clip selects the material once when the object
spawns; changing clips later does not change its material or physics. Every non-empty cell uses that
material. There is no per-cell material layer; to combine materials (e.g. grass on sand), place
separate objects. Per-cell and sprite colors can still override the material's colors (§2.4).

### 2.4 `settings.ini` sections (per-asset)

```ini
[Layout]
EmptyChar = ' '

[Colors]
DefaultForegroundColor = F
DefaultBackgroundColor = D

[Physics]
DefaultMaterial = Wood

[Animation]
FrameDurationSeconds = 0.5
Mode = Loop
DefaultFrame = 0
```

**`[Layout]`**
- `EmptyChar` (default `' '`) — which character in layer files means "no cell here."
- `MaterialChar` (optional) — a placeholder character: every cell drawn with it is shown with the
  body's material's `Character` (§4.3), so one drawing serves every material (e.g. a door drawn once
  as `^^` shows as wood, steel or glass depending on its `Material`). Placeholder cells are ordinary
  solid cells, and their colors follow the usual color rules. Every material such a sprite is used
  with must have a `Character`; otherwise loading the world fails.
- `TileAxis` (default `None`) — whether this asset is a tileable unit (see §2.5); can be overridden
  per clip in `[Layout.{clipName}]`.

**`[Colors]`** (optional) — whole-asset default color codes (see `Global/ColorPalette.ini`), the
color analog of `[Physics] DefaultMaterial` (§2.3):
- `DefaultForegroundColor`/`DefaultBackgroundColor` — the color code used for any cell whose own
  `_foregroundcolors.txt`/`_backgroundcolors.txt` position is absent/empty. Resolution precedence
  for a given cell, checked in order, falling through whenever a step doesn't apply (code absent) or
  doesn't resolve (code not found in the palette): the cell's own per-cell code (from
  `_foregroundcolors.txt`/`_backgroundcolors.txt`) > the placement's own
  `ForegroundColor`/`BackgroundColor` (see §3) > this asset's default > the placement's material's
  color (see §4.3) > the world's own `[Colors]` default (see §3) > the interface color (§4.2) for
  the foreground; no fill for the background. This lets an asset be authored with no color layer
  files at all (e.g. a single-color platform or ball) while still overriding the interface color, or
  with color layer files that only mark a few special cells and leave everything else to fall
  through to this default.
- `DefaultBackgroundColor = None` — explicitly no background fill: every cell without its own
  `_backgroundcolors.txt` code is see-through, even if the material or the world has a background
  color (a placement's own `BackgroundColor` still wins). Useful for sprites drawn with characters
  that only partly fill their cell (e.g. `▄`, `▌`), so whatever is behind shows through the empty
  part. Only for the background: a drawn character always needs a foreground color.

**`[Physics]`** — controls material assignment:
- `DefaultMaterial` — the asset-wide default material used for every non-empty cell.
- `[Physics.{clipName}] DefaultMaterial` — optional default for objects spawned with that exact
  clip, overriding the asset-wide default. A configured name must be nonempty and the selected
  material must exist in the world's material library.

**`[Animation]`** (optional) — provides asset-wide defaults for multi-frame playback. Individual
`[Animation.{clipName}]` sections can override them or supply settings without an asset-wide
section. Without time or travel timing, a clip holds its starting frame:
- `FrameDurationSeconds` — how long each frame displays before advancing to the next, in seconds.
  Use a positive number. If it is absent, unparseable or not positive, the clip does not advance by
  time (unless it is travel-driven, see `CellsPerFrame`).
- `CellsPerFrame` (optional) makes the clip **travel-driven** instead of time-driven: it steps to
  the next frame each time the body has travelled this many cells, so the animation keeps pace with
  actual movement (and holds while the body stands still or is blocked). It must be a positive finite
  number; anything else is ignored. Travel is measured along the clip's own axis (horizontal for a
  `_left`/`_right` clip, vertical for an `_up`/`_down` clip, total speed otherwise) and relative to
  what the body moves against:
  - a moving body: its velocity relative to the ground it stands on, the ladder/rope it grips
    (including that surface's own running speed), or the flowing water it swims in, so a body
    carried along without moving itself does not animate;
  - a body that stays put: its own running surface speed (`ConveyorSpeed`/`ConveyorDirection`, e.g.
    a running rope or belt), or the flow of a `FlowZone` (zero while switched off, so the frame
    holds). When set, it wins over `FrameDurationSeconds`, which stays the fallback for a body that
    has no travel to measure (e.g. a running-surface clip placed without a `ConveyorSpeed`). With
    `CellsPerFrame = 1` and a repeating unit whose pattern shifts one cell per frame, the pattern
    moves at exactly the surface's speed; give such a clip a unit of at least 3 cells so its
    direction reads unambiguously.
- `Mode` (default `Loop`) — playback pattern:
  - `Loop`: cycles sequentially, wrapping at the end (0, 1, 2, 0, 1, 2, ...).
  - `PingPong`: bounces back and forth (0, 1, 2, 1, 0, 1, 2, 1, ...).
  - `Once`: advances sequentially like `Loop` (0, 1, 2, ...) but stops and holds on the last frame
    instead of wrapping back to the first. Useful for a one-shot transformation that should visibly
    play through once and then stay there (e.g. a hazard's "crumble" clip on being killed, if the
    object persists afterward as a decorative husk) - as opposed to `Off`, which never animates at
    all.
  - `Off`: disables playback entirely — the clip holds its starting frame even though it has
    multiple frames and `FrameDurationSeconds` is set. Useful for an inanimate variant of an
    otherwise-animated asset that still wants to share the same multi-frame art/settings file (e.g.
    a dead hazard variant that should render a fixed pose while a living one animates).
- `Reverse` (default `false`) — start playback toward lower frame indices. `Once` holds at frame 0,
  `Loop` wraps from frame 0 to the last frame, and `PingPong` starts in the reverse direction and
  bounces at either endpoint. At an endpoint, `PingPong` always moves inward. This also applies to
  travel-driven clips.
- `DefaultFrame` — the frame index a clip normally starts at; defaults to `0`, or the last frame
  when `Reverse = true`. An explicit asset-wide or per-clip value overrides that default. For
  `PingPong`, a middle frame lets the initial direction be visible. Static shape-variant clips can
  also select a frame other than `0`. A temporary effect is an exception: a forward-playing effect
  starts at frame `0`; a reversed effect starts at its `DefaultFrame`.
- `EffectDurationSeconds` (optional, per-clip only) — how long a temporary effect lasts. Use a
  positive finite number: a zero or negative duration does not expire the effect. If omitted, its
  lifetime is the number of frames times `FrameDurationSeconds`, or the game's fallback effect
  lifetime when no frame duration is configured. Use a positive finite frame duration for that
  calculation too. A looping clip continues looping for its lifetime. This does not shorten a
  persistent used marker.
- `OffsetX` / `OffsetY` (optional, per-clip only, default `0`) — shift a following effect relative
  to its body, in cells (negative `OffsetY` = higher). Player effects and a hazard's hurt effect
  follow their body; effects without a follow target stay at their spawn position and do not use
  these offsets.
- `TintColor` (optional, per-clip only) — first tint phase for an effect that follows a body: a
  palette code or `Normal` for the body's usual foreground colors. A clip with a `TintColor` and no
  drawing files is a glow-only effect: nothing is drawn, only the tint is applied. For example:

  ```ini
  [Animation.glow]
  EffectDurationSeconds = 0.6
  TintColor = L
  TintAlternateColor = M
  TintThirdColor = Normal
  TintBlinkSeconds = 0.1
  ```
- `TintAlternateColor` (optional) — second phase, a palette code or `Normal`; requires `TintColor`
  and `TintBlinkSeconds`. If omitted, the first phase remains steady.
- `TintThirdColor` (optional) — third phase, a palette code or `Normal`; requires `TintColor`,
  `TintAlternateColor` and `TintBlinkSeconds`. Phases repeat in that order.
- `TintBlinkSeconds` — positive finite length of each phase; required when using multiple phases.

The player sprite may define `[Animation.invincibility]`, `[Animation.speedboost]` and
`[Animation.highjump]` using these tint keys. Each tint applies while its power-up is active and uses
its timer rather than `EffectDurationSeconds`. Power-up tints take precedence over other effects;
invincibility has priority over speed boost, which has priority over high jump. No artwork file is
needed. Without a section the corresponding power-up still works but adds no tint.

Animation settings are resolved **per clip**, since clips of the same asset can have different
frame counts and pacing. `[Animation]` supplies defaults for `FrameDurationSeconds`, `CellsPerFrame`,
`Mode`, `DefaultFrame` and `Reverse`; `[Animation.{clipName}]` can override each of these for a
specific clip. Effect duration, offsets and tint settings are per-clip only:

```ini
[Animation]
FrameDurationSeconds = 1.5
Mode = PingPong
DefaultFrame = 1

[Animation.walk_left]
CellsPerFrame = 2.4
Mode = Loop
DefaultFrame = 0
```

Here, every clip defaults to the slow `PingPong` timing, except `walk_left`, which starts at frame
`0` and advances one frame per 2.4 cells walked, looping at the end. Different artwork states can
use separate clips of the same asset, each with its own animation settings.

### 2.5 Tileable assets

Some objects — platforms, walls, fences — are naturally repetitive: the same small unit repeated
however many times are needed to reach a given length. Rather than hand-authoring every possible
length as its own asset (or duplicating cells inside one oversized `_characters.txt`), an asset can
declare itself tileable along one axis via `[Layout] TileAxis` in its `settings.ini`:

```ini
[Layout]
EmptyChar = ' '
TileAxis = Horizontal
```

- **`TileAxis = Horizontal`** — the asset's `_characters.txt` (and matching
  `_foregroundcolors.txt`/`_backgroundcolors.txt`) is authored as **one unit** (any number of cells
  wide, any height). A placement's `Span` (see §3.4) sets the total width in cells; the unit is
  repeated side-by-side to fill it at spawn time.
- **`TileAxis = Vertical`** — the mirror case: the unit (any number of cells tall, any width) is
  stacked to fill the placement's `Span` in rows.
- **`TileAxis = None`** (the default, and the only option when the key is omitted) — the asset is
  not tileable; it is always used exactly as authored, `Span` has no effect.

The axis can also be set per clip in a `[Layout.{clipName}]` section, which overrides `[Layout]` for
that clip only (like `[Animation.{clipName}]` does for animation). This lets one asset hold a
horizontal and a vertical version that repeat in different directions:

```ini
[Layout]
EmptyChar = ' '

[Layout.horizontal]
TileAxis = Horizontal

[Layout.vertical]
TileAxis = Vertical
```

Tiling assembles each displayed frame in memory, at spawn and when animation advances. It repeats
the authored character and color grids to produce a normal full-size frame. Collision shape
derivation, rendering, and other frame consumers work identically whether that frame was assembled
or hand-authored.

#### Fixed ends

Optionally declare fixed ends around a repeatable middle in the same sprite:

```ini
[Layout]
TileAxis = Horizontal
StartLength = 1
EndLength = 1
```

For artwork `[abc]`, the ends are `[` and `]` and the repeating unit is `abc`. With `Span = 9` the
result is `[abcabca]`. For vertical tiling, start and end mean top and bottom, measured in rows
instead of columns. Either length can be omitted (zero); specifying either key enables fixed-end
assembly. Lengths must be non-negative whole numbers, a tile axis must be declared, and every frame
must leave at least one middle cell. `Span` is the finished total size, including ends; it must
leave at least one middle cell. Omitting it uses the authored frame as is. The keys can also be
overridden per clip in `[Layout.{clipName}]`.

For fixed-end sprites, the light mask grows or shrinks by the same number of cells as the artwork,
preserving its own ends and repeating its own middle. By default, the artwork's section boundaries
are mapped onto the mask using the axis offset. If the light's boundaries differ, specify either or
both lengths in `[Light] StartLength` and `EndLength`; they count mask cells, including overhang.
These settings apply to all clips of the asset. A mask's source and resulting length must each leave
at least one middle cell, and derived boundaries must lie within the mask; invalid layouts fail
loading. A blank light frame remains unlit. Existing sprites without fixed-end keys keep the
ordinary anchored-mask behavior.

For example, a platform asset would use `TileAxis = Horizontal` and a wall asset `TileAxis =
Vertical`.

### 2.6 Poses and facing (`[Poses]`)

Some assets — the player, and later any NPC that visibly changes posture or direction — need more
than one whole-body pose, each of which can also face `Idle` (its neutral orientation - facing the
viewer for a pose that moves horizontally, or whatever a pose's own neutral direction is otherwise,
e.g. facing the climbable while climbing), or one of four directions: `Left`/`Right` (horizontal -
walking, crawling, jumping, hanging), `Up`/`Down` (vertical - climbing), or any combination of all
four at once (e.g. swimming, which can move in all four directions). This is a second, orthogonal
axis on top of everything in §2.1-§2.5: each selected clip has its own frames and resolved
`[Animation]`/`[Animation.{clipName}]` timing. `EmptyChar` belongs to the asset; material is chosen
when the object spawns, not each time its pose changes. A pose/facing pair simply selects a clip,
not a new kind of clip content. For the player, stance is
the stored `Walk` or `Crawl` choice; the resolved pose also depends on the player's situation, so it
can be `Climb`, `Jump` or another movement pose. Equipment may change its artwork without changing
the movement pose or its sound. Pose changes also update collision shape from the selected frame.

#### Standard playable-character conventions

Assets referenced by `Kind = Player` use standard poses and folders automatically when `[Poses]` is
absent. No normal `[Poses]` or `[ClipFolders]` repetition is needed:

| Pose / folder | Required lowercase clips |
| --- | --- |
| Walk, Crawl, Jump, Hang, Clamber | `{movement}_idle`, `{movement}_left`, `{movement}_right` |
| Climb | `climb_idle`, `climb_up`, `climb_down` |
| Swim | `swim_idle`, `swim_left`, `swim_right`, `swim_up`, `swim_down` |

For example, `Hero_walk_left_characters.txt` lives in `Hero/Walk/`. The initial pose is Walk.
Optional Shimmy uses `climb_shimmy_idle/up/down` in Climb; omit the whole family to use normal Climb
instead. If any standard Shimmy artwork is present, all three clips are required. Standard pose
character files are required even when an equipment override exists; color and light layers remain
optional.

Explicit `[Poses]` replaces the convention pose map and must include every required player pose plus
Default; its normal clips retain the existing root-folder / explicit `[ClipFolders]` rules. With
convention-derived poses, explicit `[ClipFolders]` overrides conventional folders. Exact clip rules
take precedence over prefix rules. One-off effects stay in the asset root unless explicitly mapped.
Other sprite kinds retain opt-in pose metadata only; player poses are not inferred from every asset.

#### Explicit poses

Declared via an optional `[Poses]` section in `settings.ini`:

```ini
[Poses]
Default = Walk
Walk = walk_idle, walk_left, walk_right
Crawl = crawl_idle, crawl_left, crawl_right
Jump = jump_idle, jump_left, jump_right
Climb = climb_idle, climb_up, climb_down
Hang = hang_idle, hang_left, hang_right
Clamber = clamber_idle, clamber_left, clamber_right
Shimmy = climb_shimmy_idle, climb_shimmy_up, climb_shimmy_down
Swim = swim_idle
```

- Each non-`Default` key names a pose (`Walk`, `Crawl`, ...); its value is a comma-separated list of
  clip names, in any order. Which `Facing` each clip is for is read from **the clip name's own
  trailing suffix** - `_idle`/`_left`/`_right`/`_up`/`_down` - not from its position in the list; a
  clip with none of these suffixes is treated as `Idle`. A pose lists only the facings it actually
  has art for: just `_left`/`_right` for a pose that only ever moves sideways (walking), just
  `_up`/`_down` for one that only ever moves vertically (climbing), or all four directional suffixes
  at once for a pose that can move any of the four ways (swimming). Any facing a pose doesn't list
  falls back to its idle clip. A clip without a directional suffix counts as idle; if none is
  listed, the first clip is the idle fallback.
- `Default` names the pose active at spawn (required whenever `[Poses]` is present at all).
- Every clip named here is an ordinary clip following the normal `{AssetName}_{clipName}_*`
  file-naming convention (§2) - `[Poses]` only adds grouping metadata on top of clips that already
  exist; it introduces no new file-naming rule, and a clip's suffix is simply the tail end of its
  already-required name.
- `[Poses]` is entirely optional for other sprite kinds. Assets that don't declare it show whichever
  single clip a placement/spawn requests (e.g. `Clip = idle`), with no pose/facing switching.
  Playable-character loading uses the conventions above.
- Frame counts are independent per clip - a pose's `Idle` clip can have three frames (e.g. a subtle
  idle head-turn) while its directional clips have two frames each (e.g. a walk cycle), or one frame
  (a static crouched pose). Nothing about `[Poses]` requires matching frame counts across facings or
  across poses.
- A pose/facing change re-derives the object's size and collision shape from the active clip frame,
  without a separate format or validation rule.
- **Every clip's frame(s) across an entire pose set (every pose, every facing) should share the same
  width and height.** `Position` is a body's top-left corner and is *not* adjusted when a clip
  switch changes frame size - only `Size`/collision shape are re-derived. A pose authored with a
  genuinely smaller/larger box than the rest (e.g. a shorter `Crawl` pose) will visibly float above
  the ground (shrink) or sink into it (grow) instead of keeping its feet planted, since the top-left
  corner staying fixed moves the *bottom* edge. Convey a "shorter"/"crouched" pose by leaving
  authored rows/columns blank (a full-size box with an empty edge, the same way a pose narrower than
  its walk-cycle peers would leave empty side columns rather than a truly narrower grid) rather than
  by actually authoring a smaller grid. The shared player movement artwork uses a 5-by-3 canvas;
  its effect clips may have different dimensions. Empty canvas padding is excluded from physical
  bounds, and any visible cells added to the outer columns participate in collisions.
- For a character whose pose set follows movement state (the player being the main example), every
  supported pose, such as `Clamber` while crawling on a hangable surface, must have a matching
  explicit or convention-derived pose, and every clip in that pose must have at least its
  `_characters.txt` file (the matching `_foregroundcolors.txt`/`_backgroundcolors.txt` layers stay
  optional per §2.3). There is no generic fallback (e.g. defaulting to some idle clip) for a missing
  pose or clip. Missing required art causes an error when loading or using the pose.

Note the two different naming conventions used by this format, both intentional and unrelated: **a
`[Poses]` clip list is authored in any order, each clip's own name suffix
(`_idle`/`_left`/`_right`/`_up`/`_down`) saying which facing it's for**, while **a single clip's own
multi-frame `_characters.txt` for a Left/Idle/Right-style animation (e.g. `Hero_walk_idle`'s
head-turn) is authored `Left, Idle, Right`** (frame order within that one clip, unrelated to
facing), since that is the natural sequence for a symmetric `PingPong` head-turn to bounce through.

### 2.7 Organizing clips into subfolders (`[ClipFolders]`)

A simple asset (a pipe, a wall) has only one or two clips kept as a flat folder of files. A busy
multi-pose asset (`Player`, and any future NPC with many poses) accumulates many files per pose and
reads more clearly split into one subfolder per pose. Both layouts are supported with **no change
to how a world's `_objects.ini` references the asset or its clips**. Placement and settings use the
plain clip name (`walk_idle`, `hang_left`, ...); only the on-disk layout changes.

An asset opts into subfolders via an optional `[ClipFolders]` section in its own `settings.ini`,
mapping a clip-name prefix to the subfolder its files live in:

```ini
[ClipFolders]
walk = Walk
crawl = Crawl
```

- Each key is either an exact clip name (e.g. `hurt`) or a prefix matching the part of a clip name
  before its first `_` (e.g. `walk` matches `walk_idle`, `walk_left`, `walk_right`). The longer,
  exact-clip-name form is checked first, so a prefix rule (`walk = Walk`) and a same-named exact
  override (`walk_left = SomeOtherFolder`) can coexist if ever needed.
- Its value is the subfolder name (relative to the asset's own folder) that clip's files are read
  from, e.g. `Hero_walk_idle_characters.txt` lives at `Hero/Walk/Hero_walk_idle_characters.txt`
  instead of directly under `Hero/`.
- A clip whose name (or prefix) has no mapping is read from the asset's own root folder. Standard
  player poses are an exception: player loading supplies their conventional folder mappings when
  `[Poses]` is absent, as described in §2.6. `{AssetName}_settings.ini` itself always stays in the
  asset's root folder regardless of `[ClipFolders]`.
- This is purely a file-organization convenience — it has no effect on `[Poses]`,
  `[Animation.{clipName}]`, tiling, or anything else described above, all of which keep referring to
  clips by their plain name.

A busy multi-pose asset (such as a playable character) can use this: its `{AssetName}_settings.ini`
(and any one-off effect clip) stay in the root folder, while each pose's clips (`walk`, `crawl`,
`jump`, ...) live in their own matching subfolder (`Sprites/Hero/Walk/`, `Sprites/Hero/Crawl/`,
...).

### 2.8 Building kits (styles as clips)

A building kit can group architectural pieces by **style** (an era or theme): make each kind of
piece a sprite asset and give it a clip for each style. For example:

```
Sprites/
	Column/
		Column_settings.ini
		Column_stylea_characters.txt
		Column_styleb_characters.txt
	Floor/
		Floor_settings.ini
		Floor_stylea_characters.txt
		...
```

- Clip names can use the lowercase style name, optionally followed by a variant (`stylea_left`,
  `stylea_1`).
- For interchangeable styles, give clips the same placed footprint and tiling axis. A world can
  then change `Clip` (and, if needed, `Material`) without moving the placement. Tileable source
  units can have different lengths along their tiling axis when a placement supplies `Span`.
- Materials determine physics and default colors. Styles can share a material or use different
  ones; select one with `Material` on the placement or `DefaultMaterial` on the asset or initial
  clip.
- A solid placement can be made passable with `Passable` (§3.4). For purely visual scenery that
  never participates in physics, use a background or foreground decoration instead.
- Pieces shared between styles can use placement colors and materials; they can also have their own
  style-specific clips when different artwork is useful.

## 3. World files

Structurally, a world is a mandatory object-placement layer (the world's sole authoritative layout
definition) plus optional purely visual parallax, background and foreground art layers. The names
below use `World1` as an example world name, not a required prefix.

```
World1_settings.ini                    (optional)
World1_parallax_characters.txt          (optional)
World1_parallax_foregroundcolors.txt    (optional)
World1_parallax_backgroundcolors.txt    (optional)
World1_parallax_day_*.txt               (optional, likewise _dusk_, _dawn_ and _night_)
World1_background_characters.txt        (optional)
World1_background_foregroundcolors.txt  (optional)
World1_background_backgroundcolors.txt  (optional)
World1_foreground_characters.txt        (optional)
World1_foreground_foregroundcolors.txt  (optional)
World1_foreground_backgroundcolors.txt  (optional)
World1_objects.txt
World1_objects.ini
```

- `World1_objects.txt`/`World1_objects.ini` are the world's **mandatory, sole authoritative** layout
  definition. Use a single grid in `World1_objects.txt` followed by `//end` on its own line, with no
  extra empty line. The final marker is optional for compatibility; multiple grids are not supported.
  The grid's widest line and line count set the world's width and height — never the background or foreground
  layers, which are always purely visual and optional, padded to those dimensions with any missing
  rows/columns filled with `EmptyChar`. `World1_objects.txt` marks where object instances spawn;
  it never overwrites or conflicts with the background/foreground layers — all are composited
  independently at load/render time.
- `World1_background_*` is optional, purely visual background art, such as distant mountains; it is
  never physically solid. End each background and foreground layer file with `//end` on its own line,
  without an extra empty line. Unlike an animated sprite, the world background uses only the first
  frame of each layer. Missing rows and columns are padded and excess artwork is clipped to the world
  size. An absent characters file leaves nothing drawn on this layer.
- `World1_foreground_*` is the background layer's counterpart on the other side of the scene: purely
  visual, drawn last — on top of every game object and foreground decoration (see section 3.6) —
  instead of first. This is for static drawn
  decoration meant to always read as being in front of everything else (e.g. prison bars, an
  overhanging foliage strip, a window frame). For animated or light-giving decoration, or one reused
  in several places, use a `ForegroundDecoration` placement instead. Entirely optional — a world
  with no `World1_foreground_characters.txt` simply has nothing drawn on this layer. When present,
  it is **not** sized independently from its own content — like the background layer, its dimensions
  are fixed to the world's own width/height (from `World1_objects.txt`), with any missing
  rows/columns padded with `EmptyChar`. This layer is always purely visual, never physically solid.
- `World1_parallax_*` is a far-away strip (sky, stars, distant hills) along the top rows of the
  world, drawn behind everything else, the background layer included. Unlike the other layers it is
  sized by its own content, and it is repeated sideways across the whole width of the world, so a
  narrow piece makes a repeating pattern and a piece as wide as the world makes one panorama. It may
  be at most as tall as the world, but keep it to the sky above the playing area (a handful of rows)
  - it only scrolls sideways at its own pace (`[Parallax] Speed`), while going up or down moves it
  along with the world. Like a sprite clip it may hold several frames, all the same size, using the
  markers from §2.1 and animating with the `[Parallax]` keys (e.g. twinkling stars). Color frames
  correspond by order; missing frames are empty. To fill a sky with per-cell background colors,
  choose a world `EmptyChar` other than space and draw literal spaces with background color codes.
  Alternatively, set one `[Parallax] Backdrop` color behind the whole strip. Empty-marker cells
  remain transparent and show the backdrop or, without one, the world's `WorldBackdrop`. It is
  purely visual, never physically solid, and is darkened by lighting like any
  other part of the world. Entirely optional; a sub-world never has one.
- `World1_parallax_day_*`, `World1_parallax_dusk_*`, `World1_parallax_dawn_*` and
  `World1_parallax_night_*` are optional time-of-day versions of the parallax strip, each with the
  same layer rules (they may differ in size). Each needs a characters file; color files are optional.
  A world has either the plain `World1_parallax_*` strip, or versions for exactly day and night, or versions for all four of
  dawn, day, dusk and night; any other set of versions is a load error, and a plain strip next to
  time-of-day versions is ignored. With `Clip = Auto`, the world selects a version for the player's
  local time when it starts (the hours are set in `Global/Settings.ini` `[TimeOfDay]`, §4.4). Every
  used version is checked at load, whatever the time; `Clip` can also select a version explicitly.


The optional `World1_settings.ini` supplies settings at world scope. If it is absent, the game uses
the applicable defaults. For example:

```ini
[Layout]
EmptyChar = ' '

[Colors]
DefaultForegroundColor = G

[Physics]
Gravity = 40
```

**`[Layout]`** — `EmptyChar` (default `' '`), same meaning as for a sprite asset, applied to this
world's own background/object-placement grids.

**`[Colors]`** (optional)
- `DefaultForegroundColor`/`DefaultBackgroundColor` — the world-scoped fallback in the same
  color-resolution precedence chain described in §2.4: checked after a cell's own per-cell code and
  after the sprite's own `[Colors]` default (background cells have no owning sprite so skip straight
  to this world default), before finally falling back to the interface color (§4.2) for the
  foreground and no fill for the background. They only color cells that draw a character; they never
  fill empty cells. Leave `DefaultBackgroundColor` unset to let drawn characters show the backdrop
  behind them.
- `WorldBackdrop` — the world's background: the whole view (and the world's thumbnail on the
  world-selection screen) is filled with this color before anything is drawn, so every empty cell
  shows it instead of black. It never changes the colors of drawn characters. Use it instead of a
  background layer that is just spaces with a background color.
- `InterfaceBackdrop` (optional) — the percentage of black applied behind individual in-world
  interface items: the HUD, gear slots and center, message boxes and debug labels. The gear center
  is 7 cells wide by 4 high; longer names and resource counts have backdrops extending behind their
  text. It darkens the already-lit world without dimming the interface. Use a finite number from `0`
  (no backdrop) to `100` (solid black); fractional values are allowed. The default is `25`; set `0`
  to disable it or use a higher value for a stronger backdrop. Overlapping panels do not darken
  twice. When the World Complete box shows a medal, the area inside its border uses at least `80`
  so the medal stands out; the border itself still follows this setting.

**`[Parallax]`** (optional) — settings for the parallax layer above. It requires a local
`World1_parallax_characters.txt` file or time-of-day versions, unless `Source` selects a shared set.
Unknown parallax keys and unknown `[Parallax.<version>]` sections cause a load error.

For example, with both day and night character files (or all four time-of-day files):

```ini
[Parallax]
Clip = Auto
Speed = 0.2
FrameDurationSeconds = 0.5

[Parallax.Day]
Backdrop = C
Drift = 0.5
FrameDurationSeconds = 1
```

- `Source` — optional shared set name, for example `Source = SkySet` reads
  `Global/Parallax/SkySet/SkySet_parallax_day_characters.txt` and the corresponding other art files.
  Names must be non-empty and contain only ASCII letters, digits, hyphens or underscores; path and
  filename casing must match exactly. Without `Source`, the world-local files are used. With it,
  only the shared set is used, not a mixture or fallback to local files. A missing set or incomplete
  set of required time-of-day character files is a load error; color files remain optional. Only
  allowed in `[Parallax]`. The world's own empty character, palette, backdrop, animation and drift
  settings still apply, so configure them compatibly with the shared artwork.
- `Clip` — which version of the strip to show: `Auto` (the default) shows the plain strip, or
  selects a version for the local time when the world loads. `Default`, `Dawn`, `Day`, `Dusk` or
  `Night` selects that version instead, which the world must be using. Handy for previewing a
  version. Only allowed in `[Parallax]` itself.
- `Speed` — how fast the layer scrolls sideways compared to the world: `0` keeps it fixed on screen
  (infinitely far away), `1` moves it along with the world, and values in between make it lag
  behind. A number from `0` to `1`; the default is `0.2`. The farther away the scenery is meant to
  be, the lower the value.
- `Drift` — makes the strip move sideways by itself, in cells per second (e.g. passing clouds);
  positive moves right, negative left. The default is `0`.
- `Backdrop` — one color code filling the strip's rows across the world's width behind its
  characters, a quick alternative to a background colors file for a plain-colored sky. Cells without
  a fill of their own show it. Without it, the world's `WorldBackdrop` shows through. It is also the
  simplest way to give the top rows of a world a different background color: make
  `World1_parallax_characters.txt` one column wide, with one line per row to color, each holding
  just the world's `EmptyChar`, and set `Backdrop`.
- `FrameDurationSeconds`, `Mode`, `DefaultFrame` and `Reverse` — animate a strip with several frames
  using the same playback modes as sprite clips (§2.4), but checked strictly:
  `FrameDurationSeconds` must be finite and above `0`, `Mode` one of `Loop`, `PingPong`, `Once` or
  `Off`, `DefaultFrame` an existing frame number and `Reverse` `true` or `false`. `DefaultFrame`
  defaults to `0`, including when `Reverse = true`; set it explicitly to start at the last frame.
  Without `FrameDurationSeconds` the strip stays on `DefaultFrame`.

`[Parallax.Dawn]`, `[Parallax.Day]`, `[Parallax.Dusk]` and `[Parallax.Night]` give a time-of-day
version its own values for any of these keys except `Source` and `Clip`; a key a version does not set
falls back to `[Parallax]`, then to the default. Such a section requires that version's characters
file in the chosen local or shared set.

**`[Physics]`** (optional) — `Gravity`, this world's gravity acceleration in world cells per second
squared; falls back to `Global/Settings.ini` (§4.4). Gravity always pulls down: the value must be a
finite number of at least 0 (0 = weightless). A negative or unreadable value stops the world from
loading with an error. Patrol strength caps are given in multiples of a body's weight, so at 0
gravity a finite cap gives no patrol force; an unset (unlimited) horizontal cap stays unlimited.

**`[World]`** (optional) — `Title` names this world on the world-selection screen (see §3.2). It
falls back to the last folder name (for example `World1` for `Worlds/WorldGroup/World1/`) if omitted.
`Lives` (default 3) is the number of lives the player starts with. `RingsPerLife` (default 25) is how
many rings give an extra life. Use positive integers: if either is missing, invalid or not positive,
its default is used. `BronzeScore`, `SilverScore` and `GoldScore` (defaults 10, 50 and 100) set the
minimum scores for the medals shown when the player completes the world. Each threshold is a
non-negative integer and they must be ordered Bronze <= Silver <= Gold. A missing key uses its
default; invalid or out-of-order values fail loading. The highest threshold met determines the medal;
scores below Bronze earn no medal. The completion screen displays an animated medal when earned; the
best medal earned for each world is saved in browser local storage when available. The player's
health is full at the start of each life; hazards can reduce it, and an empty bar costs one life.

`HUD` controls the player, gear and timer boxes together. It defaults to `true`; set it to `false`
for an unobstructed view, such as a demo:

```ini
[World]
HUD = false
```

When the HUD is hidden, the gear wheel cannot be opened. Other gear actions, debug overlays and
menus remain available. A configured timer continues to count down, play its warning sounds and
end the run when it expires, even while its box is hidden. Omit `Timer` for an untimed world.
Sub-worlds inherit the main world's HUD setting. Values other than `true` or `false` fail loading.
Opening the gear wheel also requires a player and at least one gear slot in `Global/Settings.ini`.

Timer validity is independent of `HUD`: a main world with an unnamed player placement may set a
`Timer` whether the HUD is visible or hidden. A playerless main world cannot set a timer, even when
`HUD = false`; a playerless sub-world may inherit its main world's timer.

`Timer` (optional) sets a countdown in `mm:ss`, from `00:01` to `99:59`, with both fields exactly two
digits and seconds from `00` to `59`; invalid values fail world loading. For example, `Timer = 02:30`
gives two minutes and thirty seconds. Omit the key for an untimed world. The top-right HUD shows the
remaining time with leading zeros, rounded up to the next whole second, beneath a turning clock
icon in a 7x4 box. During the final 10 seconds its border glows in the chosen interface color and
`TimerTick`/`TimerTock` sounds alternate every half-second; override those sound sections in a world's
`SoundLibrary.ini` to change them. The countdown uses gameplay frame time, pauses during loading, the
gear ring and exit confirmation, and keeps its remaining time across lost lives and portals into sub-worlds.
Death and portal effects during play still consume time. Reaching WorldEnd stops it immediately;
expiry before reaching the flag ends the run with a blue "Time's Up!" box. As on other result screens,
confirm keys must be released after one second before a fresh press returns to world selection.
Starting a new run resets the countdown.

A world may omit the unnamed `Kind = Player` placement if a physics body sets `CameraTarget = true`.
No special world mode or settings key is needed. Playerless worlds use ordinary physics, collision,
animation and camera systems, but skip player controls and the player and gear HUD boxes even when
`HUD = true`. Escape still opens exit confirmation; debug overlays remain available. A world
matching the viewport dimensions cannot scroll.

### 3.1 World thumbnail (`{Name}_thumb_*`)

```
World1_thumb_characters.txt
World1_thumb_foregroundcolors.txt   (optional)
World1_thumb_backgroundcolors.txt   (optional)
```

- An ordinary clip grid (§2.1-§2.3's rules apply as-is: `EmptyChar`-is-blank, optional color layers,
  and frame markers) with one difference: every frame's size is **fixed at exactly 16 wide x
  8 tall**, not derived from its own content or any other file. This is what the world-selection
  screen (§3.2) renders for every world in its row, so every world's thumbnail needs to agree on one
  fixed size for that row to line up.
- For animation, use multiple frames and set `FrameDurationSeconds` and optionally
  `Mode` and `DefaultFrame` in `[Animation.Thumbnail]` in the world's settings. The playback modes
  match sprite clips (§2.4), but thumbnails do not use sprite `Reverse` or travel-driven settings.
  Without a positive frame duration, the thumbnail holds on its selected `DefaultFrame`; without
  the section, it holds on frame 0.
- Background color follows the same resolution precedence as an in-game cell (§2.4): a cell's own
  `_thumb_backgroundcolors.txt` code, then this world's own `[Colors] DefaultBackgroundColor` (§3),
  then the world's `WorldBackdrop`, which also fills the thumbnail's empty cells. A thumbnail has no
  material - it is a small decorative preview, not a physical/collidable object, so that concept
  doesn't apply.
- Entirely optional per world; a world with no `_thumb_characters.txt` simply has no preview art
  (the selection screen falls back to a blank/placeholder box - see §3.2), the same "missing file =
  absent, not an error" rule as every other optional layer in this format.

### 3.2 World-selection screen

Before any world loads and plays, the game shows a single row of world thumbnails (§3.1) with each
one's `Title` (see `[World]` above) displayed above it. Thumbnails use the same font and cell grid as
the game and resolve colors through their world's merged palette. The selector uses box-drawing
glyphs in the chosen interface color.

- The row shows 5, 3 or 1 thumbnail slots, choosing the largest odd count that fits the viewport
  and does not exceed the number of worlds.
- The default selection is the first world listed in `Global/Worlds.ini` (§4.6). The selector box
  surrounds the selected thumbnail and moves between the visible slots. When selection moves beyond
  the visible row, the row scrolls to bring it into view.
- Left/Right (or A/D) moves the selection one world at a time (edge-triggered - holding the key down
  does not repeat); the row only scrolls once the selection would otherwise land outside the visible
  slots, at which point it shifts by one thumbnail so the selection stays visible.
- Up/Down (or W/S) cycles the control presets from `Global/Settings.ini` (§4.4). The single-line
  control display shows only the selected preset's advertised keys, with an empty row above it.
  The selection is saved by preset identifier in browser local storage when available; if that
  identifier is no longer configured, the first preset is used.
- Page Up/Down cycles the interface colors (§4.2). These keys are reserved for color cycling on
  this screen, even if a preset assigns them to another function.
- Enter, Space, or the selected preset's Jump or Action1 key confirms the selected world, except
  when that preset key is Page Up/Down.
- Easter egg codes can be entered in uppercase after the introductory animation. Shift and Caps
  Lock do not interrupt entry. Matching letters still operate menu directions, but do not confirm a
  world. A mismatching key resets the sequence and works normally for menu controls; a held key
  does not repeat code entry.

The available selection is an authored manifest (`Global/Worlds.ini`, §4.6), so worlds omitted from
that list do not appear in the thumbnail row. Nested worlds may still exist outside the manifest.

### 3.3 Object placement codes

- A placement code is a **single character**: usually a digit `0`-`9` or an uppercase letter
  `A`-`Z`. Additional symbols such as `!`, `%` and `&` can be used when more codes are needed. Do
  not use whitespace, the world's empty character, or INI syntax characters (`;`, `=`, `[`, `]`,
  `'`). Letter codes are case-insensitive: lowercase letters do not provide additional codes. Each
  code occupies exactly one grid cell, so the placement grid stays aligned 1:1 with the background
  grid's dimensions. There are no multi-character codes. The same code can be placed any number of
  times, and every placement shares that code's section.
- Letter choices (e.g. `P` = player/spawn, `E` = hazard, `M` = moving object, `S` = static/scenery)
  are a **world-author convention only**. Each code is a lookup key into `[ObjectCodes]`; the
  character itself has no built-in meaning.
- A marker only needs to appear once, at an object's anchor cell (its top-left). The object's own
  sprite dimensions (from its `_characters.txt`) determine its full footprint — multi-cell objects
  do not need repeated markers.
- Empty cells in `World1_objects.txt` use the world's `[Layout] EmptyChar` (a space by default).
  A marker with no matching `[ObjectCodes]` entry is ignored; if an object does not appear, check
  its code and mapping as well as its placement.

### 3.4 `World1_objects.ini`

```ini
[ObjectCodes]
P = Player
C = Creature

[Player]
Asset = Player
Clip = walk_idle
Kind = Player

[Creature]
Asset = Creature
Clip = idle
Kind = DynamicHazard
```

Every placement section requires `Kind`, which chooses the object category; use the exact casing
shown in the object options, such as `StaticObject`. Most also need either `Asset`, naming a sprite,
or `Material` plus `Width` and `Height` for a materials-only object. A `LightingArea` is the
exception: it is a visual rectangle with its own required settings and no sprite or material.
Missing required settings cause a load error. For sprite-based placements, `Clip` normally defaults
to `"default"`; the requested clip must exist even for an invisible named player entry. Some kinds
select different clips for their pose or state, as described below.

#### Materials-only objects

A section may skip `Asset`/`Clip` entirely and instead name a `Material` (one already defined in
`MaterialLibrary.ini`, see §4.3), `Width` and `Height`. This creates a rectangular body filled with
that material's `Character` glyph and colored by its `ForegroundColor`/`BackgroundColor`, without an
authored sprite asset or `_characters.txt`. Its kind and interaction flags determine whether it is
solid or passable:

```ini
[StoneBlock]
Material = Stone
Width = 4
Height = 2
Kind = StaticObject
```

The material named must have a `Character` configured in `MaterialLibrary.ini`, **or** the section
itself must supply its own `Character` override (see below); one with neither cannot be used for a
materials-only object, and loading throws an error explaining which key is missing. For a sprite-based
placement, the material's `Character` can also supply glyphs where the sprite uses its configured
`MaterialChar` placeholder; literal glyphs remain unchanged.

A materials-only section may also override any of its three visual keys away from the shared
material's own defaults, as a sprite-based placement can for its foreground and background colors:

- `Character` — overrides the glyph away from the material's own `Character`, for this placement
  only.
- `ForegroundColor`/`BackgroundColor` — override the color away from the material's own
  `ForegroundColor`/`BackgroundColor`, for this placement only.

For example, to simulate a patch of polluted water without affecting every other `Water` placement
in the world:

```ini
[PollutedWater]
Material = Water
Width = 6
Height = 3
Kind = StaticObject
Character = ~
ForegroundColor = G
Passable = true
Medium = true
```

Materials-only objects are meant for simple, uniformly-filled shapes, such as a slab or a medium
volume. They have no `Clip`/`EffectClip`, no tiling (`Width`/`Height` already give the
placement's final size directly, so `Span`/`TileAxis` do not apply), and no per-cell layering (e.g.
a strip of grass on top of brick needs an authored sprite, not a materials-only object). The table
below summarizes what each style supports:

| Capability | `Asset`-based object | Materials-only object |
| --- | --- | --- |
| Requires authored sprite files | Yes | No |
| Size source | Sprite's own `_characters.txt` (optionally tiled via `Span`) | `Width`/`Height` keys |
| Per-cell character/color layering | Yes | No (one glyph/color for the whole shape) |
| `Clip`/`EffectClip` | Yes | No |
| `Span`/`TileAxis` tiling | Yes (if the asset is tileable) | No (not applicable) |
| `Character`/`ForegroundColor`/`BackgroundColor` overrides | `ForegroundColor`/`BackgroundColor` only | All three (`Character` overrides the material's own `Character`) |
| Glyph source | Sprite artwork; `MaterialChar` cells use the material's `Character` | Material's `Character` or the placement's `Character` override |
| Color source | Per-cell colors, placement and sprite defaults, material, world defaults, then interface foreground | Placement and material colors, then applicable world defaults |
| `Material` key's role | Optional override of the spawned material | Required - names the object's only material |
| Best for | Animated or visually detailed objects | Uniform slabs or medium volumes of one material |

Each `[ObjectCodes]` entry maps a placement code to a section. Every occurrence of that code uses
the settings in the same section. To give one creature a different patrol range, for example,
create another section and map a different code to it; you can then place that code wherever you
want the variation. The loader also collects sprite and clip dependencies from mapped sections whose
codes do not appear in the grid, so a missing referenced asset or clip can still prevent loading.

There is no placement-time frame-selection key. A clip's starting or static frame is controlled in
its sprite settings by `[Animation] DefaultFrame`, optionally overridden by the clip's own
`[Animation.{clip}]` section (see §2.4).

An optional `Span` key sets the total length, in cells, of a tileable asset (see §2.5, `TileAxis`)
along its declared axis for this placed instance: width for a horizontal asset, height for a
vertical one. The authored unit is repeated to fill it; for fixed-end sprites, only the middle
repeats. When the span is not a whole multiple of the unit, the last repetition is cut off. Omitting
`Span` uses the authored length. It has no effect on non-tileable assets. This lets one small
authored unit produce platforms/walls of whatever length each placement actually needs, without
hand-authoring a separate asset per length. For example, with your own horizontally tileable
`MyPlatform` and vertically tileable `MyWall`, each providing a `default` clip:

```ini
[Platform]
Asset = MyPlatform
Clip = default
Kind = StaticObject
Span = 8

[Wall]
Asset = MyWall
Clip = default
Kind = StaticObject
Span = 6
```

#### Assembling reusable sprite components

A placement can instead surround a tileable middle asset with one or two separately authored fixed
ends:

```ini
[Support]
Kind = StaticObject
Asset = Shaft
Clip = decorative
StartAsset = Capital
StartClip = decorative
EndAsset = Base
EndClip = decorative
Span = 12
```

`Asset`/`Clip` select the middle and its `TileAxis`; `StartAsset` and `EndAsset` are optional. Their
corresponding clip keys default to `default`. Start means left or top, end means right or bottom.
All pieces must have the same height for horizontal tiling, or the same width for vertical tiling.
The placement anchor is the top-left of the finished object. `Span` includes the ends and must leave
at least one middle cell; when omitted, the middle appears once. Individual pieces can still be
placed separately.

The result is one body. Its material is the placement's `Material`, or the middle clip's or asset's
default, in that order. The middle asset supplies default colors; per-cell colors on each piece are
preserved. End assets' defaults do not apply. Each component's empty and material placeholder
characters retain their meaning; they must not be the same character. The selected component clips
must be static and have no light masks, effect settings or section layouts. Component assets cannot
have poses, pose sounds or capabilities. A non-animated multi-frame clip uses its `DefaultFrame`.
Component assembly supports `StaticObject`, `DynamicObject`, `KinematicObject`, `BackgroundDecoration`
and `ForegroundDecoration`, without effect or two-state settings. Use separate placements when
pieces need different materials or behavior.

For dynamic bodies, including gravity, velocity and impact damage settings, see
[DynamicObject options](GameObjectOptions.md#5-dynamicobject).

`Kind` is mandatory for every placement; there is no default category or separate `Static` key.
For the available kinds, placement settings and examples, see
[game object options](GameObjectOptions.md#13-kind-summary).

A physics body, including the player, may set `CameraTarget = true` to have the camera follow it.
If no eligible placement sets it, the camera defaults to the player. If several do, the last one
loaded in top-to-bottom, left-to-right grid scan order wins:

```ini
[BouncingBall]
Asset = Ball
Clip = medium
Kind = DynamicObject
CameraTarget = true
```

For pickup types, motion, resource gear and effects, see
[collectable options](GameObjectOptions.md#10-collectable).

**Gates, keys and switches.** For placement and operation, including links, sounds, timers and
obstruction checks, see [two-state object options](GameObjectOptions.md#4-two-state-objects-gate-switch-device-flowzone-timedhazard).
Gate artwork and beam geometry have these additional rules:

A gate becomes passable the moment it opens and solid the moment it closes. A single timed one-shot
clip (`Mode = Once`) plays from its first frame toward its last when opening and backwards when
closing, holding at the endpoint. Its initial state selects the endpoint, and reversing
mid-animation continues from the current frame. The first frame supplies the closed collision shape.
In the two-clip form, a timed one-shot open clip plays in reverse on closing before returning to the
closed clip, whose default frame supplies the closed collision shape. For a single-clip gate, its
state determines movement direction regardless of the clip's `Reverse` setting. By default, frames
grow from the top-left (the shared door expands right and hatch expands down); `OpenDirection =
Left` or `Up` instead keeps the closed right edge or bottom edge fixed as the artwork expands. The
authored closed position remains stable throughout animation. A gate sprite may use `MaterialChar`
(§2.4) to take its glyph from the placement's material; literal artwork remains unchanged when
its material is overridden.

A gate may also cast a light beam without a separate device or sprite. `LightDirection` is the
beam's travel direction; the beam starts immediately beside the closed doorway and extends up to
`LightDepth` cells along that axis. Its starting cross-section is the closed doorway's height for
horizontal beams or width for vertical beams. Its brightness fades linearly with depth, while its
intensity follows the displayed gate animation frame when opening, closing or reversing. The fade
uses one constant-strength strip per world cell: at depth `d` (0 through `LightDepth - 1`), strength
is `LightStrength * OpeningProgress * (1 - d / LightDepth)`, where `OpeningProgress` is the
currently displayed opening fraction from 0 to 1. The last strip still contributes light; beyond it
there is none. Without a timed opening animation, light follows the open/closed state. When
`LightDirection` is supplied, both `LightDepth` (a positive integer) and `LightStrength` (a finite
percentage from 0 to 100) are required. Optional edge angles steer, widen or narrow the beam
independently:

- Horizontal beams (`Left`/`Right`): `LightAngleTop` and `LightAngleBottom`.
- Vertical beams (`Up`/`Down`): `LightAngleLeft` and `LightAngleRight`.

For example, a downward beam with `LightAngleLeft = 10` and `LightAngleRight = 10` spreads
symmetrically. It still requires `LightDirection`, `LightDepth` and `LightStrength`.

Each defaults to 0 (parallel); positive degrees point that edge outward and negative degrees point
inward. Edge names refer to world top/bottom/left/right, regardless of travel direction. For
example, `LightAngleTop = -15` and `LightAngleBottom = 15` slope both edges downward equally,
steering without changing the beam's height. `LightAngleTop = 15` with `LightAngleBottom = 0`
spreads upward while keeping the lower edge level. Angles must be finite and strictly between -90
and 90 degrees. They assume cells twice as tall as wide: a 45-degree edge shifts one row per two
columns for horizontal beams, or two columns per row for vertical beams. The first strip matches the
closed opening; subsequent strips shift, widen or narrow. Only cells overlapping these strips
receive light; partial edge coverage is resolved as described below. Wrong-axis keys are errors even
at 0. Narrowing ends the beam when its edges meet; it never reappears beyond the tip. Spread changes
coverage, not the existing depth-based strength: there is no additional energy-conservation dimming.
No separate enclosing rectangle needs to be configured.

Like sprite masks, beam strips resolve onto whole world character cells by default: partially
covered edge cells receive proportionally weaker light. A gate placement can opt into
`VerticalSmoothing = true` with `LightDirection` configured, using the same upper/lower-half 75/25
filter and fade fringe described for sprite masks. It defaults to false and applies to any beam
direction. Opening intensity, depth and edge angles keep their existing meaning. Supplying depth,
strength or edge angles without `LightDirection` is an error. Only the four edge-angle keys listed
above are supported; whole-beam angle and spread keys are rejected. Omitting all beam
settings produces no beam. Gate beams admit daylight: they reduce darkness but add no glow and
cannot brighten beyond normal daylight on their own, even where beams overlap. Sprite lights can
still add glow in a daylight beam. Solid objects can block the beam and cast shadows, so consider
the surrounding layout when choosing its direction, depth and angles. `DimLight` does not affect
gate beams; use `LightStrength` to adjust their brightness.

See [two-state object options](GameObjectOptions.md#4-two-state-objects-gate-switch-device-flowzone-timedhazard)
for the placement keys, timer behavior and its interaction with switches and gates.

**Medium.** A placement marked `Medium = true` can represent water or another ambient medium.
It must also be passable, immovable for collision purposes, and neither climbable nor hangable.
The material determines its properties; `Air`, for example, can represent a wind tunnel.

A `FlowZone` moves a medium, such as a river or wind tunnel. Its effect depends on the medium's
viscosity. Avoid overlapping flow zones; this design rule is not enforced by the loader. See the
[flow-zone options](GameObjectOptions.md#47-flowzone-fixed-direction) for settings and examples.

**Sub-worlds, portals and named player entries.** A world can have extra *sub-worlds* (a cellar, a
cave...) numbered `1`, `2`... (`0` is the main world). A sub-world is only an object grid and its
definitions, in the main world's folder: `{World}/{n}/{World}_{n}_objects.txt` and
`{World}_{n}_objects.ini`. Settings, palette, materials, sounds and sprites come from the main
world; a sub-world has no art layers. Its object sections are its own (so it needs its own `Player`
section and so on).

A *portal* (`Kind = Portal`) sends the player to the main world or another numbered sub-world in
the same world folder. It is passable, stays in place and can be used again: it fires when the
player starts overlapping it, and not again until they have left it. Any asset can be its visuals
(a hatch, a door).

| Key           | Meaning |
|---------------|---------|
| `TargetWorld` | Required on a portal. The world to go to: `0` is the main world, `1`+ a sub-world. |
| `TargetEntry` | Optional. The `Entry` name in the target world to appear at. When absent, the player appears at the target world's unnamed player placement. |
| `Entry`       | Only on a `Kind = Player` placement: gives it a name, making it an invisible arrival spot instead of the player. |

A world receiving a player through a portal must have one *unnamed* player placement (where the
player starts); any number of named ones can be added, with unique names. Playerless worlds cannot
receive a player through a portal. A world's state (opened gates, collected items) is kept while the
game is played, so coming back finds it as it was left. Score, lives, health, rings and keys go
along. `TargetWorld`, `TargetEntry` and `Entry` on any other kind are rejected.

```ini
[FloorPortal]
Asset = Portal
Clip = horizontal
Kind = Portal
Span = 6
TargetWorld = 1
TargetEntry = FromMain

[PlayerFromCellar]
Asset = Player
Clip = walk_idle
Kind = Player
Entry = FromCellar
```

**Sound keys on object placements.** These optional keys name sounds in `SoundLibrary.ini` (§4.5)
and describe events on the object itself:

| Key | Event |
|-----|-------|
| `CollectSound` | A typed collectable is contacted or a throwable is picked up. An untyped collectable has no pickup effect or pickup sound. A key can play this sound even when it cannot be picked up; containers and supplies check their pickup conditions first. |
| `UseSound` | A key is used on a gate, a healing container heals the player, a portable light toggles on or off, a throwable is thrown, or thrust equipment starts firing. |
| `DropSound` | A container is successfully dropped with Action2; blocked drops and automatic depletion drops are silent. |
| `HitSound` | A dynamic object or throwable physically impacts a surface, object or world edge, at or above 1 cell/second closing speed. |
| `OperateSound` | A switch is operated, or a linked gate, device, flow zone or kinematic object is operated by a switch; a gate also plays it when operated by a key. Timers are silent. |
| `HurtSound` | The player or a killable hazard takes damage and survives. |
| `KillSound` | The player loses a life or a killable hazard is defeated. |
| `ExtraLifeSound` | The player earns an extra life from rings, alongside the ring's pickup sound. |
| `PortalEnteredSound`, `PortalArrivedSound` | The player enters or arrives through a portal. |

Player damage sounds apply to both hazard hits and hard landings. An already-dead player makes no
further damage sounds. Use `HurtSound` and `KillSound` on the player placement for hazard hits and
hard landings. Throwable placements use `HitSound`, `CollectSound`, and `UseSound`. `Sound`,
`PickupSound`, and `TurnSound` are not valid placement keys. Sound keys on kinds that cannot play
them are rejected. Missing sound names are silent.

```ini
[Player]
Kind = Player
Asset = Player
Clip = walk_idle
HurtSound = PlayerHurt
KillSound = PlayerKill

[Creature]
Kind = DynamicHazard
Asset = Creature
HurtSound = HazardHurt
KillSound = HazardKill

[Ring]
Kind = Collectable
Asset = Ring
Type = Ring
CollectSound = RingPickup
```

For hazard health, damage and recovery, see [hazard options](GameObjectOptions.md#7-hazards).
For throwable tuning and pickup behavior, see [throwable options](GameObjectOptions.md#6-throwableobject).

For player movement, fall damage, recovery and stomp settings, see
[player options](GameObjectOptions.md#21-the-player). For practical advice on placing starts and
checkpoints, see [world design tips](WorldDesignTips.md#start-safely-and-use-checkpoints).

**Player effects.** The player placement can name effect clips on its sprite for specific situations:
`HurtEffectClip` plays after a non-fatal hazard hit or damaging hard landing; a fatal hit shows only
`DiedEffectClip`. `CheckpointReachedEffectClip` plays when the player reaches a `Checkpoint`,
`WorldEndReachedEffectClip` plays when the player reaches a `WorldEnd`, `DiedEffectClip` plays when
the player loses a life, `HealedEffectClip` plays when a healing container restores the player's
health, `ExtraLifeEffectClip` plays when rings earn an extra life, and `PortalEnteredEffectClip`
plays when the player steps into a `Portal`, with `PortalEnteredSound` naming a sound played then.
A configured entry clip causes a 0.6-second wait before loading; without one there is no entry wait,
even if a sound is configured. `PortalArrivedEffectClip` plays on arrival and likewise freezes play
for 0.6 seconds when configured; `PortalArrivedSound` can play with or without the clip. Death and
world completion use a 2-second transition. These waits are fixed, not determined by the effect or
sound duration. Use a reverse of the entry clip for a matching arrival effect. All clips and sounds
are optional.

Ordinary object placements may override their spawned body's material and/or color away from what
its sprite asset would otherwise resolve to on its own (its `DefaultMaterial`, and
`DefaultForegroundColor`/`DefaultBackgroundColor`/per-cell color layers — see §2.3-§2.4). The
player accepts material overrides but not placement foreground/background color overrides.
Lighting areas and named player entries are not ordinary sprite placements. These overrides let
one sprite asset be placed multiple times with different physical/visual
identities, without authoring a separate near-duplicate asset per variant:

```ini
[BallRubberOnConcrete]
Asset = Ball
Clip = medium
Kind = DynamicObject
Material = Rubber
ForegroundColor = N

[BallPlasticOnConcrete]
Asset = Ball
Clip = medium
Kind = DynamicObject
Material = Plastic
ForegroundColor = Y
```

- **`Material`** — the material name (see `Global/MaterialLibrary.ini`) this section's
  Density/Friction/Restitution resolve from, in place of the spawned body's own resolved
  `MaterialName`. `Friction`/`Restitution`/ `Density` below are each separate, independently
  overridable keys rather than being tied to `Material`.
- **`Friction`** — overrides this section's resolved material's `Friction` outright, independent of
  `Material`/`Restitution`/`Density` (e.g. an icy patch of an otherwise-ordinary metal platform,
  without needing a dedicated near-duplicate material just for that one type).
- **`Restitution`** — likewise overrides the resolved material's bounciness outright, independent of
  `Material`/`Friction`/`Density`.
- **`Density`** — likewise overrides the resolved material's density outright, independent of
  `Material`/`Friction`/`Restitution` (e.g. a body whose effective density differs from its shared
  material's for just this one type, or changes per-instance/at runtime — think water that's been
  heated). Feeds into this body's mass (`Density * width * height` of the occupied collision bounds
  at spawn, a simple 2D-volume proxy that stays the same when the body changes pose) the same way the material's own
  density normally would. There is no separate `Mass` override key — a
  creature whose real-world mass shouldn't just fall out of its footprint size (e.g. a small
  creature much lighter than a human despite a similar bounding box) should instead be given its own
  dedicated, appropriately-calibrated material (see `Global/MaterialLibrary.ini`) rather than an ad
  hoc per-placement mass value.

- **`ForegroundColor`**/**`BackgroundColor`** — a single-character color code (see
  `Global/ColorPalette.ini`), resolved in this precedence order after the cell's own per-cell code:
  per-cell layer file > this section's override > the
  sprite asset's own `[Colors]` default > this object's resolved material's own
  `ForegroundColor`/`BackgroundColor` (see §4.3) > the world's own `[Colors]` default (§3, above) >
  the interface color (§4.2; foreground only). Absent at any tier means that tier has no color of
  its own and the chain continues unchanged.

A placement's `BackgroundColor` may also be the word `WorldBackdrop` instead of a code: it then uses
the world's own `[Colors] WorldBackdrop`, without repeating the backdrop's code in every placement.
The cell looks empty but still covers whatever moves behind it (e.g. to mask busy art or hide
something behind a half-block character); use `None` (below) to show what's behind instead. It is a
load error if the world sets no `WorldBackdrop`. (`null` is not a keyword: it is read as the code
`n`, which is not in the palette, so that tier is simply skipped.)

A `BackgroundColor` (placement, sprite `DefaultBackgroundColor`, or material) may also be the word
`None`: no background fill for this tier and every tier below it, so the cell is truly see-through.
Unlike `WorldBackdrop`, it does not paint over objects behind it. A per-cell `_backgroundcolors.txt`
code still wins over it. `None` is not accepted for foreground colors or for the world's own
`DefaultBackgroundColor`.

For passability, climbing, hanging and moving-surface settings, see
[interaction flags and conveyors](GameObjectOptions.md#14-interaction-flags-all-kinds-except-player).


### 3.5 Lighting areas

Place a code in the world's `_objects.txt` grid and map it in `[ObjectCodes]` to an ordinary object
section containing:

```ini
[RoomLighting]
Kind = LightingArea
Width = 24
Height = 8
Lighting = 80
InitialState = On
; Link = RoomLighting
```

`Width` and `Height` are required positive whole cell counts, measured right/down from the placement
anchor. `Lighting` is a required finite percentage from -100 to 100: positive values darken toward
black, negative values brighten toward white, and zero leaves the scene unchanged. No percent sign
is used. Lighting areas have no artwork, material, physics or collision; they accept only the keys
shown above. `InitialState` defaults to `On`. An optional `Link` uses the existing switch wiring:
the switch's state controls whether the area contributes, and overrides its initial state at load.
On means the signed contribution is active, not necessarily that a room is illuminated.

Where areas overlap, the strongest positive value and strongest negative value are combined into an
area adjustment `A`; overlapping darkness does not stack. Sprite and gate-beam strengths add, then
saturate at 100%, giving normalized darkness-removal strength `S` from 0 to 1. Emitted sprite
strengths also sum and saturate independently, giving glow strength `E`. The signed white-light
adjustment is `min(A, 0) + max(A, 0) * (1 - S) - 50 * E`, limited to -100 through 100. Colored
emission tints the glow; its chromatic component also remains visible where darkness cancels glow.
Gate daylight removes darkness without glow: 80% darkness with 50% gate daylight leaves 40%
darkness; full gate daylight removes it entirely. Gates have no effect in existing daylight, even
when their beams overlap. White sprite emission proportionally removes darkness and adds glow
independently of the ambient level: 80% darkness with 50% emitted light gives 15% darkness; full
emitted light gives 50% white brightening both there and in daylight. At a full-strength mask cell,
`DimLight = 50` yields 25% white brightening in daylight and halves local darkness before adding
that glow. Weaker mask cells contribute proportionally less; multiple sources still combine before
saturation. Negative areas retain their authored brightening, with only emitted sprite glow added on
top. Switching a source off removes only its light, not the area's darkness. To illuminate a whole
dark room with a switch, a linked negative area can compensate a permanent positive area of the same
size.

Lighting is drawn over the whole world, including foreground decoration, but below the HUD, gear
ring and messages. The lighting canvas exists only in memory; there is no world `_light.txt` or
`_darkness.txt` file.

### 3.6 Decorations and draw order

Decorations are visual-only placements drawn behind or in front of the other objects. For their
settings and examples, see [decoration options](GameObjectOptions.md#12-backgrounddecoration-and-foregrounddecoration).

Every object is drawn in an order decided by its `Kind`, from back to front:

1. the world parallax layer;
2. the world background layer;
3. `BackgroundDecoration`;
4. static things: `StaticObject`, `StaticHazard`, `Gate`, `Switch`, `Device`, `FlowZone`,
   `TimedHazard`, `Collectable` (also once dropped), `Portal`, and the marker a reached checkpoint
   or world end leaves behind;
5. `KinematicObject` and `KinematicHazard`;
6. `DynamicObject` and `DynamicHazard`;
7. `ThrowableObject`, lying or flying;
8. the player, with carried gear just behind or in front of it;
9. effects, such as a pickup or hurt effect;
10. `ForegroundDecoration`;
11. the world foreground layer.

Within the same rank, bodies draw in their current list order. Initially, later grid placements draw
in front of earlier ones; runtime additions or a removed and dropped item can change that ordering.
Changing motion does not change an object's rank, so a dropped item or defeated hazard stays in the
same rank as before.

## 4. Global files

### 4.1 `Global/ColorPalette.ini`

Defines the shared color palette referenced by every `_foregroundcolors.txt`/
`_backgroundcolors.txt` file across all sprites and worlds, and by every
`DefaultForegroundColor`/`DefaultBackgroundColor`/`ForegroundColor`/`BackgroundColor` key elsewhere
in the format. Its `[Colors]` section maps single-character codes to colors. The shipped palette
uses the 36 codes `0`-`9` and `A`-`Z`; keep the same case when using or overriding a code. For example:

```ini
[Colors]
0 = #000000 ; Absolute Black
3 = #FFFFFF ; Pure White
L = #992200 ; Fiery Crimson / Magma Base
```

A world's own `ColorPalette.ini` (if present) is merged over this file per the Global/World fallback
rule in §1.1. Redefining a code changes its appearance throughout that world, including in material
colors that use the code. Review those materials and provide local material overrides if they need
to keep different colors.

### 4.2 `Global/InterfaceColors.ini`

Defines the colors of the game interface (menu, HUD, overlays and message boxes), separate from the
world/sprite palette in §4.1. Values are `#RRGGBB` hex colors. Global only (no world-local
override). Anything missing (or the whole file) falls back to green (#00ff00) on black (#000000).

```ini
[Defaults]
Foreground = Green   ; name of the color section used for the whole interface
Background = #000000

[Green]
GreenDark = #008f00
GreenNormal = #00ff00
GreenLight = #9dff9d
```

- `[Defaults] Foreground` - names one of the color sections. Its Dark, Normal and Light tints color
  the entire interface (menu, logo, arrows, control keys, HUD, loading bar), so switching it (e.g.
  to `Blue`) recolors everything at once. Its Normal tint is also the last-resort color of any world
  character with no color of its own. Defaults to `Green`. On world selection, Page Up/Down cycle
  sections containing at least one matching tint in file order. The selected section is saved in
  browser local storage when available. If the saved choice is unavailable, the configured foreground
  is used; if that section is missing or has no matching tints, it remains the first fallback choice.
- `[Defaults] Background` - the canvas color wherever nothing else is drawn, unless the world sets a
  `WorldBackdrop`. The world's `InterfaceBackdrop` controls translucent black panels behind in-world
  interface items (§3).
- `[Green]`, `[Amber]`, `[Red]`, `[Blue]`, `[White]` - each holds `<Name>Dark`, `<Name>Normal` and
  `<Name>Light`. Green colors the World Complete box, Amber the exit confirmation box, Red the Game
  Over box and Blue the Time's Up box.

Each message box opens with a shrinking ripple drawn in its light tint at the front and its dark
tint trailing, then the box keeps glowing through its dark, normal and light tints while the message
stays in its normal tint. The optional interface backdrop appears only behind the final box, not the
ripple.

### 4.3 `Global/MaterialLibrary.ini`

Defines the shared material library, referenced by `DefaultMaterial` in any `settings.ini` and by a
placement's `Material` key. A material name that is not defined here (globally or in the world's own
`MaterialLibrary.ini`) is a world load error naming the offending placement, so typos are caught
immediately.

The shared library includes media such as air and water, building materials and materials for
objects and creatures. A sprite using literal artwork needs no material `Character`; a sprite with
`MaterialChar` does. Material colors provide fallbacks where artwork and placement colors do not.
A placement can choose a different material or override individual physical properties. For example,
these are two illustrative definitions, not the shipped material settings:

```ini
[FirmMaterial]
Density = 2.5
Friction = 0.4
Restitution = 0.5
Hardness = 9
ForegroundColor = J
BackgroundColor = I
Character = #

[ExampleMedium]
Density = 1.0
Friction = 0.05
Restitution = 0.0
Viscosity = 0.15
ForegroundColor = I
BackgroundColor = H
Character = ~
```

If a material section omits density, friction, restitution or viscosity, the omitted value defaults
to zero. A sprite with no material name uses an inert default material; a named but undefined
material instead causes a load error.

Fields:
- **Density** — relative mass per world-cell "volume"; drives mass and buoyancy.
- **Friction** — grip coefficient; `0` = frictionless, `1` = very grippy (values above `1` are
  allowed for extra-grippy surfaces). Two touching materials use the square root of their two values
  multiplied together.
- **Restitution** — bounciness; `0` = no bounce, `1` = perfectly elastic. The combined restitution
  determines the relative separating speed as a fraction of the approach speed along the contact
  normal; very gentle impacts never bounce. Values above `1` can add energy to a bounce, depending
  on both materials.
- **Hardness** (optional, defaults to `1`) — impact stiffness on a smooth `1` = medium (rubber, a
  creature's body), `10` = very hard (stone, steel). When two materials collide, the softer one's
  Restitution counts more (each side weighted by `1 / Hardness`), so a rubber ball bounces well on
  concrete and a little less on wood. A placement may override it with its own `Hardness` key.
- **Viscosity** (optional, defaults to `0`) — quadratic-drag coefficient applied continuously to
  eligible bodies immersed in this material as their ambient medium; `0` = no resistance, higher
  values resist motion more strongly, and much more strongly the faster a body moves through it. This
  simplified model scales force with velocity squared. The resulting force is also scaled by the
  immersed body's current occupied collision-bounds height for horizontal drag and width for
  vertical drag (the 2D analog of cross-sectional area), so a bigger body of a given
  `Viscosity` medium feels proportionally more drag than a smaller one, not just more buoyancy from
  its larger volume. Distinct from `Friction`, which only acts while in solid contact.
- **ForegroundColor**/**BackgroundColor** (optional) — a single-character color code (see §4.1),
  this material's own fallback tier in the render color-resolution chain (see the
  `ForegroundColor`/`BackgroundColor` object placement fields in §3, above, for the full precedence
  order). Lets a sprite that has no `[Colors]` default of its own still render in a color
  appropriate to its physical material (e.g. any un-styled `Steel`-backed object rendering in a
  metallic gray) without every such sprite needing to repeat the same color pairing individually.
  `BackgroundColor = None` means explicitly no background fill (see §3), also overriding the world's
  default background color.
- **Character** (optional) — a default glyph representing this material, used as the glyph for a
  materials-only world object (one naming this `Material` but no `Asset` — see §3, "Materials-only
  objects"), and for the placeholder cells of a sprite that declares `[Layout] MaterialChar` (§2.4).
  Has no other effect on an `Asset`-based placement, whose glyphs otherwise come from its own
  sprite's `_characters.txt`. A materials-only placement may also override it per-instance via its
  own `Character` key.

### 4.4 `Global/Settings.ini`

This file configures rendering, input, gear and other game-wide settings. `[Physics] Gravity` gives
the default gravity in cells per second squared for a world that sets none. World and sprite loaders
read `EmptyChar` from their own settings and default to a space when it is absent; the `[Layout]`
entry in this global file is not used as their fallback. The `[Sound]` section is described in §4.5.

The `[Render]` section configures game (see `game-interop.js`'s `initialize`):

```ini
[Render]
FontFamily = "WebPlusIbmVga8x16", monospace
ViewportColumns = 80
ViewportRows = 25
FontWidthPixels = 16
FontHeightPixels = 32
```

- **`FontFamily`** — the CSS font family used to render the ASCII grid. Must already be available to
  the browser (e.g. via an `@font-face` declaration in app.css/standalone.css, or an installed
  system font) — naming a font here does not itself load any new font asset. Any character the font
  lacks is silently drawn from a fallback font instead (different weight and proportions, and it
  varies per machine), so sprites and worlds should only use glyphs the bundled font actually
  contains.
- **`FontWidthPixels`/`FontHeightPixels`** — mandatory; the final on-screen cell size in pixels.
  The height also sets the Canvas font size; the width sets the cell and glyph-cache width, not an
  independent horizontal font scale. A cell narrower than the rendered glyph can clip it; a wider
  one leaves extra space. The bundled font is natively 8x16, so 16/32 gives a 2x look. There is no
  separate scale key or automatic measurement. `GameLoop.StartAsync` throws if either key is missing.
- **`ViewportColumns`/`ViewportRows`** — the size of the viewport, in whole character columns/rows.
  The canvas element's actual pixel size is always `columns * cellWidthPixels` by `rows *
  cellHeightPixels` — never a fixed pixel constant — so it adapts automatically to whichever font
  size is configured.

The optional `[Camera]` section sets when the view starts scrolling:

```ini
[Camera]
HorizontalEdgeMargin = 12
VerticalEdgeMargin = 6
```

- **`HorizontalEdgeMargin`/`VerticalEdgeMargin`** — how close, in cells, the followed body (normally
  the player) may get to the left/right or top/bottom edge of the view before the view scrolls
  along; larger values scroll earlier. Defaults are `12` and `6`. Each must be a number of at least
  `0` and less than half of `ViewportColumns`/`ViewportRows`, otherwise the game does not start.
  Leave room between the two vertical margins for the player's height, or the view keeps shifting.

The optional `[TimeOfDay]` section sets the local hours at which each part of the day starts, used
to pick a world's parallax version (§3):

```ini
[TimeOfDay]
DawnStart = 6
DayStart = 8
DuskStart = 18
NightStart = 20
```

- Each is a whole hour from `0` to `23`, on the player's own clock. Omitted keys use the defaults
  shown; the resulting hours must be in strictly ascending order. Night lasts past midnight until
  dawn. With only day and night versions, the switch to day is halfway through dawn and the switch
  to night halfway through dusk, rounded down to the whole hour (`7` and `19` with the defaults).
  The version is chosen when the main world loads and remains selected for that run, including
  after returning from a sub-world, unless the player cycles variants with the temporary uppercase
  `P` preview shortcut. Any other key, or an invalid hour, stops a world with a parallax strip from
  loading.

The required `[KeyBindingsPresets]` section lists control presets in selection order; the first is
the default. Each identifier names a `[KeyBindings.<identifier>]` section, while its value is the
preset's name. The identifier also identifies saved selections, so keep it stable when renaming or
reordering presets. Add an entry and matching section for another preset. Each function has a display
label followed by a browser `KeyboardEvent.code` for the physical key, separated by a comma:

```ini
[KeyBindingsPresets]
Example = Example

[KeyBindings.Example]
MoveLeft = A, KeyA
MoveRight = D, KeyD
MoveUp = W, KeyW
MoveDown = S, KeyS
Jump = Spacebar, Space
Action1 = J, KeyJ
Action2 = K, KeyK
GearWheel = Tab, Tab
```

All eight bindings are required. The label is displayed exactly as authored; use characters
available in the game font, including arrow glyphs such as `↑`. Movement labels appear in their
section order, without separators if all are single characters, or separated by spaces otherwise.
Labels cannot be empty or contain commas, braces, control characters, or supplementary Unicode
characters, and the complete control line must fit `ViewportColumns`. Key codes are case-sensitive
physical key identifiers, not characters typed; for example, `KeyA` refers to a key position even on
a keyboard layout that labels it differently. Common letter, digit, arrow, function, modifier,
punctuation, navigation and numpad codes are supported. Browser and operating-system shortcuts may
intercept some keys.

WASD and the arrows always move, Space always jumps, and Tab is always a gear-ring key, in addition
to the selected preset's bindings. The ring is available only with a visible HUD, a player and at
least one gear slot. Action1 operates switches and key gates, uses healing gear, toggles portable
lights, throws selected gear, and activates held thrust equipment. Action2 drops a selected resource
item, whether refillable or not. Each effective key must belong to only one gameplay function;
Escape is reserved for cancel/exit. Q is available for a preset to use. Enter always confirms menus,
even if a preset assigns it to a movement direction or the gear wheel; use the other movement keys
for menu navigation in that case. Page Up/Down select interface colors on world selection regardless
of their preset bindings, but retain those bindings during gameplay and in other menus. While the
gear ring is open, number-row and numpad keys select slots directly and take priority over
simultaneous movement keys; avoid assigning them to gear-wheel navigation if both functions are
needed there. Uppercase `F` and `O` remain unreserved development shortcuts that toggle the FPS and
object-count overlays; uppercase `P` likewise cycles the loaded parallax variants during play.
Lowercase presses only perform their assigned function, while an uppercase press does both. Invalid
presets fail loading with an error identifying the setting.

The `[Gear]` section lists the kinds of gear the player can carry, one per line as `Name =
SpriteAsset`. The value names the sprite asset, including any group folder, just like an `Asset` key
in a world object definition. Gear always uses that asset's **`icon`** clip, shown in both the HUD
gear box and gear ring. It must be **one or two lines tall and one to three characters wide**. Its
size is independent of the world sprite: author a separate, simplified drawing of a larger object
without changing its world clip. The icon is not automatically scaled; its authored cells are
centered horizontally and aligned to the bottom of the two-row icon area. A one-line icon sits on
the center row. A two-line icon uses the top border row and center row, leaving the counter row
clear; use glyphs with marks low in the character cell for that upper row so they read naturally
over the border. In the gear ring, its upper row likewise shares the slot's top border. Use the
normal clip filenames: `{AssetName}_icon_characters.txt`, `{AssetName}_icon_foregroundcolors.txt`
and `{AssetName}_icon_backgroundcolors.txt`. The icon holds the clip's `DefaultFrame`; it does not
animate. The usual sprite folder override and `[ClipFolders]` rules apply: a world-local override of
a gear sprite must also supply its `icon` clip, with no per-clip fallback to the global folder.
Sprite, material and world default colors do not affect icon colors.

For these monochrome icon clips, foreground and background color layers may contain only the
sprite's `EmptyChar` or `^`. `^` means the default interface foreground color (the active interface
color's normal tint) in either layer; an empty foreground cell uses the interface background color,
while an empty background cell leaves the gear box or ring backdrop unchanged. Commenting a line out
removes that slot. A `ThrowableObject` and a container each name their slot with `Gear`; keys use
`Key`. Items cannot be picked up into a slot that is not listed. The first slot is selected at the
start of a game. For using and dropping gear, see the [player guide](PlayerGuide.md#gear-and-pickups)
and [resource gear options](GameObjectOptions.md#108-resource-gear-and-supplies).

```ini
[Gear]
GearA = SpriteA
GearB = Group/SpriteB
```

A wearable item's sprite settings may define the following equipment rules:

```ini
[Equipment]
AllowedMovement = Walk, Climb
InactiveClip = inactive
ActiveClip = firing
DrawInFront = Climb, Shimmy
PlayerArtwork = airpack
```

`AllowedMovement` is required in a nonempty `[Equipment]` section. It is a comma-separated
allow-list of `Walk`, `Crawl`, `Jump`, `Climb`, `Hang`, `Clamber` and `Swim`; it must name at least
one movement, and every name must be recognized. Jump permits initiating ground, grip and wall jumps;
falling remains possible even without it. Selecting a populated item in an incompatible movement is
refused with a sound; an empty selection imposes no restrictions. If an item is picked up while its
empty slot is selected in
an incompatible movement, it becomes equipped once the player returns to a compatible one. Optional
`PlayerArtwork` selects an artwork family using letters, digits or underscores. The family name is
normalized to lowercase for clip names. Its player-art folder uses the equipment sprite's final
asset-name segment, preserving casing: for example, `Equipment/AirPack` with `PlayerArtwork = airpack`
uses the playable-character asset's `AirPack` folder. Files use the character asset's stem and the
clip pattern `{family}_{movement}_{facing}`:
`Hero/AirPack/Hero_airpack_jump_left_characters.txt`. Shimmy uses `{family}_climb_shimmy_{facing}`.
No player pose aliases or normal folder mappings are needed. An explicit player `[ClipFolders]` rule
can override this folder. Conflicting equipment folder names for the same family are a load error.

Author only the movement/facing pairs that differ. For example, `airpack_walk_idle` changes the idle
artwork while absent `airpack_walk_left/right` continue to show the normal walking clips. A missing
override falls back to the normal artwork at the same facing, never to the equipment family's idle
artwork. `Jump` remains the airborne pose even when jumping is forbidden. The pose name stays
canonical, so `[Sounds] Walk` continues to supply its movement sound without duplicate sound keys.

Character files activate player artwork overrides. The movement families are `Walk`, `Crawl`,
`Jump`, `Climb`, `Shimmy`, `Hang`, `Clamber`, and `Swim`, with the `Idle`, `Left`, `Right`, `Up`,
and `Down` facings. A malformed override is a load error rather than a fallback. Normal artwork
remains required. Custom clips use the player sprite's `[Animation]` defaults unless
`[Animation.{family}_{movement}_{facing}]` overrides them; reusing a normal clip preserves that
clip's own settings. The gear's animation and lighting settings still govern its own world/carried
clips, independently of player artwork.

For custom authored exceptions, `[Equipment.Poses]` maps normal poses to explicitly declared
player poses and takes precedence over `PlayerArtwork` for a mapped pose. Those aliases must exist
in the player's explicit `[Poses]`, and their clips must exist; movement sounds for them are keyed
by the replacement pose.

`InactiveClip` is required and names the inactive state; `ActiveClip` optionally names the active
state. For each state, equipment art uses the `_carried_left`, `_carried_right`, and
`_carried_idle` clip variants. Thus `ActiveClip = firing` selects `firing_carried_left` for left-facing
art. If
`ActiveClip` is omitted, the inactive family is used while active too. For an empty resource, the
state defaults to `[Resource] EmptyClip`; optional `EmptyCarriedClip` overrides that state name and
requires a resource with `EmptyClip`. Empty takes precedence over active. For example, `EmptyClip =
empty` selects `empty_carried_left`. Use `off` and `on` for a light, or `inactive` and `active` for
general equipment; a more descriptive state such as `firing` is also allowed. All required direction
variants are loaded and missing clips fail loading. `CarriedClip` is not an equipment setting;
use `InactiveClip` with `ActiveClip` or a resource's `EmptyClip` for named states. The item's position
is the player's top-left corner; author blank cells in the clip layers to place its visible art within
the player's character grid instead of supplying numeric offsets. Padding is visual only and does not
add collision shape.
`DrawInFront` optionally lists player poses that draw the item over the player; otherwise it is
drawn behind. This is useful for poses where the player faces away from the viewer. Left and right
variants are selected from the resolved facing; idle or vertical facing uses `_idle`. Thrust
equipment with airborne player-art overrides faces left or right by the direction pressed, keeps
that facing while the player is still drifting sideways after the key is released (as swimming
does), and uses its `_idle` equipment clip once the sideways speed has died away. While thrusting
with no direction held the player brakes its sideways drift, so this happens within a moment. The
held item is the real item and never adds collision geometry while carried.

#### Gear artwork: placed, dropped and carried

**World clips** are the artwork used when an item is placed in the world or dropped. **Carried
clips**, containing `_carried_` in their names, are used while the player holds it. These are
separate artwork families: dropping does not reuse the carried clip's padding.

The current state chooses a base world clip:

| Item state | Base world clip comes from | Typical name |
|---|---|---|
| Unlit or inactive | Placement's `Clip` | `off` |
| Light switched on | Sprite's `[Capability.Light] WorldOnClip` | `on` |
| Resource depleted | Sprite's `[Resource] EmptyClip` | `empty` |

Base clips are required, direction-independent fallbacks. Add optional `_idle`, `_left` and `_right`
variants when a facing needs different artwork or a different light mask. `Idle` means facing the
viewer, not left or right. For example:

| Authored clips | Idle uses | Left uses | Right uses |
|---|---|---|---|
| `lit` only | `lit` | `lit` | `lit` |
| `lit`, `lit_idle`, `lit_left`, `lit_right` | `lit_idle` | `lit_left` | `lit_right` |
| `lit`, `lit_right` | `lit` | `lit` | `lit_right` |

Apply the same naming rule independently to unlit and empty artwork. An item that looks and lights
the same in every direction needs only its base clips; do not duplicate them into facing variants.
If idle looks different from sideways, author an explicit `_idle` variant. Left and right may use
identical glyphs but different beam masks.

A variant is available when its `_characters.txt` file exists. It uses the normal optional colour
layers, animation settings and light settings; a malformed variant is a load error, not a fallback.
Facing variants are discovered for requested world clips, `WorldOnClip` and `EmptyClip`. Carried
clip families remain separate and required as described above.

**Padding affects drop alignment.** A dropped item's full world artwork rectangle is centered
horizontally on the player, including blank columns, and aligned near the player's feet. The position
is clamped to world bounds. Use compact world artwork so the visible item is centered too. For
example, a one-column glyph followed by two blank columns will appear left of center when dropped.
Keep the padding needed to align held gear with the player's hands in the
carried clips. Keep blank rows or columns in world artwork only when intentional, such as a blank
flame row above an unlit handle. Light masks have independent dimensions and offsets: when moving a
glyph within its artwork, realign its mask; removing unused trailing columns alone does not move the
glyph or its light origin.

Dropped equipment keeps the player's facing at release; idle and vertical facing select the idle
variant, or the base fallback. The retained facing also selects unlit and empty artwork when the
dropped item's state changes. Facing selects appearance and lighting, not a leftward or rightward
throw: the drop remains centered and inherits the player's movement.

A gear collectable placement may set `Facing = Idle`, `Left` or `Right` (default Idle), using the
same selection rules. A light-capable collectable may additionally set `InitialState = On` or `Off`
(default Off). On actually switches the light on and consumes its resource while the world runs;
choosing a lit artwork clip alone does not switch the capability on. Invalid values or settings on
unsupported placements are load errors.

Items can define a per-item resource independently of equipment. Each pickup starts with its own
full capacity, which travels with the item between areas of the same world during a run:

```ini
[Resource]
Capacity = 100
Display = Percent
ResourceType = Fuel
EmptyClip = empty
```

`Capacity` is a positive finite number in units appropriate to the item. `Display` controls the
selected item's gear-box label: `Count` (the default) shows the number of items, `Percent` shows the
remaining percentage of this item, and `Amount` shows its remaining resource to two decimal places.
The gear ring shows the item count, followed by the same percentage or amount in parentheses when an
item is held. `Count` shows no additional resource value; an empty slot shows `x0`. `ResourceType`
identifies a refillable resource such as Fuel or Ammo and matches a supply's `ResourceType`; it
requires `EmptyClip`. Omit it for a non-refillable item, automatically dropped when depleted by use.
For example, a non-refillable item can use:

```ini
[Resource]
Capacity = 1
Display = Percent
EmptyClip = empty
```

Resource gear requires `EmptyClip`, a world clip on the same sprite. Resource settings are
independent of `[Equipment]`: the latter makes a compatible selected item visible as worn gear.
Empty equipped items use the facing-specific family based on `EmptyCarriedClip`, or on `EmptyClip`
when the override is omitted, as described above.

The `[Capability.*]` sections specify how a container is used. Place common settings such as
`[Resource]` before optional equipment and capability-specific sections for clarity; section order
has no effect on loading. A healing item instead declares:

```ini
[Capability.Healing]
HealthPerResource = 1
```

`[Capability.Healing]` requires `[Resource]`; `HealthPerResource` is a positive finite number giving
health restored per resource unit. Full player health is 1. Action1 consumes only enough to restore
missing health and does nothing at full health or when empty. Healing, thrust and light capabilities
cannot be combined on one sprite.

`[Capability.Thrust]` requires both `[Resource]` and `[Equipment]`; both `Acceleration` (cells per
second squared) and `ConsumptionPerSecond` (resource units per second of held thrust) must be
positive finite numbers. A refillable empty container remains carried and its movement restrictions
remain in effect; a non-refillable item is dropped when depleted. A partially fueled final physics
step applies proportional thrust. A collectable's optional `UseSound` plays once when thrust starts,
not continuously while held. Switch/gate operations take priority over thrust for that key press.
Supplies can refill an Ammo resource, but projectile firing is not implemented.

A toggleable portable light declares:

```ini
[Capability.Light]
WorldOnClip = lit
ConsumptionPerSecond = 1
```

This requires `[Resource]` with `EmptyClip` and `[Equipment]` with `ActiveClip`. `WorldOnClip` is
required and loaded automatically; `ConsumptionPerSecond` must be positive and finite. Put
`_light.txt` masks on the lit world clip and active carried direction variants. The placement's
`Clip` provides the unlit world artwork; it and the empty/carried-off clips should have no mask. The
usual facing padding and sprite-wide `[Light] OffsetX/Y` apply. A container starts full and its
light starts off unless its placement sets `InitialState = On`; capacity divided by consumption
gives seconds of light. Action1 toggles it once per press, after switch/gate interactions; holding
or releasing the key has no effect. Optional `UseSound` plays on
either successful toggle. Dropping preserves its lit state, resource and ongoing consumption.
Selecting different gear, picking it up into an unselected slot, or depletion extinguishes it.
Reselection and refill do not relight it. Only lit items in the active world's simulation consume
resource; gear-ring/menu pauses and frozen transitions do not. Dropped lights in cached inactive
worlds also pause. Empty items follow the normal retention/drop rules. Static fixtures sharing the
sprite do not consume resource.

### 4.5 `Global/SoundLibrary.ini`

Defines named synthesized sounds (no audio files). A world may override or add sounds with its own
`SoundLibrary.ini`, merged over the global one. Each section is one sound, named by its section
header, with these keys:

- **`Wave`** — `Square`, `Triangle`, `Sawtooth`, `Sine` or `Noise` (a filtered rustle/whoosh rather
  than a pitched tone).
- **`StartFreq`** / **`EndFreq`** — pitch in Hz at the start and end; the pitch slides between the
  two (a single slide - multi-note sounds are not supported). `EndFreq` is optional and defaults to
  `StartFreq`. For `Noise` it is the pitch of the filter sweeping through the rustle.
- **`Duration`** — length in seconds.
- **`Volume`** — 0 (silent) to 1 (full). Keep frequently repeated sounds very low.
- **`Attack`** (optional) — fade-in time in seconds.
- **`Vibrato`** (optional) — wobble rate in Hz, for a warbly arcade feel (or a watery texture on
  `Noise`).

Omitted or unreadable numeric values default to zero, except `EndFreq`, which defaults to
`StartFreq`. A sound with `Duration` or `Volume` at zero or below is silent; an omitted or
unrecognized `Wave` uses a square wave. An undefined sound is silent too: there is no hard-coded
fallback. A world inherits global definitions, so omitting a sound from its local library does not
silence an existing global sound. To silence an inherited sound in that world, override its
definition with `Volume = 0`.

Sounds are referenced by name from event-specific placement keys in `_objects.ini` (see "Sound keys
on object placements" in §3.4), and a sprite's `[Sounds]` section in its settings file, which maps a
pose name (`Walk`, `Crawl`, `Climb`, `Shimmy`, `Hang`, `Clamber`, `Swim`) to a sound played on each
animation frame step of a moving clip. `Jump` plays once on an upward take-off or wall push-off, not
on airborne animation steps; `Land` plays when the airborne player lands. The standard player uses
`Grab` for climbing and hanging, and the quieter `SoftGrab` for Clamber. A damaging landing
additionally plays the player's placement `HurtSound` or `KillSound`.

`Global/Settings.ini`'s `[Sound]` section has `Enabled` (true/false) and `MasterVolume` (0-1);
either key may be omitted (defaults: on, full volume).

### 4.6 `Global/Worlds.ini`

The explicit, authored manifest of worlds shown in that order on the world-selection screen (§3.2):

```ini
[Worlds]
Order = FirstWorld, SecondWorld, TestWorld
```

- **`Order`** — a comma-separated list of world identifiers (each one a `Worlds/{WorldName}/`
  folder), in the order shown left-to-right on the world-selection screen. Use `/` in a nested
  identifier, such as `WorldGroup/World1`. Within that folder, files keep the last folder name as
  their prefix, such as `World1_settings.ini`. Add an identifier here to make it selectable; removing
  it hides the world from selection without deleting its files.
- The list is the complete source of visible worlds. A nested folder that is not listed remains
  reachable only through an explicitly supported launch path, such as an Easter egg code.
