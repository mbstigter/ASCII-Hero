# ASCII Hero — Asset file format reference

This document is the authoritative reference for how sprites, worlds, colors, and materials are
authored as plain text files. Every file described here is meant to be readable and editable
directly in Notepad — no binary formats, no special tooling required.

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
		Worlds.ini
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
			Sprites/
				WorldHazard/         (optional, world-specific sprite - a hazard unique
									 to this world, for example)
						WorldHazard_settings.ini
						WorldHazard_idle_characters.txt
						...
```

- **`Global/`** holds everything shared across every world: the color palette, the material library,
  game-wide default settings, and every sprite that's reusable across multiple worlds (the player,
  common hazards, common platform/wall types, ...). This is the default place to put a new sprite
  unless it's genuinely one-world-only.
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

When resolving an asset (sprite, color code, or material code) for a world, that world's own
`Worlds/{WorldName}/` folder is checked **first**, and `Global/` is the fallback:

- **Sprites**: `Worlds/{WorldName}/Sprites/{AssetName}/` is checked before
  `Global/Sprites/{AssetName}/`. This lets a world override a global sprite (e.g. a world-specific
  reskinned platform) simply by placing a same-named folder locally. The presence of the
  world-local folder is the override. This resolution happens per asset name, not per world: a world that overrides one sprite still gets every other
  sprite from `Global/Sprites/` as normal.
- **Group folders**: related sprites may be grouped under a shared folder by including it in the
  asset name, e.g. `Asset = Group/Variant` reads `Sprites/Group/Variant/`. Each grouped sprite is a
  complete asset with its own settings, and its files keep the plain variant name as their prefix
  (`Variant_settings.ini`, `Variant_{clipName}_characters.txt`).
- **Colors/materials**: a world's own `ColorPalette.ini`/`MaterialLibrary.ini` (if present) is
  merged over `Global/ColorPalette.ini`/`Global/MaterialLibrary.ini` - entries with the same
  code/section name in the world file take precedence; entries only defined globally still apply
  unchanged. A world with no local `ColorPalette.ini`/`MaterialLibrary.ini` simply uses the global
  ones as-is.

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

Each sprite asset lives in its own folder and is made of per-clip layer files named
`{AssetName}_{clipName}_{characters|foregroundcolors|backgroundcolors|light}.txt` plus one
`{AssetName}_settings.ini` per asset folder.

- A placement that omits `Clip` requests `default`; use it for an asset's ordinary appearance.
- Animated assets have one set of layer files per clip (`walk_idle`, `walk_left`, ...).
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

The character and color layers for the same clip share identical dimensions (rows and columns).
Dimensions are never authored explicitly — they're inferred from the content of `_characters.txt`
(its longest line and line count). Lines shorter than the inferred width are padded on the right
with `EmptyChar`, so trailing empty columns never need to actually be typed out. The same padding
applies to missing rows: if `_foregroundcolors.txt` or `_backgroundcolors.txt` has fewer lines than
`_characters.txt` (or is missing a file entirely, for the optional layers), the missing rows are
treated as entirely `EmptyChar`.

Multiple **frames** within one clip are separated by a line containing only `//end`. This is a
**frame** separator, not a clip separator — different clips (`walk_idle`, `walk_left`, ...) always
live in their own separate files (per the naming pattern above) and never need a delimiter between
them, since a clip's files only ever contain that one clip's frame(s). A single-frame clip (the
common case, e.g. `Wall_default`) simply omits `//end` entirely - there is nothing to separate. The
frame boundary, when used, applies at identical line positions across character/color layer files
for that clip (a `_foregroundcolors.txt` frame boundary lines up with the corresponding
`_characters.txt` frame boundary).

Frames within a clip serve two purposes, both using the exact same `//end`-separated mechanism:

- **True animation** — frames play back over time when the asset declares animation timing via an
  `[Animation]` section in its settings.ini (see §2.4). Examples: `Hero_walk_idle` (3 subtle frames
  cycling to avoid a perfectly static character) and a hazard's `idle` clip animating
  left/middle/right frames. The clip's starting frame is controlled asset-wide by `[Animation]
  DefaultFrame` (see §2.4) — e.g. a Left/Center/Right clip can start at the Center frame so
  `PingPong` mode bounces symmetrically (Center, Right, Center, Left, ...).
- **Static shape variants** (when no `[Animation]` section exists) — frames are not played back over
  time at all; a clip simply always renders its `DefaultFrame` (or frame 0 if unset), letting one
  clip describe several interchangeable silhouettes of a non-animating object without needing
  separate clips per shape (e.g. a fence post with left-cap/middle/right-cap frames), even though
  only one is ever shown per asset.

A clip's frames animate when the asset's `settings.ini` contains an `[Animation]` section for it.
Without that section, the clip uses its static frame selection.

#### Sprite light masks (`_light.txt`)

An optional `{AssetName}_{clipName}_light.txt` describes the light produced by the current sprite
frame. A literal space means no light; `1` through `9` contribute 10% through 90% light, and `0`
contributes 100%. No other characters, including tabs, are valid. These are strengths, not palette
codes. The sprite's `EmptyChar` does not apply to this layer.

Each mask frame has its own dimensions, inferred from its content; short rows are padded with
spaces. It may extend beyond the artwork, including over empty character cells, without changing the
object's size or collisions. A light file must have exactly the same number of `//end`-separated
frames as its character file. The active clip/frame supplies both artwork and light, so existing
animation timing and facing changes also animate or redirect the light. Omit the file on an unlit
clip. A frame with no light can be an empty line before its `//end` separator. For example, a door's
closed frame can have an empty mask, followed by progressively stronger masks as it opens. The same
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
brightening, including in daylight. Solid structure blocks light: a fixed or platform object that is
not passable lights its face towards the light and casts a shadow behind it. The player, crates and
other movable objects never block light, which passes in front of and behind them. Each light is
blocked separately, so another light can still reach a shadowed cell. Passable objects and hidden or
open gates never block, so keep light sources passable. A placement can override this with
`LightPassable = true` (a solid object that lets light through, such as a grille) or `LightPassable =
false` (a passable or movable object that blocks light, such as a dense bush). The value must be
`true` or `false`; omit it to follow the default. Decorations never block light and reject the key.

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
There are no per-clip overrides: `VerticalSmoothing` in `[Light.{clipName}]` is an error. After whole-world-cell coverage is computed, the upper half uses 75% of the
current cell's strength plus 25% of the cell above; the lower half uses 75% plus 25% of the cell
below. Missing neighbors have zero strength, producing a half-character fade fringe beyond the mask.
Each half is uniformly lit, with no horizontal smoothing or pixel blur. Narrow peaks soften;
constant-strength interiors retain their brightness. Frame counts and authored rows stay unchanged.

A placement may set `DimLight = 50` to remove 50% of every sprite light cell's strength. The default
is 0 (unchanged); 100 emits no sprite light. Values must be finite numbers from 0 to 100, without a
percent sign. Fractional strengths are retained. This applies across clips and frames, including
carried equipment, without modifying shared masks, artwork or collisions. It does not dim
`LightingArea` rectangles or generated gate beams (which use `LightStrength`). Arrival spots do not
accept `DimLight`.

A sprite placement may also set `LightColor = N` to tint its emitted light. The value must be one
defined single-character code (`0`-`9` or `A`-`Z`) in the merged global/world palette, with a `#RGB`
or `#RRGGBB` color. Omission gives white. It follows all clips and attached equipment without
changing the sprite or artwork. It does not color lighting areas or gate beams, and is not accepted
on arrival spots. Overlapping sprite colors mix by their actual, unsaturated strengths, including
white sources; dimming and fractional cell coverage therefore affect the mix. Tint remains visible
in darkness.

### 2.2 Empty space

