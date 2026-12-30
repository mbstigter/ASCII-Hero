# ASCII Hero

A retro browser platform game combining character-based artwork with continuous 2D physics. Its
text-mode look uses monospaced ASCII-inspired art and Unicode glyphs, brought to life with color,
animation, lighting and synthesized sound. Gravity, collisions, friction and buoyancy act independently
of the character grid, allowing smooth movement and scrolling. The engine is also suitable for
character-based 2D physics simulations.

**[Play ASCII Hero](https://mbstigter.github.io/ASCII-Hero/)**

![ASCII Hero gameplay screenshot](screenshot.png)

Choose a world with Left/Right and press Enter. With the default Retro controls, use the arrow keys to
move, `Z` to jump, `X` to interact or use gear, `C` to drop resource gear, and hold `Tab` to choose
gear.

## Explore and create

Cross moving platforms and running ropes, swim, avoid or defeat enemies, and use keys and switches
to find your way. Materials affect how objects move: surfaces can be slippery, and loose objects
can be pushed or stacked. Collect rings and diamonds, discover checkpoints and gear, and reach the
finish for a chance to earn a medal based on your score. Some worlds have a time limit.

Worlds and their artwork are made from editable text files. Arrange terrain, hazards and pickups,
connect devices, and use animation, lighting and sound to create an atmosphere. Reuse shared assets
or make your own; you do not need to write C# to build a world.

## Guides

- **Players:** [Player guide](ASCII%20Hero/docs/PlayerGuide.md) — controls, gear, scoring and gameplay.
- **World designers:** [World-building guide](ASCII%20Hero/docs/WorldBuildingGuide.md) — create a world and find the authoring references.
- **Developers:** [Developer guide](ASCII%20Hero/docs/DeveloperGuide.md) — run and test the game, and explore its architecture.

The game is built in C# and .NET using Blazor WebAssembly and Canvas.

## Asset showcases

Explore the interactive references for shared [sprites](https://mbstigter.github.io/ASCII-Hero/Assets/Global/SpriteLibrary.htm),
[materials](https://mbstigter.github.io/ASCII-Hero/Assets/Global/MaterialLibrary.htm),
[colors](https://mbstigter.github.io/ASCII-Hero/Assets/Global/ColorPalette.htm),
[sounds](https://mbstigter.github.io/ASCII-Hero/Assets/Global/SoundLibrary.htm) and
[interface colors](https://mbstigter.github.io/ASCII-Hero/Assets/Global/InterfaceColors.htm).

## Credits

ASCII Hero uses the WebPlus IBM VGA 8x16 bitmap font from The Ultimate Oldschool PC Font Pack
(CC BY-SA 4.0). See [third-party notices](ASCII%20Hero/ASCII%20Hero.Client/wwwroot/fonts/THIRD-PARTY-NOTICES.md).
