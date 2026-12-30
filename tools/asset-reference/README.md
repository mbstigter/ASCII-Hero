# ASCII Hero — Asset reference pages

Manual maintenance tools for `SpriteLibrary.htm`, `MaterialLibrary.htm`, `ColorPalette.htm`,
`SoundLibrary.htm` and `InterfaceColors.htm` in `ASCII Hero\ASCII
Hero.Client\wwwroot\Assets\Global`. The generated pages are checked into the repository; these tools
are not part of the game build, runtime, or deployment pipeline.

## Refresh

Requires Python 3.10 or newer; generation uses only the standard library. From the repository root:

```powershell
python tools\asset-reference\generate_sprite_library.py
python tools\asset-reference\generate_material_library.py
python tools\asset-reference\generate_color_palette.py
python tools\asset-reference\generate_sound_library.py
python tools\asset-reference\generate_interface_colors.py
```

All pages embed the same bundled WebPlus IBM VGA 8x16 font, using the `SpriteVGA` CSS alias for
branding and game samples, with system-font explanatory text. They are self-contained: opening a
page from disk requires no server, font download or INI fetch. All use the same `Date:` format and
green VGA header. Shared font, date and JSON helpers live in `reference_page.py`; the sound and
interface samplers share `reference-page.css`. Shared backdrop controls live in
`reference-backdrops.js` and affect sprite and material previews only. Regenerate those two pages
after changing the backdrop script, and all five after changing the bundled font. Backdrops use
palette colors Black (0), Charcoal (1), Dark green (C), and Dark red (K).

Paths are resolved relative to each script, so the commands also work from another working directory
when invoked with the correct script path.

The app's `wwwroot\favicon.svg` is the source for its multi-size ICO (16–256px) and 512px PNG. After
changing it, run `python tools\asset-reference\generate_favicon.py` to regenerate both files. This
separate tool requires Playwright and Microsoft Edge, like the browser checks below; the
reference-page generators still use only Python's standard library.

- Run the sprite generator after changing artwork, sprite settings, materials, palette colors,
  interface defaults or the bundled VGA font. It embeds the current global artwork, resolved colors
  and font, and updates the snapshot date.
- When adding, renaming or removing a sprite, update `categories` in `generate_sprite_library.py`.
  Uncatalogued assets fail generation rather than silently disappearing. Main character-layer clips
  are discovered automatically; the exclusion rules omit carried poses, HUD icons and transient
  effects. Player rows run Walk, Jump, Crawl, Hang, Clamber, Climb, then Swim. Player and creature
  directional families run left, idle, right, down, up, omitting directions that do not exist. Climb
  and shimmy each run down, idle, up. Preview canvases retain a fixed size across frames so changes
  in frame width do not shift artwork. Style variants run default, industrial, classical, then
  ancient; buttons and levers show off/on within each style. Torch and flashlight previews run off,
  on, empty. Flashlight off, on and empty each cycle world clips left → idle → right → idle, without
  switching state, using Animate previews or manual frame stepping. Source clip/frame provenance is
  embedded for verification. Authored frame timing is retained; static flashlight facings use a
  one-second dwell, making a four-second cycle. Three unique frames (left, idle, right) use PingPong
  playback, revisiting idle on the return journey as a presentation-only cycle.
  Empty placeholder clips are omitted. The jetpack's inactive and firing idle carried clips replace
  its default preview; firing uses its authored animation. Ladder previews repeat the horizontal and
  vertical tiles to the ancient variants' 8-by-2 and 3-by-8 bounds for easy comparison. Rope and chain
  clips repeat to six cells along their tile axis; the vertical vine preview repeats to six cells tall,
  as do laser beams along their firing direction. These are preview-only extensions; game assets remain
  unchanged. Pipe and door artwork is shown at an eight-cell span; hatch and platform artwork
  at seven cells, with the platform's fixed ends retained;
  spike previews repeat to three cells along their surface. Gate closed/open previews use the
  first/last frames of their motion clips.
- Edit `sprite-library-template.htm` for sprite page layout, branding or controls; do not hand-edit
  the generated sprite page. Category selection describes artwork, not whether an object is
  hazardous.