A plain space character (`' '`) means "no cell here" in every layer. This is the default and covers
the common case directly (sprites naturally have blank padding around their silhouette, e.g. the
corners of a round ball's bounding box).

This is overridable per-asset via `settings.ini`, for the rare case a sprite actually needs literal
blank-glyph cells that still physically exist:

```ini
[Layout]
EmptyChar = ' '
```

A cell is "empty" (not part of the object at all — no glyph, no color, no material, excluded from
collision) wherever `_characters.txt` contains `EmptyChar` at that position. Other layer files must
also use `EmptyChar` at the same position; empty markers do not differ between layers.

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

**`[Animation]`** (optional) — controls frame-over-time playback for clips with multiple frames. If
omitted, multi-frame clips remain static at frame `DefaultFrame` (or `0` if that's also unset):
- `FrameDurationSeconds` (required for animation to occur) — how long each frame displays before
  advancing to the next, in seconds. Must be parseable as a floating-point number. If absent or
  unparseable, the clip does not animate (unless it is travel-driven, see `CellsPerFrame`).
- `CellsPerFrame` (optional) ? makes the clip **travel-driven** instead of time-driven: it steps to
  the next frame each time the body has travelled this many cells, so the animation keeps pace with
  actual movement (and holds while the body stands still or is blocked). Must be a positive number;
  anything else is ignored. Travel is measured along the clip's own axis (horizontal for a
  `_left`/`_right` clip, vertical for an `_up`/`_down` clip, total speed otherwise) and relative to
  what the body moves against:
  - a moving body: its velocity relative to the ground it stands on, the ladder/rope it grips
    (including that surface's own running speed), or the flowing water it swims in ? so a body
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
  - `Off`: disables playback entirely — the clip holds forever on `DefaultFrame` even though it has
    multiple frames and `FrameDurationSeconds` is set. Useful for an inanimate variant of an
    otherwise-animated asset that still wants to share the same multi-frame art/settings file (e.g.
    a dead hazard variant that should render a fixed pose while a living one animates).
- `Reverse` (default `false`) — start playback toward lower frame indices. `Once` holds at frame 0,
  `Loop` wraps from frame 0 to the last frame, and `PingPong` starts in the reverse direction and
  bounces at either endpoint. At an endpoint, `PingPong` always moves inward. This also applies to
  travel-driven clips.
- `DefaultFrame` — the frame index a clip starts at; defaults to `0`, or the last frame when
  `Reverse = true`. An explicit asset-wide or per-clip value overrides that default. For `PingPong`,
  a middle frame lets the initial direction be visible. Static shape-variant clips can also select a
  frame other than `0`.
- `EffectDurationSeconds` (optional, per-clip only) — only used when the clip is played as an effect
  (e.g. a `hurt`/`checkpointreached` clip): how long it plays before it disappears
  `FrameDurationSeconds` (one pass). A looping clip therefore keeps looping for this long. It does
  not stop a persistent effect (one that holds its last frame, like a crumbled husk) from
  persisting.
- `OffsetX` / `OffsetY` (optional, per-clip only, default `0`) — effect clips only: shift in cells
  of the effect relative to the body it plays for (negative `OffsetY` = higher). Player effects, and
  a hazard's hurt effect, follow their body while they play; other effects stay where they were
  spawned.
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

Animation settings are resolved **per clip**, not asset-wide, since clips of the same asset can have
very different frame counts and desired pacing (e.g. a 3-frame idle head-turn bouncing slowly vs. a
2-frame walk cycle looping quickly). The `[Animation]` section above is the **default** applied to
every clip of the asset; an optional `[Animation.{clipName}]` section overrides any of its keys for
one specific clip only, falling back to the asset-wide default for any key it doesn't itself set:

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

Here, every clip defaults to the slow `PingPong` idle-style timing, except `walk_left`, which is a
`Loop`ing walk cycle starting at frame `0` that steps once per 2.4 cells walked. A genuinely
different animation *state* (e.g. dead vs. alive) still requires a separate asset (its own
settings.ini) — per-clip `[Animation.{clipName}]` overrides one clip's timing for that clip.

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
axis on top of everything in §2.1-§2.5: whichever clip is currently selected for the active
pose/facing combination still authors its own frames, `EmptyChar`, materials, and its own resolved
`[Animation]`/`[Animation.{clipName}]` timing exactly as described above — a pose/facing pair is
simply *which clip* is currently active, not a new kind of clip content. For the player, stance is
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
Climb = climb_idle, climb_up, climb_down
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
  by actually authoring a smaller grid.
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
- A clip whose name (or prefix) has no entry in `[ClipFolders]` is read from the asset's own root
  folder, unaffected - this is what keeps `[ClipFolders]` fully optional and opt-in per clip, not an
  all-or-nothing switch for the whole asset. `{AssetName}_settings.ini` itself always stays in the
  asset's root folder regardless of `[ClipFolders]`.
- This is purely a file-organization convenience — it has no effect on `[Poses]`,
  `[Animation.{clipName}]`, tiling, or anything else described above, all of which keep referring to
  clips by their plain name.

A busy multi-pose asset (such as a playable character) can use this: its `{AssetName}_settings.ini`
(and any one-off effect clip) stay in the root folder, while each pose's clips (`walk`, `crawl`,
`jump`, ...) live in their own matching subfolder (`Sprites/Hero/Walk/`, `Sprites/Hero/Crawl/`,
...).

### 2.8 Building kits (styles as clips)

Architectural pieces come in **styles** (an era or theme). Each kind of piece is one sprite asset,
and each style is one clip of it:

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

- Clip names are the lowercase style name, optionally followed by a variant (`stylea_left`,
  `stylea_1`).
- Styles share the same placed footprint and tiling axis, so a world can switch style by changing
  only `Clip` (and `Material`) in its `_objects.ini`, without moving anything. Tileable units may
  have different lengths along their tiling axis when a placement supplies `Span`.
- Each style has its own material in `MaterialLibrary.ini` for its physics and default colors; set
  it with `Material` on the placement or with `DefaultMaterial` on the asset or initial clip.
- Whether a piece blocks the player (a load-bearing column) or stands in the background is chosen
  per placement with `Passable` (§3.4), not per clip.
- Shared, style-neutral pieces (ladders, pipes, doors, hatches) keep their own sprites and take the
  style's colors through the placement's `ForegroundColor`/`BackgroundColor` and `Material`.

## 3. World files

Structurally, a world is a mandatory object-placement layer (the world's sole authoritative layout
definition) plus optional purely-visual parallax/background/ foreground art layers.

```
World1_settings.ini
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
  definition. The world's width and height come from `World1_objects.txt` (widest line and line
  count) — never from the background or foreground layers, which are always purely visual and
  optional, padded to those dimensions with any missing rows/columns filled
  with `EmptyChar`, exactly like any other secondary layer. `World1_objects.txt` marks where object
  instances spawn; it never overwrites or conflicts with the background/foreground layers — all are
  composited independently at load/render time.
- `World1_background_*` follows the exact same rules as a sprite clip (empty cells, `//end` frames —
  though a world background typically has a single frame). This layer is purely visual/background
  terrain (e.g. distant mountains) and is never physically solid. Entirely optional - a world with
  no `World1_background_characters.txt` simply has nothing drawn on this layer, same as an absent
  `World1_foreground_characters.txt`.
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
  along with the world. Like a sprite clip it may hold several `//end`-separated frames, all the
  same size, that animate with the `[Parallax]` animation keys (e.g. twinkling stars); each frame
  needs its own block in the color files too. Color it like any sprite: to fill a sky, draw spaces
  with a background color (e.g. one color per row for a gradient), or set one `[Parallax] Backdrop`
  color behind the whole strip; otherwise empty cells stay transparent and show the world's
  `WorldBackdrop`. It is purely visual, never physically solid, and is darkened by lighting like any
  other part of the world. Entirely optional; a sub-world never has one.
- `World1_parallax_day_*`, `World1_parallax_dusk_*`, `World1_parallax_dawn_*` and
  `World1_parallax_night_*` are optional time-of-day versions of the parallax strip, each with the
  same three files and rules (they may differ in size). A world has either the plain
  `World1_parallax_*` strip, or versions for exactly day and night, or versions for all four of
  dawn, day, dusk and night; any other set of versions is a load error, and a plain strip next to
  time-of-day versions is ignored. The world shows the version for the player's local time when it
  starts (the hours are set in `Global/Settings.ini` `[TimeOfDay]`, §4.4). Every version is checked
  at load, whatever the time.


`World1_settings.ini` mirrors an asset's `settings.ini` (§2.4), but at world scope:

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

**`[Parallax]`** (optional) — settings for the parallax layer above. Only allowed when the world has
a `World1_parallax_characters.txt` or time-of-day versions; an unknown key or section is a load
error.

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

- `Clip` — which version of the strip to show: `Auto` (the default) shows the plain strip, or
  follows the local time of day; `Default`, `Dawn`, `Day`, `Dusk` or `Night` always shows that
  version, which the world must be using. Handy for previewing a version. Only allowed in
  `[Parallax]` itself.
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
  exactly like a sprite clip's `[Animation]` keys (§2.4), but checked strictly:
  `FrameDurationSeconds` must be above `0`, `Mode` one of `Loop`, `PingPong`, `Once` or `Off`,
  `DefaultFrame` an existing frame number and `Reverse` `true` or `false`. Without
  `FrameDurationSeconds` the strip stays on `DefaultFrame` (default `0`).

`[Parallax.Dawn]`, `[Parallax.Day]`, `[Parallax.Dusk]` and `[Parallax.Night]` give a time-of-day
version its own values for any of these keys except `Clip`; a key a version does not set falls back
to `[Parallax]`, then to the default. Such a section requires that version's
`World1_parallax_<version>_characters.txt`.

**`[Physics]`** (optional) — `Gravity`, this world's gravity acceleration in world cells per second
squared; falls back to `Global/Settings.ini` (§4.4). Gravity always pulls down: the value must be a
finite number of at least 0 (0 = weightless). A negative or unreadable value stops the world from
loading with an error. Patrol strength caps are given in multiples of a body's weight, so at 0
gravity a finite cap gives no patrol force; an unset (unlimited) horizontal cap stays unlimited.

