# ASCII Hero — Architecture

This guide explains the boundaries and principles behind the game. For component locations and
runtime flows, see [program structure](Structure.md); for the reasoning behind specific choices,
see [decisions](Decisions.md).

## Host and browser boundary

The local host is a Blazor Web App; the interactive game runs in the WebAssembly client. The
published standalone client is a static site. Blazor hosts the page, but component rendering is not
the game loop: browser animation frames drive the loop independently.

C# owns the world, rules and rendering decisions. Small browser adapters provide Canvas drawing,
keyboard events, animation-frame scheduling, audio and local storage. This boundary keeps game
logic testable without a browser and avoids putting gameplay rules into JavaScript.

## World coordinates

Positions, velocities and collision geometry use continuous world coordinates measured in character
cells. The grid defines the artwork and authoring units; it does not constrain physics or movement
to whole cells. A camera transforms world positions to screen pixels, so both movement and scrolling
can remain smooth. Interface elements are instead positioned in screen space.

The camera follows the occupied bounds of an explicit world target using a dead zone. It stays within
larger world bounds; when a world is smaller than the viewport on an axis, it centers that world on that axis.

## Simulation and interactions

The loop advances physics and collision in fixed steps. It estimates dynamic-body travel from
current velocity and gravity to choose substeps; kinematic velocity is not part of that estimate.
The substep count is capped, so this reduces tunneling rather than guaranteeing its absence.
Collision identifies contacts; interaction code applies outcomes such as damage and pickups.
Removals are queued and applied after each physics substep or after an action that can queue one,
outside the iteration that triggered them.

Bodies expose capabilities used by shared systems for movement, contacts, hazards and collection.
World bodies share `World2D.Objects`; systems select participants by capability rather than
keeping separate lists for each object category. Pure decorations are stored separately. Collision
shapes are built from non-empty parts of the active collision frame, not simply from rectangular
artwork bounds. A collector can pick up a collectable; an arbitrary moving body cannot. Effects are
visual bodies without physics or interaction capabilities.

Materials supply physical properties; placements can override them. A body's mass is calculated
from density and the bounds of its spawn collision shape and stays fixed when its pose changes.
Current collision bounds determine drag and tipping leverage without counting empty canvas padding.
Forces such as gravity, motor and patrol forces, buoyancy and drag contribute to moving bodies. The ambient medium is air
unless a qualifying overlapping medium takes precedence; buoyancy and drag scale with the fraction
of the body's collision area overlapping the selected medium. The player's walking and gripping
motors are limited by available friction, and jumps apply impulses relative to their support.

Collision response uses both bodies' properties. Friction combines as a geometric mean; restitution
is weighted toward the softer body and suppressed for gentle resting contacts. Collision impulses
and position corrections account for both bodies' masses, while contact friction is limited by the
normal impulse. Static, dynamic and kinematic motion have different roles: moving platforms follow
their own paths without being pushed by collisions, but their velocity affects contacts with riders.
World edges clamp dynamic bodies as a safety net; they are not physical surfaces with material or
friction. Kinematic bodies do not use that boundary check and can move beyond the world.

## Drawing, light and sound

The renderer turns world state into positioned glyphs and draws them on Canvas using the bundled
bitmap font and configured cell dimensions. World lighting is composited over the world and below
the interface. Lighting areas, sprite emission and gate daylight contribute differently; sources can
be occluded by world objects. Light contributions are resolved on the world-cell grid, with optional
vertical half-cell smoothing, before the camera transform. The interface uses screen-space widgets
and its own backdrop rather than inheriting world darkness. Lighting is visual and does not change
collision geometry.

Input crosses the browser boundary as keyboard state. The browser forwards physical key codes and
character-producing keys separately: gameplay bindings use physical codes, while Easter egg code
entry uses characters. Gameplay reads game-oriented input rather than DOM events. An isolated
browser touch overlay emits the active preset's physical codes through the same callbacks on
touch-capable devices, without changing game rules or input state. Touch layout is a saved interface
choice independent of keyboard bindings.

Sound definitions are data-driven. Gameplay queues sound names, and the audio adapter plays the
resolved definitions. For authoring details, see the [asset format](AssetFormat.md).

## Assets and saved progress

The world catalog is an authored list, not a directory scan. A world identifier can include nested
folders beneath `Assets/Worlds`; the final folder name supplies its file prefix. Easter eggs use the
same loader without appearing in world selection. A world loads its settings, layout, sprites and
shared libraries from text assets. World-local sprite settings select a local sprite; world-local
palette, material and sound entries override matching global entries. Asset numbers are parsed using
invariant culture, so their decimal notation is independent of the player's locale. Exact file and
fallback rules belong in the [asset format](AssetFormat.md).

The active world and its sub-worlds hold the current run. World-selection progress and interface
choices can be saved in browser storage when available; they are separate from that transient world
state. See the [developer guide](DeveloperGuide.md) for local setup, tests and Release performance.

## Dependencies

Prefer built-in .NET and Blazor APIs. Introduce a game engine, framework or package only when a
concrete need justifies it.
