# ASCII Hero — World design tips

A good world is more than a collection of objects: it gives players room to understand what they
can do, recover from mistakes, and discover a route through it. These suggestions are a starting
point. For your first layout, see the [world-building guide](WorldBuildingGuide.md); for exact
settings, see [game object options](GameObjectOptions.md).

## Choose the shape of your world

Start by sketching a route from the player's starting point to the finish. Think about what the
player should notice, where the main challenges belong, and where there is room to pause or explore.
You can build a world around a journey in one direction, a series of connected rooms, or a mixture
of routes.

A **horizontal world** suits a journey across varied terrain: try stretches of ground, gaps and
platforms, moving platforms, horizontal ropes or conveyors, and hazards that patrol along the
route. Change the rhythm with safer stretches between encounters, and leave room to see and approach
jumps.

A **vertical world** can make climbing or descending the main adventure. Ladders, vertical ropes,
stacked platforms and moving platforms can connect different heights; hanging routes or flying
hazards can add variety. Give the player safe places to rest and a way to recover from a missed
grab or fall where appropriate. Test the descent as carefully as the climb: a long fall can hurt,
and a route that is easy to climb is not necessarily easy to descend.

Neither shape needs to use only those objects. A largely horizontal world can have a tower or an
underground room, and a vertical one can open into wider areas. Try the route in the game to see
what is visible as the camera follows the player; avoid relying on an important landing or turn
being obvious before it comes into view.

## Give the player a clear goal

For a world intended to be completed, place a reachable `WorldEnd` collectable, usually shown as a
finish flag. The player completes the world by touching it, so put it beyond the intended challenges
and where it cannot be reached accidentally from an earlier part of the route. Make it visible or
use scenery and a trail of rewards to help players find it. Leave optional rewards and routes
accessible before the finish: touching it ends the run.