**`[World]`** (optional) — `Title` names this world on the world-selection screen (see §3.2). It
falls back to the last folder name (for example `World1` for `Worlds/WorldGroup/World1/`) if omitted.
`Lives` (default 3) is the number of lives the player starts with. `RingsPerLife` (default 25) is how
many rings give an extra life. `BronzeScore`, `SilverScore` and `GoldScore` (defaults 10, 50 and 100)
set the minimum scores for
the medals shown when the player completes the world; each threshold is a non-negative integer and
they must be ordered Bronze <= Silver <= Gold. A missing key uses its default, and invalid or
out-of-order values fail loading. The highest threshold met determines the medal; scores below Bronze
earn no medal. The completion screen displays an animated medal when earned; the best medal earned
for each world is saved in browser local storage when available.
The player's health is a bar that is always full at the start of each life; hazards
remove part of it (see `Damage` below) and an empty bar costs one life.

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
  `//end`-separated frames) with one difference: every frame's size is **fixed at exactly 16 wide x
  8 tall**, not derived from its own content or any other file. This is what the world-selection
  screen (§3.2) renders for every world in its row, so every world's thumbnail needs to agree on one
  fixed size for that row to line up.
- Animates exactly like a sprite clip if given more than one `//end`-separated frame and an
  `[Animation.Thumbnail]` section in that world's own `settings.ini` (same
  `FrameDurationSeconds`/`Mode`/`DefaultFrame` keys as a sprite's own
  `[Animation]`/`[Animation.{clipName}]` - see §2.4), named distinctly from a sprite's own
  `[Animation]` since a thumbnail isn't a clip and this section lives in the world's `settings.ini`,
  not a sprite's. Absent `[Animation.Thumbnail]`, a multi-frame thumbnail simply holds on its first
  (or `DefaultFrame`) frame forever, same as an un-configured sprite clip.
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
one's `Title` (see `[World]` above) displayed above it, styled the same way as in-game ASCII
rendering (same font/cell grid, same `Global/ColorPalette.ini` palette, plain CP437 box-drawing
glyphs for the selector box).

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
- Hidden worlds can be launched by typing their uppercase names after the introductory animation.
  Shift and Caps Lock do not interrupt entry. Matching letters still operate menu directions, but
  do not confirm a world. A mismatching key resets the sequence and works normally for menu controls;
  a held key does not repeat code entry.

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
- Empty cells in `World1_objects.txt` use the same space-is-empty convention as every other layer.

### 3.4 `World1_objects.ini`

```ini
[ObjectCodes]
0 = Player
1 = BrickPlatform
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

Every placement section requires `Kind` (which of the game's object categories it spawns as - see
below) plus **either** `Asset` (which sprite asset to spawn) **or** `Material` + `Width` + `Height`
(a materials-only object with no sprite asset at all - see below). Both are validated at load time;
a section with neither `Asset` nor `Material`, or missing `Kind`, throws a load error rather than
silently spawning something unintended. `Clip` (default `"default"`) selects which clip within the
asset to display/collide against, and only applies to `Asset`-based sections.

#### Materials-only objects

A section may skip `Asset`/`Clip` entirely and instead name a `Material` (one already defined in
`MaterialLibrary.ini`, see §4.3) plus cells. This spawns a solid rectangular body of that size,
filled with that material's own `Character` glyph and colored by that material's own
`ForegroundColor`/`BackgroundColor` - with no authored sprite asset/`_characters.txt` required at
all:

```ini
[StoneBlock]
Material = Stone
Width = 4
Height = 2
Kind = StaticObject
```

The material named must have a `Character` configured in `MaterialLibrary.ini`, **or** the section
itself must supply its own `Character` override (see below); one with neither cannot be used for a
materials-only object, and loading throws an error explaining which key is missing. Aside from that
fallback role, a material's `Character` has no effect on any `Asset`-based placement, whose glyphs
always come from its own sprite's `_characters.txt`.

A materials-only section may also override any of its three visual keys away from the shared
material's own defaults, same as an `Asset`-based placement already can via
`ForegroundColor`/`BackgroundColor` (see the placement-key table above):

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
```

