# ASCII Hero — Game design

## Vision

AsciiHero is a retro browser-based platform game that looks and feels like an animated
ASCII/text-mode game, while providing smooth, modern movement and scrolling. The game should feel
deliberately constrained by ASCII aesthetics, not like a pixel-art game with ASCII characters placed
on top.

## Visual style

- Pure ASCII/text-mode visual language.
- Monospaced glyphs form the game world (e.g. `@`, `#`, `█`, `░`, `│`, `─`).
- Colour is part of the ASCII visual language. Each cell's foreground and background use
  single-character colour codes (`0-9` and `A-Z`) from a shared palette, keeping the look consistent
  and the assets readable (see [AssetFormat.md](AssetFormat.md)).
- The visual grid is a rendering concept only — it does not restrict movement or physics (see
  [Architecture.md](Architecture.md#coordinate-system)).
- Lighting preserves the character-grid aesthetic, allowing half-character transitions without pixel
  blur or snapped movement. Open gates admit daylight; lamps and flames can add a coloured glow.
  Torches have a softer glow than brighter lamps.
- Sprites and worlds are authored as plain-text ASCII assets; see [AssetFormat.md](AssetFormat.md)
  for the file format reference.
- Subtle idle animation, such as occasional blinking, can bring characters and objects to life.

## Gameplay

- **Movement.** Responsive 2D platforming combines walking, jumping, climbing, hanging, crawling and
  swimming. Movement stays smooth and continuous rather than stepping between character cells;
  carried equipment can restrict which movements are available.
- **Gravity and jumping.** Jumps retain lateral motion, including motion inherited from a support.
  An airborne player can push away from a nearby solid wall; wall grip limits the upward component,
  while slippery climbing and hanging grips weaken push-offs.
- **Platforms and collision.** Solid terrain supports the player and blocks passage, while moving
  platforms carry riders. Surface grip affects footing and movement, making slippery surfaces and
  movable objects part of the platforming challenge.
- **Attacking hazards.** Some patrolling walkers and fliers chase a nearby player beyond their normal
  route, then return after the player escapes. Climbing can evade walkers; fliers can pursue vertically.
- **Camera and scrolling.** The camera follows movement smoothly in both horizontal and vertical
  directions. Continuous scrolling preserves the sense of motion through the world without snapping
  to the character grid.
- **JetPack.** One refillable pack can be carried; holding Action1 fires it and Action2 drops it. It
  remains recoverable and equipped when empty. Carrying it allows walking and climbing, but not
  jumping, crawling, hanging, clambering or swimming.
- **Portable torch.** One torch can be carried, with limited, refillable oil. Action1 toggles it;
  Action2 drops it, retaining its lit state. Selecting other gear switches it off without
  automatically relighting it later. Empty torches remain carried, and pauses do not consume oil.
  Carrying it allows walking, jumping and climbing/shimmying only.
- **Flashlight.** One flashlight can be carried, with a directional beam and limited battery charge
  replenished by battery pickups. It shares the torch's toggle/drop controls, selection behaviour
  and movement restrictions, providing an alternative to flame lighting.
- **Health pack.** One non-refillable pack can be carried; it spends only the healing needed and
  drops automatically when depleted. Empty packs can be picked up and moved, or swapped for usable
  ones; empty JetPacks can likewise be swapped for usable packs.
- **Power-ups.** Invincibility briefly protects against hazards and hard landings, speed boosts
  double sustained movement speeds, and high jump increases jump push-offs. Each normally lasts
  eight seconds, with a player glow matching the pickup's colors.
- **Completion medals.** Your score earns you a Bronze, Silver or Gold medal when you finish a
  world. Each world can set its own score targets. If you don't reach Bronze, there is no medal.
  The completion-screen medal is animated.
- **Saved progress.** World selection marks each completed world with its spinning best medal, or
  a checkmark if it has no medal, even when completed with zero points. The selected world's high
  score is shown when positive or when a medal was earned. Scores from completed and failed runs count;
  abandoned runs do not. End screens announce an improved high score. Progress and the chosen interface
  color and control preset are saved in browser local storage when available.
- **Timed worlds.** A world can have a countdown timer: reach the finish flag before time runs out.
  The clock glows and ticks during the last 10 seconds. The timer keeps running after you lose a
  life and when you enter a sub-world, but pauses in the gear and exit menus. If time runs out,
  the run ends with a "Time's Up!" screen.
- **Climbing and hanging.** Grippable objects can move or have running surfaces that carry the
  player along. Reaching the end of a running surface releases the grip and the player falls, rather
  than automatically dismounting onto nearby terrain.

## Experience goals

- Retro computer/terminal aesthetic.
- Smooth, responsive controls.
- Clear visual hierarchy.
- Strong sense of movement despite the text-based rendering.
- Consistent ASCII aesthetic throughout the game.
