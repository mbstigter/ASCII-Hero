# ASCII Hero — World-building guide

Worlds are made from editable text files; you do not need to write C# to arrange objects or tune a
world. Behind the character artwork, continuous 2D physics lets objects fall, float, bounce and
interact according to their materials. The grid is a way to author and display a world, not a limit
on movement. You can experiment with physical scenes as well as build platform games.

This guide introduces the workflow. For exact rules and settings, use the
[asset format reference](AssetFormat.md) and [object options](GameObjectOptions.md).

## Get set up

To edit and play-test a world, clone the repository and run the game locally. Follow the
[local setup instructions](DeveloperGuide.md#prerequisites-and-local-run); no C# knowledge is needed
for world building.

## Find the files

Under `ASCII Hero\ASCII Hero.Client\wwwroot\Assets`, `Global` contains shared assets and `Worlds`
contains the worlds. Each world's folder contains files whose names start with that world's name.
The ordered selection list is `Global\Worlds.ini`.

The essential pair is `{World}_objects.txt`, a character grid of placement markers, and
`{World}_objects.ini`, which maps each marker to an object definition. `{World}_settings.ini`
supplies world-level choices. Background, foreground and parallax artwork can be supplied
separately; they are visual layers, not solid terrain.

## Make a small world

Let's put together a flat stretch of ground with a player and a finish flag. The example below uses
the name `Demo`.

1. Create a `Demo` folder under `Worlds`. Its files will use the same name as their prefix.
2. Save `Demo_settings.ini` as:

   ```ini
   [World]
   Title = Demo

   [Layout]
   EmptyChar = '.'
   ```

3. Save `Demo_objects.ini` as:

   ```ini
   [ObjectCodes]
   P = Player
   F = Floor
   E = Finish

   [Player]
   Kind = Player
   Asset = Player
   Clip = walk_idle

   [Floor]
   Kind = StaticObject
   Material = Sand
   Width = 24
   Height = 1

   [Finish]
   Kind = Collectable
   Type = WorldEnd
   Asset = WorldEnd
   Clip = default
   ```

4. Save `Demo_objects.txt` as the following grid. Each dot is an empty cell; each letter is one
   object's top-left anchor. The grid's widest row and row count determine the world size.

   ```text
   ........................
   ........................
   .................E......
   ........................
   .P......................
   ........................
   ........................
   F.......................
   ```

5. Add `Demo` to the comma-separated `[Worlds] Order` in `Global\Worlds.ini`, keeping the existing
   names. Start or reload the game, choose Demo and try reaching the finish. If loading fails, check
   the browser console for the error, and check file names, section names and markers.

Keep a backup before editing shared files. The floor is one wide object: the marker is placed only
once, not repeated across its width. Player and finish sprites extend down and right from their
markers.

## Develop the layout

Add a mapping in `[ObjectCodes]`, define the matching section, then put its marker in the grid. Give
an object a different code and section when one instance needs different settings. The
[object options](GameObjectOptions.md) explain the available kinds and keys;
[world design tips](WorldDesignTips.md) cover spacing and playability.

Use the interactive [sprite](https://mbstigter.github.io/ASCII-Hero/Assets/Global/SpriteLibrary.htm),
[material](https://mbstigter.github.io/ASCII-Hero/Assets/Global/MaterialLibrary.htm),
[palette](https://mbstigter.github.io/ASCII-Hero/Assets/Global/ColorPalette.htm),
[sound](https://mbstigter.github.io/ASCII-Hero/Assets/Global/SoundLibrary.htm) and
[interface color](https://mbstigter.github.io/ASCII-Hero/Assets/Global/InterfaceColors.htm)
references to explore the shared assets.

## Add atmosphere and variety

- Use background and foreground art for scenery, or visual decoration objects for reusable animated
  or light-emitting details. An optional parallax layer can add a distant sky; it can animate, drift
  and have time-of-day variants. See [world files](AssetFormat.md#3-world-files) and
  [decorations](GameObjectOptions.md#12-backgrounddecoration-and-foregrounddecoration).
- Give surfaces and objects different materials to change grip, bounce or buoyancy. Lighting areas,
  sprite lights and gate daylight can shape the mood; see [materials](AssetFormat.md#43-globalmateriallibraryini)
  and [lighting areas](AssetFormat.md#35-lighting-areas).
- Connect rooms using portals, and use switches to control gates, devices, flows or lighting. The
  [object options](GameObjectOptions.md) cover their placement and links.
- Reuse shared sprites and libraries or provide world-local overrides. Read the
  [override rules](AssetFormat.md#11-overridefallback-resolution) before adding them: a local
  sprite replaces the whole shared sprite, and a local material or sound replaces the entire
  matching definition.

Play-test from the starting point through to the finish, including missed jumps, checkpoints and
alternate routes. Reload after editing files so the game reads the changes.