Materials-only objects are meant for simple, uniformly-filled shapes only (a solid slab of one
material) - they have no `Clip`/`EffectClip`, no tiling (`Width`/`Height` already give the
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
| `Character`/`ForegroundColor`/`BackgroundColor` overrides | `ForegroundColor`/`BackgroundColor` only (glyphs come from the sprite) | All three (`Character` overrides the material's own `Character`) |
| Glyph source | Sprite's authored characters | Material's `Character` |
| Color source | Sprite defaults, then `Material` override, then world default | Material's `ForegroundColor`/`BackgroundColor` |
| `Material` key's role | Optional override of the spawned material | Required - names the object's only material |
| Best for | Animated or visually detailed objects | Simple solid slabs (platforms, blocks) of one material |

Each `[ObjectCodes]` entry maps a placement code to a section name, which in turn specifies which
sprite asset/clip to spawn and any additional per-type properties. Per-instance overrides (e.g. one
specific hazard with a custom patrol range) use `2 = CreatureNarrowPatrol` alongside `1 = Creature`

Throughout the rest of this section, "an object type" (or "a section") means one `[SectionName]`
block in a world's `{WorldName}_objects.ini`. Every key (e.g. `Restitution`,
`PatrolForceMultiplierX`, `WalkSpeed`, etc.) is set once per section and therefore applies to every
cell in `{WorldName}_objects.txt` that uses that section's code - placing the same code at five
different spots spawns five bodies that all share that one section's tuning. To give one specific
occurrence its own values instead one particular creature patrolling it under its own code/section
(the per-instance override just above) rather than editing the shared section - that section is then
itself "an object type" in the sense used below, just one used by only a single occurrence.

There is no placement-time frame-selection key — a clip's starting/static frame is always controlled
asset-wide via `[Animation] DefaultFrame` in the asset's own settings.ini (see §2.4), not
per-placement. This keeps starting frame a purely asset-level concern rather than something every
placement needs to repeat.

An optional `Span` key sets the total length, in cells, of a tileable asset (see §2.5, `TileAxis`)
along its declared axis for this placed instance: width for a horizontal asset, height for a
vertical one. The authored unit is repeated to fill it; for fixed-end sprites, only the middle
repeats. When the span is not a whole multiple of the unit, the last repetition is cut off. Omitting
`Span` uses the authored length. It has no effect on non-tileable assets. This lets one small
authored unit produce platforms/walls of whatever length each placement actually needs, without
hand-authoring a separate asset per length:

```ini
[Platform]
Asset = Platform
Clip = default
Kind = StaticObject
Span = 8

[Wall]
Asset = Wall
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
characters retain their meaning. The selected component clips must be static and have no light
masks, effects, section layouts, poses or capabilities. A non-animated multi-frame clip uses its
`DefaultFrame`. Component assembly supports `StaticObject`, `DynamicObject`, `KinematicObject`,
`BackgroundDecoration` and `ForegroundDecoration`, without effect or two-state settings. Use
separate placements when pieces need different materials or behavior.

A `Kind` value of `DynamicObject` marks a placement as a body that moves under its own velocity and
forces (a `DynamicObject2D`, e.g. a bouncing ball). Dynamic bodies are affected by gravity by
default; set `GravityAffected = false` only for deliberately weightless objects. Otherwise upward
patrol force, buoyancy or other forces must physically oppose gravity when a body remains aloft.
`Restitution` (default `1.0`) and `InitialVelocityX`/`InitialVelocityY` (default `0`) configure its
initial motion:

```ini
[BouncingBall]
Asset = Ball
Clip = medium
Kind = DynamicObject
Restitution = 1.0
InitialVelocityX = 14
InitialVelocityY = 10
```

A `DynamicObject` can optionally damage killable hazards on impact: `ImpactDamage` sets the
finite, non-negative damage (absent or zero disables it), and `ImpactHitSpeed` sets the minimum
impact speed in cells/second (finite and non-negative, default 5; requires `ImpactDamage`). Each
fresh contact applies damage once, using the usual hazard health and recovery rules. Solid contacts
use normal closing speed; passable overlaps use relative speed. This does not make the object
pick-up-able or change throwable behavior.

`Kind` is a **mandatory** key for every placement - there is no default category and no separate
`Static` key to fall back on. Valid values: `Player` (the player's spawn point and sprite - at
most one unnamed placement; worlds without one must designate another camera target), `StaticObject`
(immovable terrain, e.g. a platform), `DynamicObject` (moves under its own velocity/gravity, e.g. a
bouncing ball), `ThrowableObject` (a `DynamicObject` the player can pick up and throw, see
"Throwable objects" below), `KinematicObject` (moves at a prescribed velocity, easing to rest at
route ends - never affected by gravity or restitution), `DynamicHazard` (a hazard that moves like a
`DynamicObject`, e.g. a toxic leaf or a patrolling creature, and damages the player on contact),
`KinematicHazard` (a hazard that moves like a `KinematicObject`, e.g. a saw blade or laser),
`StaticHazard` (a non-moving hazard, e.g. spikes), `Collectable` (a non-solid, non-moving item
removed from the world when the player contacts it), and the switchable `Gate`, `Switch`, `Device`
and `FlowZone` (see their own sections below), plus `LightingArea` (a purely visual signed lighting
rectangle; see section 3.5) and `BackgroundDecoration`/`ForegroundDecoration` (purely visual artwork
drawn behind or in front of every other object; see section 3.6). `DynamicObject`, `ThrowableObject`
and `DynamicHazard` use ordinary dynamic physics. `Collectable`, kinematic and static kinds do not:

```ini
[Coin]
Asset = Coin
Clip = default
Kind = Collectable

[SpikeTrap]
Asset = Spikes
Clip = default

```

A `Kind = DynamicHazard` placement may additionally set `Patrol = true` (default `false`) to have it
move back and forth under its own force (mass-scaled, integrated the same way as gravity - see
docs/Decisions.md), rather than only ever sitting still or moving at a fixed `InitialVelocityX`/`Y`.
Patrol can be configured independently on the X and/or Y axis - a placement with both axes
configured patrols diagonally, each axis bouncing between its own bounds on its own schedule, with
no separate "diagonal mode" needed:

- `PatrolMinX`/`PatrolMaxX` (world-space X, in cells) bound horizontal patrol,
  `PatrolMinY`/`PatrolMaxY` (world-space Y, in cells) vertical patrol. Setting either bound of an
  axis patrols that axis; a missing bound defaults to that edge of the world. Bounds must be numbers
  of 0 or more, and an axis's minimum may not exceed its maximum (equal bounds hold that position).
  Patrol speeds and force multipliers must also be numbers of 0 or more; a maximum patrol force may
  additionally be `Infinity` (no cap). An unreadable or out-of-range patrol value stops the world
  from loading with an error naming the section.
- Setting any patrol bound also switches patrol on, so `Patrol = true` is only needed when no bound
  is given. `Patrol = false` keeps the object still even when bounds are set.
- With `Patrol = true` and no bounds at all, the object patrols the entire width of the world -
  enough to "just patrol the world" with no further authoring.

Further optional keys tune the patrol force itself rather than its range: `PatrolForceMultiplierX`
and `PatrolForceMultiplierY` (numbers, default `33`) scale how strongly - i.e. how "strong" this
hazard is, its "muscle power" - it accelerates toward its cruising speed on each axis (mass-scaled
like gravity, converging on that target speed rather than accelerating forever - see
docs/Decisions.md); `PatrolCruiseSpeedX` (cells/second, default `6`) is the target horizontal speed,
i.e. how fast this hazard patrols along X once it gets there; `PatrolCruiseSpeedY` (cells/second,
default `6`, independent of X) is the equivalent target speed for vertical patrol, letting a
diagonally- or vertically-patrolling hazard cruise at a different pace on each axis;
`PatrolInitialDirectionX` (`Left` or `Right`) overrides which way it starts heading horizontally the
instant the world loads, in place of the default inference (toward whichever patrol bound is farther
from its spawn position); `PatrolInitialDirectionY` (`Up` or `Down`) is the equivalent override for
vertical patrol:

```ini
[Creature]
Asset = Creature
Clip = idle
Kind = DynamicHazard
PatrolMinX = 20
PatrolMaxX = 35
PatrolForceMultiplierX = 50
PatrolCruiseSpeedX = 10
PatrolInitialDirectionX = Right
```

```ini
[FlyingCreature]
Asset = FlyingCreature
Clip = fly_idle
Kind = DynamicHazard
PatrolMaxForceY = 2
PatrolMinY = 4
PatrolMaxY = 12
PatrolCruiseSpeedY = 5
PatrolInitialDirectionY = Up
```

**Vertical patrol, gravity and wings:** gravity is an ordinary force; there is no special case for
climbing or descending. `PatrolMaxForceX` and `PatrolMaxForceY` (numbers, in multiples of the body's
own weight) cap the force the patrol can apply on each axis - unlike the gain keys above (how
responsive), these say how strong. `PatrolMaxForceY` is the vertical "wing power": a value of `1`
can just hover; above `1` it can also climb. Climbing saturates the wings to beat gravity, while
descending needs little force since gravity helps. A weak `PatrolMaxForceX` lets flow or drag push
the body around. Patrol turns around once a bound is reached or passed, so a body that gets bumped
heads back. `PatrolMaxForceX` defaults to unlimited and `PatrolMaxForceY` defaults to `0` (no
vertical thrust, so a walker just falls); caps only limit force and never enable or disable an axis.
An axis with no range holds the column (respectively height) the hazard was placed at, returning to
it after a bump - which only works if the cap allows force there, so a flier keeps gravity on and
sets `PatrolMaxForceY`.

**Turning around when blocked:** a patrolling object that runs into something before reaching its
patrol bound keeps pushing for a while, then gives up and turns around. `PatrolBlockedTurnTime`
(seconds, default `1`) is how long it keeps trying without getting anywhere. A strong object that
manages to shove the obstacle aside keeps going, while a weaker one - or any object up against a
wall - turns back once the time is up. A hazard walking into the player keeps pushing (and hurting)
for that whole time first. Being slowed down by water or currents alone never makes it turn; only
something actually in its way does. `0` turns around as soon as it stalls against something;
`Infinity` never gives up. Applies to both axes, so a flier blocked by a ceiling or floor turns as
well.

**Patrolling a platform:** `PatrolStayOnPlatform = true` (default `false`) makes the horizontal
range follow the static or kinematic solid the body is standing on, so it patrols that platform edge
to edge - and keeps doing so while the platform moves - without walking off. While it is not
standing on such a solid (spawning, falling) the last range stays in effect: initially `PatrolMinX`
/ `PatrolMaxX` if given, otherwise the full world width. It follows a single solid, so a platform
tiled from several pieces is patrolled one piece at a time.

**Attacking hazards:** A patrolling `DynamicHazard` may set `Attacker = true` (default `false`)
so it chases the player within `AttackRange` (default `8`). Distance is between body centres in
character widths: `sqrt(dx*dx + 4*dy*dy)`, so one row counts as two columns. It gives up when the
player is farther away than `RetreatRange` (default `AttackRange * 1.25`), returns to its patrol
area, and can detect the player again while returning. Both ranges must be finite, `AttackRange`
positive and `RetreatRange` greater than `AttackRange`. An attacker requires a patrol.

Chase movement aims the hazard's centre at the top-centre of the player's head; detection and
retreat still measure centre-to-centre distances. Chasing may take it beyond its patrol bounds;
`PatrolStayOnPlatform` still limits horizontal movement to the current support.
Walkers pursue horizontally and fall normally; fliers use their
existing vertical speed and force settings to pursue vertically. The existing patrol speeds and
forces also control pursuit and return. After retreat, normal patrol brings each axis back toward
its route, so a flier can patrol horizontally while returning to its height. A blocked attacker keeps
trying until the player escapes; there is no line-of-sight check, jumping or pathfinding. A hazard
unable to return because of terrain does not teleport.

A `Kind = KinematicObject` or `Kind = KinematicHazard` placement (e.g. a moving platform or saw
blade) may likewise patrol, switched on and bounded by exactly the same rules as `DynamicHazard`
above: `PatrolMinX`/`PatrolMaxX` patrol it horizontally, `PatrolMinY`/`PatrolMaxY` vertically, and
an axis without bounds never moves on its own. `PatrolSpeedX`/`PatrolSpeedY` (cells/second, default
`6`) set the speed per axis and are always a positive magnitude, never a direction - the initial
heading is inferred automatically (toward whichever bound is farther from the spawn position) unless
overridden by `PatrolInitialDirectionX` (`Left` or `Right`) / `PatrolInitialDirectionY` (`Up` or
`Down`), the same keys as for `DynamicHazard`, each spelled out as a direction word since each key
name already identifies its own axis. Y grows downward (see docs/Architecture.md's Coordinate
System), so `Down` means toward the axis's max bound, same as `Up` means toward its min bound. Note
`KinematicObject` moves at a prescribed velocity (easing to rest at each route end) rather than
force/gravity integration, so it has no equivalent of `DynamicHazard`'s gravity-asymmetric vertical
patrol described above:

```ini
[HorizontalPlatform]
Asset = MovingPlatform
Clip = default
Kind = KinematicObject
Patrol = true
PatrolMinX = 5
PatrolMaxX = 24
PatrolSpeedX = 8
PatrolInitialDirectionX = Left

[VerticalPlatform]
Asset = MovingPlatform
Clip = default
Kind = KinematicObject
Patrol = true
PatrolMinY = 8
PatrolMaxY = 18
PatrolSpeedY = 6
```

Any object type (the `Player` section, or a non-static object) may also set `CameraTarget = true` to
have the camera follow that body instead of the player. If no section sets it, the camera defaults
to following the player; if more than one does, the last one loaded (in top-to-bottom, left-to-right
grid scan order) wins:

```ini
[BouncingBall]
Asset = Ball
Clip = medium
Kind = DynamicObject
CameraTarget = true
```

A `Kind = Collectable` placement must set a `Type` key choosing what picking it up actually does —
there is no default variant; an omitted or unrecognized `Type` makes the collectable inert (no
effect, not removed, no player state changed) on pickup. Successful pickups are removed from the
world; containers and supplies remain when their pickup conditions are not met. A placement's own
`EffectPersists = true` (see below) leaves its pickup effect behind as a permanent "already used"
marker, instead of fading away like an ordinary pickup:

- `Diamond` — adds 1 to the score (used for diamonds).
- `Ring` — counts one ring and adds 5 to the score. Every `RingsPerLife` rings (see §3) the ring
  count returns to 0 and the player gains a life. Does not restore health.
- `Invincibility` — protects against hazard and fall damage and applies the player's configured
  invincibility tint, if present.
- `SpeedBoost` — doubles player-controlled walking, crawling, climbing, hanging, clambering and
  swimming speeds and applies the player's configured speed-boost tint, if present; jump impulses and
  equipment thrust are unchanged.
- `HighJump` — multiplies ground, climb, hang and wall jump target speeds by 1.4, for roughly twice
  the height under constant gravity; grip and effort limits still apply. While active, it also
  multiplies the player's fall-damage impact-speed threshold by 1.4 for all landings. Once it expires,
  the normal threshold returns immediately, even in midair. The player's configured high-jump tint is
  applied if present.
  All three power-ups last 8 seconds by default; `DurationSeconds` sets a positive finite duration on
  their placement. A repeat pickup restarts that power-up's timer. Timers pause with gameplay, carry
  through portals and clear on respawn.
- `Checkpoint` — records itself as where the player should next respawn from. Typically paired with
  `EffectPersists = true` so the checkpoint stays visibly marked as reached.
- `WorldEnd` — finishes the world. Typically paired with `EffectPersists = true` for the same reason
  as `Checkpoint`.
- `Key` — adds a key to the player's inventory and is removed. Requires a `Lock = <name>` key naming
  the lock it opens; a key without `Lock` is inert (like a missing `Type`). Optional `UseSound =
  <name>` is played when the key is turned in its gate, before the gate's own `OperateSound`. See
  "Gates, keys and switches" below.
- `Container` — a resource item; `Gear` names its slot and the sprite's `[Resource]` must declare
  `Capacity` and `EmptyClip`. Its optional `[Capability.Healing]`, `[Capability.Thrust]` or
  `[Capability.Light]` section declares what using it does (see §4.4); thrust and light also require
  `[Equipment]`.

Each container slot carries one item. A usable container pickup replaces a carried empty container
in that slot, leaving it at the pickup's position; otherwise another stays in the world. Action2
drops the selected item at any fill level. A resource item with `ResourceType` stays carried when
depleted and accepts matching supplies; without it, the item is automatically dropped when depleted
by use. Dropped items, including empty non-refillable items, remain collectable after the player
moves away; picking up an empty item does not immediately drop it again.

- `Resource` — a one-shot supply with `ResourceType` and positive finite `Amount`. On contact it
  refills the first carried matching resource item with room, in gear-slot order, regardless of
  selected slot. Matching is case-insensitive. If none has room, it stays in the world; any amount
  beyond capacity is lost. For example:

```ini
[Supply]
Asset = Supply
Kind = Collectable
Type = Resource
ResourceType = Fuel
Amount = 100
```

A dropped resource item retains its exact contents and can be collected after separation, also when
empty (it then shows its empty clip). Only items with `ResourceType` can be refilled. These objects
remain when travelling between sub-worlds, but a new session from world selection starts fresh.

A collectable placement may set an optional `Motion` key (`Static`, `Kinematic` or `Dynamic`) saying
whether it stays put, follows a prescribed motion, or falls and settles under gravity (and can be
pushed). All collectables default to `Static`; use `Motion = Dynamic` for physical pickups intended
to fall and be pushed. Dropped resource items become Dynamic regardless of their original placement
motion. `Motion` is only read for `Kind = Collectable`; any other `Kind` that sets it fails loading.

```ini
[Ring]
Asset = Ring
Clip = default
Kind = Collectable
Type = Ring
EffectClip = fade

[Checkpoint]
Asset = Checkpoint
Clip = default
Kind = Collectable
Type = Checkpoint
EffectClip = reached
EffectPersists = true
```

**Gates, keys and switches.** A *gate* (`Kind = Gate`) is a door, hatch or similar passage: solid
while closed, passable while open. It can use `Clip` (closed) and `ClipWhenOn` (open), or a single
timed one-shot `Clip` with no `ClipWhenOn`. For the single-clip form, the first frame is closed and
the last is open. Clip names are free; `Clip` defaults to `default` when omitted. `Span`,
`ForegroundColor` etc. work as for any sprite placement. A gate is opened in one of two ways, never
both (a gate with both `Lock` and `Link` is a load error):

- **By key**: `Lock = <name>`. Pick up a key (`Kind = Collectable`, `Type = Key`) with the same lock
  name, select the Key gear, and press the preset's Action1 key next to the gate. Names match
  case-insensitively. A closed gate opens and an open gate closes, and the gate's `OperateSound`
  plays. The key is never used up, and stays with the player on respawn and across portals. Lock
  names should be unique across a world and all its sub-worlds.
- **By switch**: `Link = <name>`, see below.

A *switch* (`Kind = Switch`) is a button or lever: a passable object with an off clip (`Clip`) and
an on clip (`ClipWhenOn`). The player operates it by standing next to it (within one cell) and
pressing Action1. It drives every target that has the same `Link` name (a `Gate`, a `Device`, a
`FlowZone`, a `LightingArea`, or a `KinematicObject`, which stops while off and moves while on). A
`Device` is a machine-like object (fan, lamp, pump) that swaps between its off and on clips; if it
also has `ConveyorDirection`/`ConveyorSpeed` (e.g. a rope), its surface only moves while on (always,
if it has no `Link`). Links are one switch to many targets: a switch without a matching target, a
target without a switch, or two switches with the same `Link` are load errors. The switch's
`OperateSound` plays at the same time as the `OperateSound` of each linked gate, device, flow zone
or kinematic object. A gate operated by a key plays its `OperateSound` at the same time as the key's
`UseSound`. The same gate sound plays for opening and closing; a refused close is silent. A
key-operated or switch-operated gate will not close while a solid moving body overlaps its closed
shape. If any linked gate is blocked, the entire switch operation is refused and all targets keep
their states. Timer-driven state changes are silent.

A gate becomes passable the moment it opens and solid the moment it closes. A single timed one-shot
clip (`Mode = Once`) plays from its first frame toward its last when opening and backwards when
closing, holding at the endpoint. Its initial state selects the endpoint, and reversing
mid-animation continues from the current frame. The first frame supplies the closed collision shape.
In the two-clip form, a timed one-shot open clip plays in reverse on closing before returning to the
closed clip, whose default frame supplies the closed collision shape. For a single-clip gate, its
state determines movement direction regardless of the clip's `Reverse` setting. By default, frames
grow from the top-left (the shared door expands right and hatch expands down); `OpenDirection =
Left` or `Up` instead keeps the closed right edge or bottom edge fixed as the artwork expands. The
authored closed position remains stable throughout animation. The shared `Door` and `Hatch` sprites
include clips drawn with `MaterialChar` (§2.4): a closed door is 2 cells wide and a closed hatch 1
cell high, and they swing open to 6 cells wide / 3 cells high. Set `Material` on the placement to
select its physics and, where the artwork uses `MaterialChar`, its character. Clips with literal
stripe glyphs keep those glyphs and their authored colors when the material is overridden.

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
still add glow in a daylight beam. Walls and other objects do not stop the beam or cast shadows: it
affects its full configured shape, even beyond an intervening wall. Choose its direction, depth and
edge angles accordingly. `DimLight` does not affect gate beams; use `LightStrength` to adjust their
brightness.

| Key            | Meaning |
|----------------|---------|
| `Link`         | Name shared by a switch and its target. |
| `OpenDirection` | Gates only. Optional `Left`, `Right`, `Up` or `Down` animation direction; left/up keep the closed right/bottom edge fixed. Omission retains top-left anchoring. |
| `LightDirection` | Gates only. Optional `Left`, `Right`, `Up` or `Down` direction for a beam beside the closed doorway. Requires `LightDepth` and `LightStrength`. |
| `LightDepth`   | Gates only. Positive integer maximum beam depth along `LightDirection`, in cells; narrowing may end it sooner. Required with `LightDirection`. |
| `LightStrength` | Gates only. Finite percentage from 0 to 100, strongest beside the closed doorway and fading linearly with depth. Required with `LightDirection`. |
| `VerticalSmoothing` | Gates with `LightDirection` only. Optional `true`/`false`, default false; blend daylight vertically into upper/lower character halves. |
| `LightAngleTop` / `LightAngleBottom` | Gates with horizontal beams only. Optional edge angles in degrees, strictly between -90 and 90; positive outward, negative inward, default 0. |
| `LightAngleLeft` / `LightAngleRight` | Gates with vertical beams only. Optional edge angles in degrees, strictly between -90 and 90; positive outward, negative inward, default 0. |
| `ClipWhenOn`   | Clip shown while on/open. Without it, a gate's timed one-shot `Clip` plays between closed and open endpoints; other objects keep the same clip. |
| `InitialState` | `On` to start on/open. Default off/closed. |
| `Latching`     | Switches only. `true`: operating turns it on and it stays on. `false` (default): each operation toggles it. |
| `OnSeconds`    | Optional timer for any gate, device, flow zone or `TimedHazard`: seconds spent on before it switches off by itself. `InitialState` sets the start. |
| `OffSeconds`   | Seconds spent off before switching on again. Defaults to `OnSeconds`, so `OnSeconds = 2` alternates 2 s on, 2 s off. |

A `TimedHazard` (`Kind = TimedHazard`, e.g. a retracting spike) hurts on touch only while on and is
harmless while off; it takes `Damage`, `Clip` (off) and `ClipWhenOn` like the keys above. The
player's own damage sound plays when hurt. Leave `Clip` out and the hazard is invisible while off.

```ini
[RedKey]
Asset = Key
Kind = Collectable
Type = Key
Lock = Red
CollectSound = KeyPickup
UseSound = KeyTurn

[RedDoor]
Asset = Door
Clip = default
Kind = Gate
Lock = Red
OperateSound = DoorMove  ; Played when operated by a key or switch

[Lever]
Asset = Lever
Clip = off
ClipWhenOn = on
Kind = Switch
Latching = false
Link = Bridge
OperateSound = LeverPull

[BridgeGate]
Asset = Hatch
Clip = default
Kind = Gate
Link = Bridge
OperateSound = HatchMove
```

**Medium.** A passable static placement is only treated as an ambient medium (water and the like)
when it sets `Medium = true`. Without it a passable placement (ladder, open gate, switch, hazard)
never affects buoyancy, drag or swimming. A medium may use any material, including `Air` (e.g. for a
wind tunnel).

**Flow zones.** A *flow zone* (`Kind = FlowZone`) is a medium volume whose medium moves - a river, a
wind tunnel. It is passable by default and still needs `Medium = true`. Bodies in it are dragged
along through the medium's own viscosity, so the same strength pushes much harder in water than in
air. Overlapping flow zones should be avoided; the world designer is responsible for that.

| Key             | Meaning |
|-----------------|---------|
| `FlowDirection` | `Left`, `Right`, `Up` or `Down`. When absent, taken from the clip name ending in `_left`, `_right`, `_up` or `_down`; a flow zone with neither cannot be loaded. |
| `FlowSpeed`     | How fast the medium moves, in cells per second. Default `12`. |
| `Link`          | Optional. A switch with the same `Link` turns the flow on and off. |
| `InitialState`  | `On` to flow from the start. Default off. |
| `ClipWhenOn`    | Optional clip shown while flowing (as for a gate or switch). |

```ini
[River]
Material = Water
Width = 40
Height = 3
Kind = FlowZone
Medium = true
FlowDirection = Right
FlowSpeed = 6
InitialState = On
```

**Sub-worlds, portals and named player entries.** A world can have extra *sub-worlds* (a cellar, a
cave...) numbered `1`, `2`... (`0` is the main world). A sub-world is only an object grid and its
definitions, in the main world's folder: `{World}/{n}/{World}_{n}_objects.txt` and
`{World}_{n}_objects.ini`. Settings, palette, materials, sounds and sprites come from the main
world; a sub-world has no art layers. Its object sections are its own (so it needs its own `Player`
section and so on).

A *portal* (`Kind = Portal`) sends the player to another world when they step into it. It is
passable, stays in place and can be used again: it fires when the player starts overlapping it, and
not again until they have left it. Any asset can be its visuals (a hatch, a door).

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
| `CollectSound` | A typed collectable or throwable is picked up. An untyped collectable is inert. |
| `UseSound` | A key is used on a gate, a healing container heals the player, a portable light toggles on or off, a throwable is thrown, or thrust equipment starts firing. |
| `DropSound` | A container is successfully dropped with Action2; blocked drops and automatic depletion drops are silent. |
| `HitSound` | A dynamic object or throwable physically impacts a surface, object or world edge, at or above 1 cell/second closing speed. |
| `OperateSound` | A switch is operated, or a linked gate, device, flow zone or kinematic object is operated by a switch; a gate also plays it when operated by a key. Timers are silent. |
| `HurtSound` | The player or a killable hazard takes damage and survives. |
| `KillSound` | The player loses a life or a killable hazard is defeated. |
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
HurtSound = PlayerHurt
KillSound = PlayerKill

[Creature]
Kind = DynamicHazard
HurtSound = HazardHurt
KillSound = HazardKill

[Ring]
Kind = Collectable
Type = Ring
CollectSound = RingPickup
```

**`Damage` on hazards.** Optional, on any `*Hazard` placement: the share of a full health bar one
hit removes (default 1, a whole bar, so the player loses a life at once). For example `Damage = 0.2`
takes a fifth of the bar and `Damage = 0.5` half of it. A hit costing the last of the bar costs one
life. `Damage = 0` makes the hazard harmless: touching it does nothing (no sound, no effect), though
a killable one can still be squashed or hit.

**`KillImpactSpeed` on killable hazards.** Optional, on any `*Hazard` placement with `Killable =
true`: the minimum downward speed (cells per second, relative to the hazard) at which the player
landing on top squashes it (default 5). A gentler touch from above - stepping or resting onto it -
is an ordinary hit instead. For example `KillImpactSpeed = 0` makes any touch from above a squash,
even standing on it; a high value requires a long fall.

**`Health`, `HurtEffectClip`, `HurtSound` and `RecoverySeconds` on killable hazards.** Optional, on
any `*Hazard` placement with `Killable = true`. A killable hazard has health, just like the player:
`Health` (more than 0, default 1) is how much hurt it takes before it is defeated. Each squash takes
the player's `StompDamage` (default 1) and each thrown object hit takes that object's `Damage`. A
hit it survives plays `HurtEffectClip` (a clip on the hazard's own sprite, following it) and
`HurtSound`, and gives it a short safe moment (`RecoverySeconds`, default `0.5`) in which it cannot
be hurt again - it keeps moving and can still hurt the player meanwhile. When its health runs out it
is defeated for good: `KillSound` plays and its `EffectClip` stays behind when `EffectPersists =
true`. A squashed hazard that survives bounces the player off. With the defaults one squash defeats
it.

```ini
[Snake]
Asset = Snake
Kind = DynamicHazard
Killable = true
Health = 2              ; Two squashes, or four thrown stones of Damage 0.5
HurtEffectClip = hurt   ; Glows over it when it is hurt but survives
HurtSound = HazardHurt
RecoverySeconds = 0.3   ; Can be hit again after 0.3 seconds
KillSound = HazardKill
```

**Throwable objects (`Kind = ThrowableObject`).** A loose object the player can pick up and throw.
It behaves like a `DynamicObject` (falls, bounces by its material, settles) and is solid by default.
Walking into it picks it up into the gear named by its required `Gear` key - but only when that gear
is listed in `Global/Settings.ini` `[Gear]` (see §4.4); otherwise it is just a loose object. Action1
throws the carried item (when no switch or gate is next to the player) from the side the player last
faced. In flight it hurts a killable hazard it hits fast enough and cannot be picked up; once it
settles it can be picked up again, unless it is single-use. While it lies loose, moving hazards pass
through it without pushing it.

| Key | Meaning |
|---|---|
| `Gear` | Required. The gear it is carried as |
| `Damage` | How much of a hazard's `Health` one hit takes (default 0.5) |
| `HitSpeed` | Minimum speed, cells/second, at which a thrown object damages a killable hazard (default 5); independent of `HitSound` |
| `Reusable` | `true` (default): can be picked up again after landing. `false`: used up on its first hazard hit or when it lands |
| `ThrowSpeed` | Throw speed in cells/second, before the player's own speed is added (default 20) |
| `ThrowAngle` | Throw angle in degrees above horizontal (default 30) |
| `HitSound` | Played for each solid physical impact at a normal closing speed of at least 1 cell/second, including loose objects and world edges |
| `CollectSound` | Played when it is picked up |
| `UseSound` | Played when it is thrown |
| `EffectClip` | Played where a single-use object is used up (e.g. a splat) |

Passable static objects, including passable hazards, do not produce a physical impact sound. A
passable killable hazard can still take damage and play its own `HurtSound` or `KillSound`. Tiny
resting contacts below the impact threshold stay silent.

```ini
[Stone]
Asset = Stone
Clip = small
Kind = ThrowableObject
Gear = Stone
Damage = 0.5
Restitution = 0.4      ; A few small hops before it settles
HitSound = ThrowableHit
CollectSound = ThrowablePickup
UseSound = ThrowableUse
```

The `Player` section may additionally override its own "muscle power" and target speeds, the same
"force gain converging toward a target speed" concept that `DynamicHazard`'s
`PatrolForceMultiplierX`/`PatrolCruiseSpeedX` expose for a patrolling hazard: `MotorForceMultiplier`
(a number, default `22`) scales how strongly the player speeds up toward (and slows down to) its
target speed in any movement - walking, crawling, climbing, hanging and swimming;
`WalkSpeed`/`CrawlSpeed` (cells/second, default `12`/`6`) are the target ground speeds while
standing/walking vs. crouched/crawling, respectively. All three keys are optional and independent of
one another:

```ini
[Player]
Asset = Player
Clip = walk_idle
Kind = Player
MotorForceMultiplier = 30
WalkSpeed = 16
CrawlSpeed = 8
```

A player placement may optionally set `AllowedMovement` to a comma-separated list of `Walk`,
`Crawl`, `Jump`, `Climb`, `Hang`, `Clamber` and `Swim`. Without it all movements are allowed;
equipment may restrict the list further. For example, `AllowedMovement = Walk` permits walking
but disables jumping and the other movement controls.

**Fall damage.** Landing too hard on anything that is not a hazard hurts the player a little.
`FallDamage` (0 to 1 of the health bar, default `0.2`) is how much a hard landing costs, and
`FallDamageImpactSpeed` (cells/second, default about `28.3`, the speed of a 10-cell drop at normal
gravity) is the landing speed from which it hurts. Because it is a landing speed rather than a
height, the player can drop further safely in lower gravity, and water slowing a fall makes it safer
too. An ordinary jump never lands hard enough. Landing on a hazard never counts as a fall: that is a
squash or a hazard hit instead. This also applies right after the world starts or after losing a
life, so place the player (and checkpoints) on or just above the floor. `FallDamage = 0` or
`FallDamageImpactSpeed = Infinity` turns fall damage off:

```ini
[Player]
Asset = Player
Clip = walk_idle
Kind = Player
FallDamage = 0.25
FallDamageImpactSpeed = 30
```

**Safe moment after a hit.** `RecoverySeconds` (default `1`) is how long the player cannot be hurt
by hazards or hard landings after surviving either. Killable hazards have the same key with their own
default (see above), so each can be tuned separately.

```ini
[Player]
Asset = Player
Clip = walk_idle
Kind = Player
RecoverySeconds = 1.5
```

**Squash strength.** `StompDamage` (default `1`) is how much of a killable hazard's `Health` one
squash takes.

The `Player` section asset) for specific situations: `HurtEffectClip` plays when the player takes
non-fatal damage (a hazard hit or a hard landing; a fatal hit shows only `DiedEffectClip`),
`CheckpointReachedEffectClip` plays when the player reaches a `Checkpoint`,
`WorldEndReachedEffectClip` plays when the player reaches a `WorldEnd`, `DiedEffectClip` plays when
the player loses a life, and `HealedEffectClip` plays when a healing container restores the player's
health, and `PortalEnteredEffectClip` plays when the player steps into a `Portal`, with
`PortalEnteredSound` naming a sound played then (the move to the target world waits a moment for it;
with no clip there is no wait), and `PortalArrivedEffectClip` plays when the player arrives through
a portal (play is frozen briefly meanwhile; `PortalArrivedSound` names a sound played then). Use the
reverse of the enter clip for a matching pair. All are optional (no effect if omitted).

Any object type may also override its spawned body's material and/or color away from what its sprite
asset would otherwise resolve to on its own (its `DefaultMaterial`, and `DefaultForegroundColor`/
`DefaultBackgroundColor`/per-cell `_foregroundcolors.txt`/`_backgroundcolors.txt` respectively — see
§2.3-§2.4). This lets one sprite asset be placed multiple times with different physical/visual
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
  `Material`/`Friction`/`Density` (see the `DynamicObject` example earlier in this section).
- **`Density`** — likewise overrides the resolved material's density outright, independent of
  `Material`/`Friction`/`Restitution` (e.g. a body whose effective density differs from its shared
  material's for just this one type, or changes per-instance/at runtime — think water that's been
  heated). Feeds into this body's mass (`Density * width * height` of its starting shape, a simple
  2D-volume proxy that stays the same when the body changes pose — see docs/Decisions.md) the same
  way the material's own density normally would. There is no separate `Mass` override key — a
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