A playerless demonstration or a world deliberately designed without an ending is an exception;
the game does not require every world to have a finish. For placement details, see
[WorldEnd options](GameObjectOptions.md#105-worldend).

## Start safely and use checkpoints

Place the player and checkpoints on or just above solid ground, away from hazards and world edges.
Test the starting position in a fresh run, and reach each checkpoint and lose a life to test the
respawn. There is no automatic protection after respawning, so a long fall or nearby hazard can hurt
the player again immediately.

Consider checkpoints after a significant section or before a difficult challenge, so a mistake does
not require repeating too much. Leave enough safe space at each one to get oriented and continue.
The checkpoint's placement sets the respawn height and aligns with the player's occupied left edge;
it is collected when reached, so make sure it is easy to touch on the intended route. A later
checkpoint in the same world or sub-world replaces the previous one there. Each area keeps its own
checkpoint during the run; if none has been reached in an area, respawning uses its starting position
or latest portal arrival point. Test these routes after travelling between areas. See
[checkpoint options](GameObjectOptions.md#104-checkpoint).

## Make jumps and falls fair

Give players room to approach and land on each platform. Try jumps from the intended approach, and
provide a way back after a missed jump unless falling is meant to be the challenge. Air steering is
limited, so the direction and speed of the run-up matter. Height and horizontal distance trade off:
a jump that is comfortable across a level gap may not reach a higher ledge. Changes to gravity,
surfaces or player movement settings also change what is possible.

As a rough starting point, the default ground-jump speed of 22 cells per second and gravity of 40
cells per second squared give an ideal rise of about 6 cells. With no air resistance and a constant
horizontal speed equal to the default walking speed of 12 cells per second, the same ideal jump
travels about 13 cells horizontally before returning to its starting height. These are trajectory
estimates, not guaranteed platform or gap sizes: take-off position, air control, collision shapes
and moving supports all matter. Play-test the actual jump and leave a margin for error.

For larger descents, consider steps, ladders or ropes instead of requiring a damaging fall. With
normal gravity, the default fall-damage threshold corresponds to the impact speed of an ideal
10-cell drop from rest. It is speed at landing, not drop height, that matters: a jump, moving
platform or water can change the result. Test the actual approach and landing.

For a springy landing, try a static object with `Material = Rubber`, `Hardness = 0.1` and
`Restitution = 1.2`. Test the height and landing: even a bouncy surface does not guarantee safety
from a hard fall.

## Make movement readable

The shared player uses a five-column, three-row canvas. Its current upright artwork occupies three
columns and three rows; its crawl artwork has two occupied rows. Allow at least that much headroom
for the intended pose, and test the actual approach: artwork, equipment restrictions or animation
can change what fits.

Test climbing and hanging routes with the materials you chose: slippery surfaces affect grip. If a
ladder or rope should lead to a ledge, make sure the player can reach and leave it at both ends.
Running surfaces can carry the player beyond their ends, releasing their grip rather than placing
them on a ledge; provide a safe landing where appropriate. Test moving climbables at the ends of
their travel too, including places where scenery could squeeze the player. The shared industrial
ladder clips still use Wood by default; set `Material = Steel` if you want steel physics as well as
a metal appearance.

Try the route with the gear the player is expected to carry. Equipment can restrict movement; the
[player guide](PlayerGuide.md) explains the shipped items. Allow enough space to use or drop gear
where needed.

## Shape rewards and challenges

If you want an extra life to be earnable, place at least as many reachable rings as the world's
`[World] RingsPerLife` setting: the default is 25. Place more if you want multiple rewards to be
possible. A ring adds five points to the score and a diamond adds one. The default bronze, silver
and gold medal thresholds are 10, 50 and 100 points; you can change them with `BronzeScore`,
`SilverScore` and `GoldScore` in the world's settings. Check that the intended medals are reachable
along your routes before the player reaches the finish.

For a timed world, set `Timer` under `[World]` in the world's settings, for example `Timer = 02:30`
for two minutes and thirty seconds. Give players enough time for exploration and recovery, not just
a perfect direct run. Losing a life or travelling through a portal does not refill the timer; the
gear and exit menus pause it.

When designing an encounter with a pursuing hazard, don't rely on a wall to hide the player: the
hazard detects by distance, not line of sight. Test escape routes and what happens when the hazard
reaches an obstacle; its [object options](GameObjectOptions.md#76-dynamichazard-flying) describe
how pursuit works.

## Connect objects thoughtfully

Use distinct lock names for gates that should require different keys across a world and its
sub-worlds: carried keys travel through portals. Test gates and switches in both states. Consider
whether the player can be trapped or block a closing gate, and whether every linked target can
change state when expected. Only the player operates switches; enemies cannot trigger them.

For resource gear, place supplies where players can make use of them. A supply remains in the world
when no matching carried item has room. If a physical pickup should fall and settle, choose dynamic
motion and give it a safe place to land; see [resource gear and supplies](GameObjectOptions.md#108-resource-gear-and-supplies).

## Build and test the scene

A marker normally places an object's top-left anchor, with its footprint extending right and down.
For ordinary animation that needs to appear to grow left or upward, leave space in its full-size
frames. Gates have an additional `OpenDirection` option for anchoring leftward or upward expansion;
see [gate options](GameObjectOptions.md#41-gate-opened-by-a-key). Check moving or expanding
objects in every state.

For scenery, the shared `Tree` asset has `small`, `medium`, `large` and `round` canopy shapes in
green and brown. Choose a clip such as `small_green` or `small_brown`, and place it as
`BackgroundDecoration` to let the player walk in front. `Span` changes the total height by
extending the trunk, not the canopy; place taller trees higher so their trunks meet the ground. The
minimum spans for those four shapes are 5, 6, 7 and 8 cells, respectively.

For repeatable pieces, `Span` is the total length in cells. If the artwork has fixed ends, subtract
their lengths to find the space filled by the repeating middle. A space that is not a multiple of
the repeat unit ends with a partial unit, so choose a suitable span when a complete-looking end
matters. The [sprite library](https://mbstigter.github.io/ASCII-Hero/Assets/Global/SpriteLibrary.htm)
helps you browse the published artwork, but some previews are stretched and may not show the source
unit's dimensions. Check the selected clip's artwork and layout settings in your own assets when
sizing a repeat, and match a conveyor's or current's visible direction to its configured movement.
The [asset format](AssetFormat.md#25-tileable-assets) explains spans and reusable components.

The tables below show the source units of a few shared pieces. Dimensions are in columns × rows;
`Span` sets the finished width for horizontal pieces and the finished height for vertical pieces.
Display proportions are width:height for the whole cell rectangle, not necessarily the visible
artwork. They assume the included default font and display settings, where each cell is twice as tall
as it is wide. Different font or cell-size settings can change these proportions.

### Horizontal repeats

| Asset | Clip | Unit: columns × rows | Display proportions |
|---|---|---:|---:|
| Still rope | `horizontal` | 2 × 1 | 1:1 |
| Running rope | `horizontal_left`, `horizontal_right` | 3 × 1 | 3:2 |
| Ladder | `horizontal` | 2 × 2 | 1:2 |
| Pipe | `horizontal` | 2 × 1 | 1:1 |
| Conveyor | `horizontal_left`, `horizontal_right` | 3 × 1 | 3:2 |
| Laser | `left`, `right` | 3 × 1 | 3:2 |
| Portal | `horizontal` | 4 × 1 | 2:1 |
| Fan | `horizontal_off_up`, `horizontal_on_up`, `horizontal_off_down`, `horizontal_on_down` | 7 × 3 | 7:6 |
| Floor | `ancient` | 8 × 1 | 4:1 |
| Water surface | `still` | 2 × 1 | 1:1 |
| Water surface | `horizontal_left`, `horizontal_right` | 3 × 1 | 3:2 |

### Vertical repeats

| Asset | Clip | Unit: columns × rows | Display proportions |
|---|---|---:|---:|
| Still rope | `vertical` | 1 × 2 | 1:4 |
| Running rope | `vertical_up`, `vertical_down` | 1 × 3 | 1:6 |
| Vine | `vertical` | 1 × 2 | 1:4 |
| Ladder | `vertical` | 3 × 1 | 3:2 |
| Pipe | `vertical` | 1 × 1 | 1:2 |
| Conveyor | `vertical_up`, `vertical_down` | 3 × 3 | 1:2 |
| Laser | `up`, `down` | 1 × 3 | 1:6 |
| Portal | `vertical` | 2 × 2 | 1:2 |
| Fan | `vertical_off_left`, `vertical_on_left`, `vertical_off_right`, `vertical_on_right` | 4 × 5 | 2:5 |
| Wall | `ancient` | 2 × 2 | 1:2 |
| Column | `ancient` | 3 × 1 | 3:2 |
| Water surface (waterfall) | `vertical_down` | 1 × 3 | 1:6 |

For example, `Span = 12` fits four complete 3-column running-rope units; `Span = 10` ends with
one column of a fourth. The water surface and waterfall clips all belong to `WaterSurface`. These
are shared asset dimensions, not a complete catalog: other clips and world-local replacements can
differ.

When stacking movable objects, keep each object's center over its support. An overhanging object
can tip and slide off; an object bridging two supports can remain balanced. Test enemies near
platform edges too, or use `PatrolStayOnPlatform` where appropriate.

While playing, press `O` to toggle the live object-count overlay. Press `P` to cycle through a
world's loaded parallax variants when previewing them; this is a temporary development shortcut.
For frame-rate measurements, use the Release build described in the
[developer guide](DeveloperGuide.md#release-performance).

Work in small sections and play through the whole route after each significant change. Test missed
jumps, checkpoints, alternate paths, gates, equipment, and the finish—not just the ideal run.
