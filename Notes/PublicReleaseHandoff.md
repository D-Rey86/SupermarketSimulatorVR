# First public release handoff

Last updated: September 23, 2026

## Objective for the next chat

Prepare and publish the first public release of Supermarket Simulator VR from
`master`. Treat the merged September 23 prerelease build as the feature-complete
runtime baseline. Release work should focus on packaging, installation and
troubleshooting instructions, licensing/attribution, version metadata, and one
final clean-install smoke test. Do not redesign verified controls or rendering
during release packaging.

## Verified release baseline

- Game: Supermarket Simulator `v1.6.0(223)`.
- Loader: BepInEx 6 IL2CPP.
- Operating system and graphics API: Windows 11, Direct3D 11.
- Tested GPU: NVIDIA RTX 5070 Ti. AMD remains untested.
- Tested headsets/runtime paths:
  - Galaxy XR through VirtualDesktopXR and SteamVR.
  - Quest 3 through Meta Link, VirtualDesktopXR, and SteamVR.
  - PSVR2 through SteamVR.
- The public version remains `0.1.0` unless the release preparation explicitly
  decides otherwise.
- The complete controller reference is
  `Docs/Supermarket Simulator VR Controls Guide.docx`. All nine pages were
  rendered and visually inspected after the final controls update.

## Accepted functionality

### Core VR presentation and interaction

- Native OpenXR stereo rendering through the Direct3D 11 bridge, with runtime
  eye-size selection, brightness, world scale, stereo separation, post-process
  AA, height adjustment, and UI placement/scale settings.
- Controller lasers, depth-tested endpoints, native center-reticle suppression,
  controller-driven menus, computer interaction, dropdown handling, scrolling,
  and a generated draggable VR keyboard.
- Main-menu return and save reload recover the gameplay binding and visible
  tools correctly.
- Loading-area markings, Storage sign, tablet, scanner, checkout, scale, and
  other world-space UI are visible in VR with normal depth occlusion.
- The noon-and-later silver-surface flicker is prevented by deferring stereo eye
  rendering out of reflection-only URP passes.

### Tools and physical actions

- Paper/order sheet follows the left controller and the active online-order bag
  follows the right controller using baked headset-calibrated poses.
- Tablet and active garbage bag follow the left controller using baked poses.
- Bat pose is baked for the right controller. Physical bat hits, sponge wiping
  with wall/window collision, and mop behavior are accepted.
- Paint cans can be discarded through the normal trash-can interaction.
- Temporary pose calibration controls and development hotkeys are absent.

### Online orders

- Order text is rendered on the paper at the paper surface.
- Right trigger grabs/adds items, confirms placement, picks up a placed bag, and
  discards it at a trash can. Left trigger removes items.
- X closes/tags, the grips swap pages, Y quick-press drops, and Y hold throws all
  without also dropping.
- B quick-press exits the tool. B hold cancels the order, and releasing a held B
  does not also invoke Back.
- After a bag is placed, ordinary register, computer, scale, light-switch, and
  world interaction is restored.
- Only the selected order paper is rendered when several orders exist.

### Vehicles

- Y enters/exits, A applies the handbrake, X refuels, right trigger accelerates,
  left trigger brakes/reverses, left stick provides fallback steering, and R3
  resets the vehicle.
- The unused vehicle map binding was removed so the normal pause path remains
  available.
- Holding both grips provides physical steering for the sedan, pickup, scooter,
  and bicycle. The sedan's distinct steering-wheel mesh follows hand rotation;
  the pickup's wheel remains static because it is part of a combined mesh.
- Sedan and pickup first-person and third-person modes are separate, default to
  first person, and use stable vehicle-relative camera poses. Separate sedan,
  pickup, and scooter offsets are available under the Vehicles settings tab.
- Physical Skateboard is enabled by default and can be disabled in Vehicles.
  A backward stroke while holding either grip propels the board, the left
  controller aim steers, A jumps, and trigger/stick controls remain fallbacks.

### Input refinements

- Holding Y for the Tool Wheel no longer toggles checkout counters; a short Y
  press performs the checkout action.
- Holding right trigger repeats checkout scanning after the initial delay.
- R3 quick-press accepts a pending wholesale offer; holding R3 opens the map.
- The online-order, checkout, map, Tool Wheel, vehicle, and pause ownership rules
  prevent a held control from firing its short-press action on release.

### Performance work

- Reused eye-pose arrays, controller UI scratch results, panel sorting state,
  canvas discovery collections, and per-panel capture restoration arrays.
- Cached stable held-tool roots, bat mesh/component data, URP camera components,
  and tablet/scanner/notebook panel metadata with explicit invalidation.
- Removed avoidable frame-loop global searches, delegate allocations, temporary
  captures, formatted diagnostic streams, and test instrumentation.