Any non-`Player` object type may also set `Passable`, `Climbable`, and/or `Hangable` (each default
`false`, except `Passable` which defaults to `true` for `Kind =
StaticHazard`/`KinematicHazard`/`Collectable`/`Switch`/`FlowZone`) to control how it interacts with
moving bodies, independent of its `Kind`:

- **`Passable`** — if `true`, the object never blocks movement even though it is otherwise solid
  terrain (e.g. a wall type used as a world design "secret passage"). These kinds default to `true`
  because a hazard is meant to be walked into and a collectable is picked up on contact.
- **`Climbable`** — if `true`, the player can climb straight up/down while overlapping this object,
  holding on by grip: the object's material affects how well the hands hold (a very slippery one
  makes the player slide). The player grabs on by holding Up or Down while touching it, and while
  climbing without Left/Right held is gently pulled toward its horizontal centre. Usually paired
  with `Passable = true` so the object doesn't also block horizontal movement. Use it on upright
  objects (a vertical ladder, vertical pipe or hanging rope).
- **`ClimbStyle`** (optional, only with `Climbable = true`) - which pose the player shows while
  climbing this object: `Climb` (default, ladder-style) or `Shimmy` (pole-style, for pipes, ropes
  and vines). Purely visual; climbing behaves identically. The style of the object grabbed first is
  kept for the whole climb. A sprite without a `Shimmy` pose shows `Climb` instead. An unknown
  value, or `ClimbStyle` without `Climbable`, is a load error.
