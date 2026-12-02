# ASCII Hero — Game design

## Vision

AsciiHero is a retro browser-based platform game that looks and feels like an
animated ASCII/text-mode game, while providing smooth, modern movement and
scrolling. The game should feel deliberately constrained by ASCII aesthetics,
not like a pixel-art game with ASCII characters placed on top.

## Visual style

- Pure ASCII/text-mode visual language.
- Monospaced glyphs form the game world (e.g. `@`, `#`, `█`, `░`, `│`, `─`).
- Colour is part of the ASCII visual language. Each cell's foreground/background
  colour is a single-character code (`0-9` plus `A-Z`, 36 possible codes)
  looked up in a shared palette (`ColorPalette.ini`, see
  [AssetFormat.md](AssetFormat.md)). Codes are allocated mnemonically and
  added as needed rather than filled in
  sequentially — only as many as are actually used need to be defined.
- The visual grid is a rendering concept only — it does not restrict movement
  or physics (see [Architecture.md](Architecture.md#coordinate-system)).
- Lighting is uniform within each world character cell. Angled beams and moving lights
  blend partial coverage into neighbouring cells, keeping the ASCII texture without snapping movement.
  Open gates admit daylight, reducing darkness without adding glow or exceeding daylight on their own.
  Emitted sprite light also removes darkness and adds glow, white by default or tinted per placement;
  overlapping colors blend by strength. Oil torches use 50% dimming for a softer flame, leaving room for brighter lamps.
- Sprites and worlds are authored as plain-text ASCII assets; see
  [AssetFormat.md](AssetFormat.md) for the file format reference.
- Idle characters/objects are not required to be perfectly static: a clip may
  define multiple frames purely for subtle animation (e.g. the player
  occasionally blinking while standing still), reusing the same frame
  mechanism also used for static shape variants (see
  [AssetFormat.md](AssetFormat.md#21-layers)).

## Gameplay

- 2D platforming with responsive player movement.
- Gravity and jumping. An airborne player can press Jump against or very close to a
  solid wall to push away; wall grip limits the upward component. Ground, climbable
  and hangable jumps retain existing lateral motion, and slippery climbable/hangable
  grips limit push-off strength.
- Platform collision.
- Smooth horizontal and vertical camera scrolling.
- One JetPack can be carried and fired by holding Action1. The shipped JetPack is refillable:
  fuel supplies refill it, and it remains equipped when empty. Action2 drops it, leaving a recoverable
  pack when fueled or a grey shell when empty. The equipped player can walk and climb but cannot jump,
  crawl, hang, clamber or swim; the player can still fall and be affected by water.
- One portable torch can be carried, with two minutes of refillable oil. Action1 toggles it;
  Action2 drops it, keeping it lit and consuming oil if it was on. Selecting another gear item
  switches it off; selecting it again does not relight it. Empty torches remain carried.
  Walking, jumping and climbing/shimmying are allowed; crawling, hanging, clambering and swimming
  are not, including when empty. The torch is in front while upright (including idle) or jumping,
  behind while climbing/shimmying. Pauses do not consume oil.
- One health pack can be carried; it spends only the healing needed. The shipped pack is
  non-refillable and drops automatically when depleted. Empty packs can be picked up and moved,
  or swapped for a usable pack; empty JetPacks can likewise be swapped for usable ones.
- Climbables and hangables can move (along a path), and can have a running
  surface (horizontal or vertical, like a conveyor). The player holds on by grip and is
  carried along. When a running surface carries the player past its end, the grip simply
  ends and the player falls - there is no automatic dismount; worlds place a
  floor or ledge at the end where a landing is intended.
- Stacks of movable objects cost substantially less once they have come to rest. While the
  player (or anything else that keeps moving) stands on a stack, the whole stack
  is simulated every step, so keep stacks the player can stand on small - a few
  objects rather than a large pile.

## Experience goals

- Retro computer/terminal aesthetic.
- Smooth, responsive controls.
- Clear visual hierarchy.
- Strong sense of movement despite the text-based rendering.
- Consistent ASCII aesthetic throughout the game.

## Planned / future work

- **Chase behavior for `DynamicHazard`.** Patrol (grounded and flying) is done; a
  hazard that chases the player is still to design.
- **Enhance sprites**, especially Crawl and Clamber, which currently feel
  underdeveloped compared to Walk/Hang - consider adding a third animation
  frame for these (and other) animated clips.