- The sprite reference is global-only. It uses clip material defaults before asset defaults, but
  does not show world palette overrides or placement-specific colors. Authored `_light.txt` masks
  (including Invincibility, Torch, WallLamp, Flashlight on and the four LightBar `on_` facings)
  brighten an isolated canvas backdrop using white screen compositing at half mask strength;
  artwork is drawn afterward so glow never washes out its
  colors. This illustrates intensity, not world darkness removal, moving-cell coverage, occlusion or
  placement light tint/dimming. Masks and artwork share the authored frame index and timing; static
  lamp artwork stays static even while its authored mask changes. Off/empty states have no light.
  Digits 0 and 1–9 mean 100% and 10–90%; masks must match artwork frame counts. Invalid digits,
  offsets and smoothing settings fail generation. Sprite-wide `[Light] OffsetX/Y` are applied, and a
  clip's own `[Light.{clip}] OffsetX/Y` overrides them per axis; the
  `VerticalSmoothing` facing list selects the exact upper/lower half-cell 75/25 filter, including
  its fade fringe, without pixel blur. Fixed bounds contain artwork and glow across every
  frame/facing, while dimension labels still describe artwork only and zoom stays pixelated. The
  ancient gate/pipe material selection is an explicit authoring choice in the generator.
- The LightBar preview is stretched (`LIGHT_BAR_CELLS` in the generator) to six bar cells wide
  (horizontal) or three tall (vertical), not counting the one-cell end caps. The glow mask repeats
  its middle column/row to match, as in the game. Previews are ordered as an off/on pair per facing
  (down, up, left, right).
- The palette updater reads colors and descriptions from `[Colors]` and its inline comments in
  `ColorPalette.ini`. It replaces the swatch cards and refreshes the `Date:` line, preserving the
  rest of the header and styling. All pages show their most recent generation date. Edit
  `ColorPalette.htm` directly for layout changes. Keep four columns on desktop so each family of
  four tints occupies one row; narrower screens use two or one column. Existing text contrast is
  preserved for unchanged swatches; changed/new colors receive contrasting black or white labels.
- The material generator reads every section of `MaterialLibrary.ini`, resolving its colors through
  `ColorPalette.ini`. Materials with a Character have horizontal (12 by 1 cell) and vertical (2 by 6
  cells) samples; sprite-only materials list their properties without inventing artwork. Water tiles
  the authored WaterSurface still and vertical_down clips, with a plain blue layer below or beside
  the edge. Animate previews uses each clip's authored frame timing. Edit
  `material-library-template.htm` and regenerate after material, WaterSurface artwork/settings,
  palette or interface-default changes.
- Sprite palette changes affect SpriteLibrary, MaterialLibrary and ColorPalette, including the two
  libraries' backdrop choices: run those three generators.
- The sound generator reads every sound and the `; --- Category ---` headings from
  `SoundLibrary.ini`, omitting parenthetical qualifiers in displayed categories, plus the `[Sound]`
  master volume from `Settings.ini`. Category buttons filter the list. It embeds the current game
  `wwwroot\js\audio.js` inside an isolated sampler wrapper rather than maintaining a second
  synthesizer. Regenerate after changing any of those sources. Playback uses authored volume times
  game master volume times the preview level. There is no autoplay; Stop, page hide and leaving the
  page dispose playback. The workbench edits waveform, pitch, duration, volume, attack and vibrato
  in memory only. Its graphs are schematic; noise varies on each playback, as in the game.
- The interface generator reads themes and defaults from `InterfaceColors.ini`. Its menu/HUD mockup
  uses the selected theme; message examples keep the game's fixed Green/Amber/Red uses. Optional
  glow follows the 0.2-second Dark/Normal/Light/Normal cycle. The opening ripple is not simulated.
  Theme changes do not alter INI files. World overrides are outside these global references.
- For the sound and interface samplers, edit `sound-library-template.htm` or
  `interface-colors-template.htm`, then regenerate; do not hand-edit their output.

Review the resulting HTML changes and open the pages in a browser before committing. Do not run the
verification scripts with Python's `-O` option, which disables assertions.

## Optional browser verification

The verification scripts require the Python `playwright` package and an installed Microsoft Edge
browser. Generation itself does not need these. If the package is missing, install it into your
preferred development environment:

```powershell
python -m pip install playwright
```

Then run:

```powershell
python tools\asset-reference\verify_sprite_library.py
python tools\asset-reference\verify_material_library.py
python tools\asset-reference\verify_reference_branding.py
python tools\asset-reference\verify_reference_samplers.py
```

Checks cover current sprite inventory, rendered previews, material properties, exact
horizontal/vertical sample dimensions, plain blue water interiors, offline font loading, frame
stepping, animation, category/search filters, zoom, backdrop, mobile layout, source-matched masks
and colors, malformed-mask rejection, glow bounds and intensity, synchronized flame/mask frames,
separate flashlight off/on facing cycles, matching branding, palette colors, interface swatches and
default/fixed themes, glow, source-matched sounds, actual Web Audio output, pitch ramps, noise
filtering, volume scaling, stop/reset and workbench validity. The sampler check verifies all five
embedded fonts byte-for-byte against the bundled font. Inventory counts are computed from the
current assets rather than a fixed snapshot. These are browser smoke checks, not a substitute for
the game tests or a visual review of new artwork.