- **`Hangable`** — if `true`, the player can hang from and move laterally along this object, held by
  grip in the same way as `Climbable`. The player grabs on by holding Up while touching it with
  their hands at its level (rising up to it or falling past it); without Up they pass through.
  Usually paired with `Passable = true` for the same reason as `Climbable`. Use it on lying-flat
  objects (a horizontal pipe, ladder or stretched rope).
- **`ConveyorDirection`** / **`ConveyorSpeed`** — give the object a moving surface while the object
  itself stays in place, like a conveyor or a rope (horizontal or vertical). `ConveyorDirection` is
  `Left`, `Right`, `Up` or `Down`; `ConveyorSpeed` is in cells/second (default `3`). Setting either
  key makes the surface move: a speed without a direction takes the direction from the clip name
  ending in `_left`, `_right`, `_up` or `_down`. Anything holding on, or standing, crawling or
  resting on top, is carried along at that speed (a walking player can walk with or against it, in
  which case both movements add up). When the surface carries the player past the end of the object,
  the player simply lets go and falls - place a floor or ledge there if they should land somewhere.
  Only objects that stay in place or follow a fixed path (`StaticObject`, `StaticHazard`,
  `KinematicObject`, `KinematicHazard`, and the like) can have a moving surface; setting either key
  on a `DynamicObject` or `DynamicHazard` is a load error.

