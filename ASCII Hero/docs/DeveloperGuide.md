# ASCII Hero — Developer guide

ASCII Hero combines character-based rendering with a continuous 2D physics simulation. World
positions and collision geometry are not restricted to the character grid; gravity, friction,
collisions and buoyancy make the engine useful for physical scenes as well as platform gameplay.
The simulation and game logic are independent of Blazor component rendering.

## Prerequisites and local run

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then clone and run the repository:

```powershell
git clone https://github.com/mbstigter/ASCII-Hero.git
cd ASCII-Hero
dotnet run --project "ASCII Hero\ASCII Hero"
```

Alternatively, open `ASCII Hero.slnx` in Visual Studio and launch the host project. In development,
the host opens Edge in app mode if it finds Edge in a standard Windows installation location. If no
window opens, navigate to the local URL printed by the host. The automatic launch uses a separate
browser profile, so its saved progress is independent of your usual Edge profile.

Run the tests from the repository root:

```powershell
dotnet test "ASCII Hero.slnx"
```

## Where to go next

- [Architecture](Architecture.md) explains the major boundaries and invariants.
- [Program structure](Structure.md) points to components and runtime flows.
- [Decisions](Decisions.md) explains selected decisions and their rationale.
- [World-building guide](WorldBuildingGuide.md) covers authoring game content without C#.

## Debug keys

These development shortcuts need an uppercase letter, so hold Shift or turn on Caps Lock:

| Key | Effect |
| --- | --- |
| `F` | Shows or hides the frame rate. |
| `O` | Shows or hides the object count. |
| `P` | Switches to the world's next parallax variant, if it has several, and briefly shows its name. |

## Release performance

F5 and `dotnet run` use interpreted WebAssembly; `dotnet publish` produces the ahead-of-time compiled
build. Use the published Release build to assess frame rate rather than a debug run. The
**Release (AOT)** Visual Studio launch profile invokes `tools\Run-ReleaseLocal.ps1`, which publishes
and serves the standalone game under its expected base path.

You can also run the script from the repository root with `.\tools\Run-ReleaseLocal.ps1`. It creates
the asset manifest, serves the game at `http://127.0.0.1:8090/ASCII-Hero/` and opens an Edge app
window sized for the default game canvas. The Release launcher uses its own Edge profile, so its
saved progress is separate from other profiles; close its windows before relaunching if Edge does
not apply the window size. The window needs enough screen space at the current display scaling.
Check the frame rate with the `F` [debug key](#debug-keys). Press Ctrl+C in the script window to
stop the server. Use `-SkipPublish` only when the previous publish is still current. Publishing
requires the WebAssembly workload; if it is missing, restore the workload as directed by the publish
error.

The standalone build expects the `/ASCII-Hero/` base path, so serving it at the server root is not
equivalent. Browser security settings can also affect performance: if the hosted build is slow in
Edge but not locally or in another browser, check whether Enhanced Security is disabling JIT for the
site before drawing conclusions about game performance.

## Versioning and releases

The client project's `Version` property is in `ASCII Hero\ASCII Hero.Client\ASCII Hero.Client.csproj`.
For a meaningful batch of features or gameplay changes, increment the minor version; use a patch
increment for fixes and small refinements. A milestone can be tagged on its merged commit and
accompanied by brief GitHub release notes.

## Reference pages

The interactive asset catalogs are generated from the source assets. For their generators and
verification tools, see the [asset-reference maintenance guide](../../tools/asset-reference/README.md).
