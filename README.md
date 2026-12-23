# ASCII Hero

A retro platform game made entirely of ASCII characters, running in your browser. Everything you see
is text, but the movement, physics and scrolling are smooth and modern.

**[Play it here](https://mbstigter.github.io/ASCII-Hero/)**

Built with C# and .NET 10 (Blazor WebAssembly). It needs no server, plugins or installs.

## What makes it different

- **Smooth, not blocky.** The character grid is only how the game is drawn. Movement and physics use
  continuous coordinates, so the hero walks, jumps, climbs, hangs and swims without snapping from
  cell to cell.
- **Real physics.** Materials with friction, restitution and mass; pushable crates and rolling
  balls; water, wind and flowing rivers; fall damage and squashable enemies.
- **Everything is plain text.** Sprites, worlds, colors, materials and sounds are `.txt` and `.ini`
  files you can edit in Notepad.
- **Rich world parts.** Moving platforms, conveyors, ropes, vines and ladders, doors and hatches,
  keys, buttons and levers, fans, lasers, enemies and collectables.
- **Light and darkness.** Dark rooms, switchable flickering lanterns, lights that move with objects,
  and daylight spilling through opening doors and hatches. All authored in plain text.
- **Synthesized sound.** Sound effects are generated from a text description, so there are no audio
  files.

## Controls

Choose a control preset with Up/Down or W/S on the world-selection screen. The choice lasts until
the page is reloaded.

| Action | Retro (default) | Modern | GTA |
|---|---|---|---|
| Move, climb, crouch | Arrow keys | `W` `A` `S` `D` | `W` `A` `S` `D` |
| Jump | `Z` | `Space` | `Space` |
| Action1 (interact/use gear, toggle lantern, hold for thrust) | `X` | `J` | `E` |
| Action2 (drop selected resource gear) | `C` | `K` | `Q` |
| Gear wheel | `Tab` | `Tab` | `Tab` |

Arrow keys, WASD, Space and Tab also work with every preset. `Enter` confirms menus, and `Escape`
opens the Exit Game prompt.

There may be a few hidden worlds for fans of retro games and computers. Try typing their names in
uppercase on the world-selection screen.

## Running it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
git clone https://github.com/mbstigter/ASCII-Hero.git
cd ASCII-Hero
dotnet run --project "ASCII Hero/ASCII Hero"
```

Or open `ASCII Hero.slnx` in Visual Studio and press F5. To run the tests:

```
dotnet test "ASCII Hero.slnx"
```

## Making your own worlds

Worlds are made of sprites, objects and settings in `ASCII Hero/ASCII Hero.Client/wwwroot/Assets`.
Start with the docs:

- [Features](ASCII%20Hero/docs/Features.md): a tour of what you can build
- [World design tips](ASCII%20Hero/docs/WorldDesignTips.md): sizes and distances that suit the hero
- [Asset format](ASCII%20Hero/docs/AssetFormat.md): the full file format reference

Explore the interactive asset references:

- [Sprite Library](https://mbstigter.github.io/ASCII-Hero/Assets/Global/SpriteLibrary.htm)
- [Material Library](https://mbstigter.github.io/ASCII-Hero/Assets/Global/MaterialLibrary.htm)
- [Color Palette](https://mbstigter.github.io/ASCII-Hero/Assets/Global/ColorPalette.htm)
- [Sound Library](https://mbstigter.github.io/ASCII-Hero/Assets/Global/SoundLibrary.htm)
- [Interface Colors](https://mbstigter.github.io/ASCII-Hero/Assets/Global/InterfaceColors.htm)

## For developers

- [Design](ASCII%20Hero/docs/Design.md): the game design
- [Architecture](ASCII%20Hero/docs/Architecture.md): how the engine is organized
- [Structure](ASCII%20Hero/docs/Structure.md): components and key flows
- [Decisions](ASCII%20Hero/docs/Decisions.md): the current design and architecture decisions

### Versioning and releases

The version is set in `ASCII Hero/ASCII Hero.Client/ASCII Hero.Client.csproj`. Increment the minor
version for a meaningful batch of features or gameplay changes, and the patch version for fixes and
small refinements. For a milestone, tag the merged commit (for example `v0.5.1`) and write brief
GitHub release notes.

## Credits

The game uses the WebPlus IBM VGA 8x16 bitmap font from The Ultimate Oldschool PC Font Pack (CC
BY-SA 4.0). See
[THIRD-PARTY-NOTICES.md](ASCII%20Hero/ASCII%20Hero.Client/wwwroot/fonts/THIRD-PARTY-NOTICES.md).