```ini
[Ladder]
Asset = Ladder
Clip = vertical
Kind = StaticObject
Passable = true
Climbable = true

[HangingPipe]
Asset = Pipe
Clip = horizontal
Kind = StaticObject
Passable = true
Hangable = true

[VerticalConveyor]
Asset = Conveyor
Clip = vertical_up
Kind = StaticObject
Passable = true
Climbable = true
ConveyorDirection = Up
ConveyorSpeed = 3
```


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

A `BackgroundDecoration` or `ForegroundDecoration` placement is purely visual artwork: scenery such
as a distant building, an ornament, a hanging plant or a pillar in front of the scene. It is drawn,
animated, darkened and lit like any other object and can give off light from its asset's light mask,
but it never blocks, carries, hurts, switches or is picked up, and costs nothing in physics.

```ini
[DistantTower]
Asset = Tower
Clip = ruined
Kind = BackgroundDecoration

[HangingVines]
Asset = Vines
Kind = ForegroundDecoration
Span = 6
```

A decoration accepts only these keys: `Kind`, `Asset`, `Clip`, `Span`, the component keys
`StartAsset`/`StartClip`/`EndAsset`/`EndClip`, the materials-only keys
`Material`/`Width`/`Height`/`Character`, `ForegroundColor`, `BackgroundColor`, `DimLight` and
`LightColor`. Any other key (for example `Passable`, `Climbable`, `Link` or an effect clip) is a
load error. Use a `StaticObject` (with `Passable = true` when it should not block) for scenery that
needs to switch, be climbed or take part in physics.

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

Within the same step, a later placement in the grid (further down, or further right on the same row)
is drawn over an earlier one. An object keeps its place in this order when it changes how it moves,
such as a dropped item or a defeated hazard.

## 4. Global files

### 4.1 `Global/ColorPalette.ini`

Defines the shared color palette referenced by every `_foregroundcolors.txt`/
`_backgroundcolors.txt` file across all sprites and worlds, and by every
`DefaultForegroundColor`/`DefaultBackgroundColor`/`ForegroundColor`/ `BackgroundColor` key elsewhere
in the format. One `[Colors]` section, each key a single-character code (`0`-`9` plus `A`-`Z`, 36
possible codes) mapping to a `#RRGGBB` hex value, e.g.:

```ini
[Colors]
0 = #000000 ; Absolute Black
3 = #FFFFFF ; Pure White
L = #992200 ; Fiery Crimson / Magma Base
```

A world's own `ColorPalette.ini` (if present) is merged over this file per the Global/World fallback
rule in §1.1. **If a world-local `ColorPalette.ini` redefines what an existing code means, it should
be paired with a world-local `MaterialLibrary.ini`** for any material whose `ForegroundColor`/
`BackgroundColor` (see §4.3) depends on that code — otherwise that material's default color silently
resolves against the unrelated global meaning of that same code rather than the world's own
repurposed one.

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
  `<Name>Light`. Green always colors the World Complete box, Amber the exit confirmation box and Red
  the Game Over box.

Each message box (World Complete, Game Over, exit confirmation) opens with a shrinking ripple drawn
in its light tint at the front and its dark tint trailing, then the box keeps glowing through its
dark, normal and light tints while the message stays in its normal tint. The optional interface
backdrop appears only behind the final box, not the ripple.

