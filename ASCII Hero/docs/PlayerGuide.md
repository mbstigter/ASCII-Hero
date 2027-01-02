# ASCII Hero — Player guide

## Choosing a world

After the opening animation, use Left/Right or A/D to choose a world. Up/Down or W/S changes the
control preset; Page Up/Down changes the interface color. Press Enter or Space to start. Your chosen
preset and color are saved when browser local storage is available.

## Controls

| Action | Retro (default) | Modern | GTA |
|---|---|---|---|
| Move, climb, crouch | Arrow keys | W A S D | W A S D |
| Jump | Z | Space | Space |
| Action1: interact, use gear or throw | X | J | E |
| Action2: drop selected resource gear | C | K | Q |
| Gear ring | Tab | Tab | Tab |

Arrow keys and WASD also move in every preset; Space also jumps and Tab is always a gear-ring key.
Key bindings in the table are the shipped defaults and can be changed by game settings.

Hold Tab to open the gear ring and pause play. Choose a slot with Left/Right or keys 1–9, then
release Tab to select it. If the equipment cannot be used in your current pose, the previous
selection remains active; try again from a compatible pose. Escape cancels the selection. The ring
is unavailable in worlds that hide the HUD or have no gear slots. During play, Escape opens the exit
confirmation; Escape again cancels it. Enter or a confirm key accepts a menu or prompt.

### Touch controls

Touch-capable tablets show a transparent overlay aligned with the game canvas. Hold or slide on the
faint D-pad for eight-way movement; four arrows surround its neutral centre and it fades in while
touched. The opposite side has a diamond of buttons: `Gear` at the top, `Jump` at the bottom,
`1` (Action1) on the right, and `2` (Action2) on the left. Hold Gear and use the D-pad to choose,
then release Gear to select. `Esc` in the top corner pauses with the existing exit prompt;
tap it again to resume. Jump or Action1 confirms menus. Multiple controls can be held simultaneously.

Tap `⇄` to swap sides. The D-pad starts on the left; the choice is saved independently of the keyboard
preset. Controls follow whichever preset is selected, with Jump separate from both actions. The first
touch gesture also activates audio when the browser requires it. Keyboard controls remain available.

## Getting around

Walk and jump between platforms, and watch for ladders, ropes and other surfaces you can grab. On
the ground, press Down to crouch and crawl, then Up to stand. Hold Up or Down while touching a
climbable surface to climb; stand up first if you are crawling. Hold Up as your hands reach a
hangable surface to catch it, then move sideways along it.

While hanging, press Up again to pull into a compact clamber pose. Press Down to return to a full
hang; press Down again to let go. From a full hang, Jump also pushes you away. You can jump off a
climbable surface or away from a nearby solid wall while airborne. Use the directional keys to swim
in water. Some surfaces are slippery, so grip can vary.

Some hazards can be defeated by landing on them hard enough or hitting them with a thrown object;
others cannot. A gentle landing on a dangerous enemy can hurt, so look for a safe way past if you
are unsure.

## Health, lives and score

Hazards and hard landings can reduce health. A surviving hit gives a short safe moment; losing all
health costs a life. If lives remain, the hero respawns with full health at the latest checkpoint in
the current world or sub-world. Without one, respawning uses the starting point or most recent portal
arrival point in that area. Respawning does not itself grant an extra safe window.

Diamonds add one point and rings add five. Rings also count toward an extra life: by default, every
25 rings add one life and reset the ring counter to zero. A world can change that threshold. Rings
are kept across respawns. An extra life does not restore health; when configured, an effect and sound
celebrate the reward.

Finish a world to earn a medal based on score. The default thresholds are 10 points for Bronze,
50 for Silver and 100 for Gold; worlds can set different thresholds. Below Bronze, a completion
has no medal.

Some worlds have a countdown. Losing a life or travelling through a portal does not reset it; the
gear ring and exit confirmation pause it. The clock gives a visual and audible warning in the last
ten seconds. When time runs out, the run ends.

## Gear and pickups

Select gear in the ring before using it. Action1 tries a nearby switch first, then a matching key
gate, before using or throwing the selected item. Action2 drops selected resource gear.

- Select the Key slot and press Action1 beside a matching locked gate to open or close it. The key
  is not consumed.
- Walk into a throwable to pick it up, then select its gear slot and press Action1 to throw it. Some
  can be picked up again after landing; others are single-use.
- A health pack restores missing health. Unused healing stays in the pack; a depleted pack drops.
  You can pick up a pack even when your health is full.
- Hold Action1 to fire a carried JetPack. It can be refilled with matching fuel and remains carried
  when empty.
- Action1 toggles a carried torch or flashlight. Selecting another item switches the light off;
  selecting it again does not relight it automatically. Matching supplies refill it. A light left on
  keeps shining when dropped, until its resource runs out.
- Invincibility protects against hazard and fall damage; speed and high-jump pickups improve movement
  and jumping. They normally last eight seconds, though a world can change this. Power-ups pause with
  gameplay, travel with you through portals and clear on respawn.

A usable item can replace an empty carried item in the same slot. Matching supplies refill carried
equipment even when another slot is selected; supplies stay in the world until there is room for
them. Dropped items remain where you leave them when you travel between areas of the same world.

Carrying equipment can restrict movement: a JetPack allows walking and climbing but not jumping,
crawling, hanging, clambering or swimming. A carried torch or flashlight also allows jumping, but not
crawling, hanging, clambering or swimming.

## Saved progress

When browser storage is available, the game remembers interface settings, completed worlds, high
scores and best earned medals. A completed world without a medal is marked with a checkmark. Scores
from completed and failed runs count toward the high score; abandoning a run does not.

Progress is stored locally for this site and browser profile, not in an online account. Clearing the
site's stored data removes it; another browser or profile has its own progress. Open game tabs do
not synchronize their in-memory progress, so use one tab at a time to avoid overwriting newer saves.

## Easter eggs

Three Easter eggs offer playful surprises made with the game engine. After the opening animation,
try typing an answer in uppercase on the world-selection screen:

- A red-and-white ball bouncing across a blue grid. Which computer made it famous?
- An arcade pioneer whose emblem resembles a three-pronged mountain. What was its name?
- A paddle, a ball and a wall of bricks. What must you do to escape?