- These changes were headset-tested incrementally. They reduce avoidable work;
  no controlled FPS claim was measured.

## Runtime contents and packaging boundary

The managed project uses SDK default compile inclusion, so all `.cs` files under
`ModPlugin/SupermarketSimulatorVR`, including `VrPlayerAimSuppression.cs`, are
compiled into `SupermarketSimulatorVR.dll`. Tool poses, online-order poses,
vehicle camera defaults, generated settings UI, controller visuals, and the VR
keyboard require no external asset file.

The release still requires these three runtime files together:

1. `SupermarketSimulatorVR.dll` — managed BepInEx plugin.
2. `SupermarketSimulatorVR.OpenXR.dll` — native OpenXR/D3D11 bridge.
3. `openxr_loader.dll` — pinned Khronos OpenXR loader used by the bridge.

The two native DLLs cannot be embedded into the managed DLL without replacing
the established native loading design. Ship them beside the managed DLL in the
same BepInEx plugin folder. Do not ship the developer's generated configuration;
BepInEx creates it with the verified defaults on first launch.

The headset-tested installed native baseline should be used for the first
release unless native source changes and receives a new headset test:

- `SupermarketSimulatorVR.OpenXR.dll` SHA-256:
  `C87FED9C67FB4ADA160FB86A962F0B36647BC0962891BE7256AF62E937E06797`
- `openxr_loader.dll` SHA-256:
  `66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF`

A clean native rebuild on September 23 had the same image size and source but a
different PE timestamp and hash. It was not deployed over the verified native
baseline. Do not treat a native rebuild as headset-tested solely because it
compiles; either stage the verified files above or retest the rebuilt bridge.

Recommended release archive layout:

```text
BepInEx/
  plugins/
    SupermarketSimulatorVR/
      SupermarketSimulatorVR.dll
      SupermarketSimulatorVR.OpenXR.dll
      openxr_loader.dll
Docs/
  Supermarket Simulator VR Controls Guide.docx
README.md
LICENSE or third-party notices
```

## Release preparation still required

1. Decide the distribution site and verify its archive/file-layout rules.
2. Audit repository and third-party licensing. Include BepInEx, Harmony,
   OpenXR/Khronos loader, and any required notices without redistributing game
   assemblies from `GameReferences`.
3. Expand the public README with prerequisites, clean installation, updating,
   uninstalling, first launch, OpenXR runtime selection, controls-guide link,
   known limitations, and bug-report instructions.
4. Build managed and native Release binaries from the exact `master` commit.
5. Create the archive from a clean staging directory. Exclude symbols, `.lib`,
   `.exp`, local configs, logs, captures, checkpoints, game assemblies, and
   developer tools.
6. Test the archive as a clean install, including startup, save load, pause to
   main menu to save reload, menus, computer, checkout, at least one physical
   tool, online order, and one vehicle.
7. Record SHA-256 hashes for the three shipped DLLs and the final archive.
8. Tag the exact tested commit and publish release notes only after the clean
   install passes.

## Known limitations and cautions

- Direct3D 11 is required. The game and active OpenXR runtime must select the
  same GPU adapter.
- If Virtual Desktop is configured for SteamVR, start SteamVR before the game.
  Allowing the game to cold-start SteamVR has produced an upside-down world on
  Quest 3 and Galaxy XR.
- AMD GPUs, other controller profiles, other game versions, and conformant
  OpenXR runtimes beyond the listed paths remain untested.
- Camera-facing tree/hedge billboards can shift slightly with head movement.
  The attempted fixed-geometry replacement made foliage sparse and was reverted.
- Do not restore the rejected MSAA path; it produced black/white headset output.
- Preserve fresh per-capture descendant-transform and child-canvas queries. A
  prior combined cache/restoration experiment coincided with black checkout and
  scale screens, and its root cause was not proven.

## Build and verification commands

```powershell
dotnet build ModPlugin\SupermarketSimulatorVR\SupermarketSimulatorVR.csproj --configuration Release --no-restore
& 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe' NativeOpenXR\SupermarketSimulatorVR.OpenXR.vcxproj /p:Configuration=Release /p:Platform=x64 /m
git diff --check
```

Before copying into the game, confirm that `Supermarket Simulator` is closed.
Compare hashes between `Builds` and the staged release. For runtime failures,
preserve `BepInEx/LogOutput.log` before launching again because BepInEx replaces
it on every start.

## Source references

- `Notes/CurrentStatus.md` — current accepted state and development workflow.
- `Notes/DiagnosticFindings.md` — chronological evidence and rejected tests.
- `Notes/PerformanceAudit.md` — performance findings and deferred risks.
- `Notes/CompatibilityAudit.md` — headset/runtime/GPU compatibility evidence.
- `Notes/GesturesPlan.md` — physical-tool design and validation.
- `Docs/Supermarket Simulator VR Controls Guide.docx` — verified controls.