### 4.3 `Global/MaterialLibrary.ini`

Defines the shared material library, referenced by `DefaultMaterial` in any `settings.ini` and by a
placement's `Material` key. A material name that is not defined here (globally or in the world's own
`MaterialLibrary.ini`) is a world load error naming the offending placement, so typos are caught
immediately.

The file is grouped into things you move through (e.g. air, water), building materials used without
a sprite, materials for specific objects, and living things. Each creature gets its own material, so
it weighs the same wherever it is placed. Materials only ever used underneath a sprite need no
`Character`, and need a color only where that sprite leaves cells uncolored.

```ini
[Glass]
Density = 2.5
Friction = 0.4
Restitution = 0.5
Hardness = 9
ForegroundColor = J
BackgroundColor = I
Character = ░

[Rubber]
Density = 1.1
Friction = 0.9
Restitution = 0.85
Hardness = 1
ForegroundColor = 2
Character = ▓

[Steel]
Density = 7.8
Friction = 0.3
Restitution = 0.6
Hardness = 10
ForegroundColor = U
BackgroundColor = S
Character = ▒

[Air]
Density = 0.0012
Friction = 0.0
Restitution = 0.0
ForegroundColor = J
Character = ' '

[Water]
Density = 1.0
Friction = 0.05
Restitution = 0.0
Viscosity = 0.15
ForegroundColor = I
BackgroundColor = H
Character = ~
```

Fields:
- **Density** — relative mass per world-cell "volume"; drives mass and buoyancy.
- **Friction** — grip coefficient; `0` = frictionless, `1` = very grippy (values above `1` are
  allowed for extra-grippy surfaces). Two touching materials use the square root of their two values
  multiplied together.
- **Restitution** — bounciness; `0` = no bounce, `1` = perfectly elastic. Describes how much energy
  this material gives back when it is the one squashed on impact; very gentle impacts never bounce.
  Values above `1` can add energy to a bounce, depending on both materials.
- **Hardness** (optional, defaults to `1`) — impact stiffness on a smooth `1` = medium (rubber, a
  creature's body), `10` = very hard (stone, steel). When two materials collide, the softer one's
  Restitution counts more (each side weighted by `1 / Hardness`), so a rubber ball bounces well on
  concrete and a little less on wood. A placement may override it with its own `Hardness` key.
- **Viscosity** (optional, defaults to `0`) — quadratic-drag coefficient applied continuously to any
  body immersed in this material as its ambient medium (see §3's `IMediumAffected` discussion in
  docs/Structure.md and docs/Decisions.md); `0` = no resistance, higher values resist motion more
  strongly, and much more strongly the faster a body moves through it (force scales with velocity
  squared, the physically accurate model for fluid drag at ordinary speeds). The resulting force is
  also scaled by the immersed body's own frontal area (its `Size.Y` for horizontal drag, `Size.X`
  for vertical drag - the 2D analog of cross-sectional area), so a bigger body of a given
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

Game-wide defaults that apply unless overridden by a more specific `settings.ini`: `[Layout]
EmptyChar` (default empty-cell marker for every grid file) and `[Physics] Gravity` (default gravity,
in cells per second squared, for any world that sets none). The `[Sound]` section is described in
§4.5.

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
- **`FontWidthPixels`/`FontHeightPixels`** — mandatory; the final on-screen cell size (in pixels)
  used to render one character, normally an integer multiple of the font's own documented native
  size (e.g. the bundled font is natively 8x16, so 16/32 here gives a 2x zoomed-in look) — a
  deliberately non-uniform pair can squeeze/stretch the font in one direction if ever desired. There
  is no separate scale key: a browser's text-measuring API cannot reliably report a true bitmap
  font's real native pixel size (a browser may only rasterize/measure such a font precisely at
  specific sizes), so rather than an unreliable auto-detect plus a scale multiplier, the final size
  is supplied directly. `GameLoop.StartAsync` throws if either key is missing.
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

- Each is a whole hour from `0` to `23` (defaults as shown), on the player's own clock, and they
  must be in this ascending order. Night lasts past midnight until dawn. A world with only day and
  night versions switches to day halfway through dawn and to night halfway through dusk (rounded
  down to the whole hour; `7` and `19` with the defaults). The version is chosen when a world starts
  and stays for the rest of that visit. Any other key, or an invalid hour, stops a world with a
  parallax strip from loading.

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
a keyboard layout that labels it differently. Common letter, digit, arrow, function, modifier, punctuation, navigation and numpad
codes are supported. Browser and operating-system shortcuts may intercept some keys.

WASD and the arrows always move, Space always jumps, and Tab always opens the gear ring, in addition
to the selected preset's bindings. Action1 operates switches and key gates, uses healing gear,
toggles portable lights, throws selected gear, and activates held thrust equipment. Action2 drops a
selected resource item, whether refillable or not. Each effective key must belong to only one
gameplay function; Escape is reserved for cancel/exit. Q is available for a preset to use. Enter
always confirms menus, even if a preset assigns it to a movement direction or the gear wheel; use
the other movement keys for menu navigation in that case. Page Up/Down select interface colors on
world selection regardless of their preset bindings, but retain those bindings during gameplay and
in other menus. While the gear ring is open, number-row and numpad keys select slots directly and
take priority over simultaneous movement keys; avoid
assigning them to gear-wheel navigation if both functions are needed there. F and O remain
development shortcuts and are not reserved; assigning either will also toggle its debug overlay.
Invalid presets fail loading with an error identifying the setting.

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
switches that gear off everywhere. A `ThrowableObject` names its gear with its `Gear` key and can
only be picked up when that gear is listed here; keys use the gear named `Key`, while each container
names its slot with `Gear`. Action1 throws selected gear, unlocks a matching gate when `Key` is
selected, uses selected healing gear when the player is hurt, toggles an equipped light on a fresh
press, or activates equipped thrust while held. Action2 drops a selected resource item, refillable
or not. Holding `Tab` opens the gear ring with every listed gear in the order listed here;
Left/Right moves the highlight, or press `1`-`9` for slots 1-9 (on the number row or numpad).
Numbers without a corresponding slot do nothing; additional slots remain reachable with Left/Right.
Releasing `Tab` confirms the highlighted slot; Escape cancels. The first slot is selected at the
start of a game.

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

`AllowedMovement` is a comma-separated allow-list of `Walk`, `Crawl`, `Jump`, `Climb`, `Hang`,
`Clamber` and `Swim`. Jump permits initiating ground, grip and wall jumps; falling remains possible
even without it. Selecting a populated item in an incompatible movement is refused with a sound; an
empty selection imposes no restrictions. If an item is picked up while its empty slot is selected in
an incompatible movement, it becomes equipped once the player returns to a compatible one. Optional
`PlayerArtwork` selects a lowercase artwork family (letters, digits or underscores). Its player-art
folder uses the equipment sprite's final asset-name segment, preserving casing: for example,
`Equipment/AirPack` with `PlayerArtwork = airpack` uses the playable-character asset's `AirPack`
folder. Files use the character asset's stem and the clip pattern `{family}_{movement}_{facing}`:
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
horizontally on the player, including blank columns. Use compact world artwork so the visible item
is centered too. For example, a one-column glyph followed by two blank columns will appear left of
center when dropped. Keep the padding needed to align held gear with the player's hands in the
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
full capacity, which travels with that item between worlds:

```ini
[Resource]
Capacity = 100
Display = Percent
ResourceType = Fuel
EmptyClip = empty

[Capability.Thrust]
Acceleration = 50
ConsumptionPerSecond = 5
```

`Capacity` is a positive finite number in units appropriate to the item. `Display` controls the
selected item's gear-box label: `Count` (the default) shows the number of items, `Percent` shows the
remaining percentage of this item, and `Amount` shows its remaining resource to two decimal places.
The gear ring shows the item count, followed by the same percentage or amount in parentheses when an
item is held. `Count` shows no additional resource value; an empty slot shows `x0`. `ResourceType`
identifies a refillable resource such as Fuel or Ammo and matches a supply's `ResourceType`; omit it
for a non-refillable item, automatically dropped when depleted by use. For example, a non-refillable
item can use:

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
usual facing padding and sprite-wide `[Light] OffsetX/Y` apply. A container starts off and full;
capacity divided by consumption gives seconds of light. Action1 toggles it once per press, after
switch/gate interactions; holding or releasing the key has no effect. Optional `UseSound` plays on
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
- **`Vibrato`** (optional) — wobble in Hz, for a warbly arcade feel (or a watery texture on
  `Noise`).

A sound that isn't defined is simply silent - there is no fallback, so a world can be made
completely silent.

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

## 5. Design rationale summary

- **Everything is a grid of parallel text-file layers**
  (characters/foregroundcolors/backgroundcolors) plus one `.ini` for metadata — sprites, world
  backgrounds, and object placement all follow this consistent authoring shape.
- **Object placement never overwrites visual art.** The placement grid is a separate file from the
  background grid, avoiding the classic "special character eats a cell that could otherwise hold
  background art" problem.
- **Optional layers fall back to `settings.ini` defaults.** Omitting an optional color layer file
  simply falls back to the default value from `settings.ini`; a material can be selected per
  placement, initial clip, or asset.
