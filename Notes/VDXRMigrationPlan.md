# VDXR / Runtime-Neutral OpenXR Migration Handoff

Last updated: September 14, 2026

This document is the focused handoff for making Supermarket Simulator VR use
the user's selected OpenXR runtime instead of preferentially forcing SteamVR.
Read `CurrentStatus.md` first for the complete verified mod baseline and current
controls. Use `DiagnosticFindings.md` for the chronological regression history.

## Requested outcome

Make SteamVR optional. When Virtual Desktop's VDXR runtime is selected as the
Windows active OpenXR runtime, the mod should create its OpenXR instance and
session through VDXR and run without starting or requiring SteamVR.

The user wants VDXR because it generally has lower overhead on their Virtual
Desktop setup. Do not assume a performance gain: measure frame rate, frame
pacing, hitching, and visual stability against the current SteamVR baseline.

## Current behavior and proven cause

The mod uses native OpenXR, not OpenVR. Its persistent session is nevertheless
effectively pinned to SteamVR whenever SteamVR is installed.

In `NativeOpenXR/OpenXRProbe.cpp`, `StartPersistentSession` currently:

1. Reads `HKLM\SOFTWARE\Khronos\OpenXR\1\ActiveRuntime`.
2. Calls `FindSteamVrRuntime()`.
3. If the SteamVR manifest exists, replaces the requested runtime with it.
4. Sets the process-local `XR_RUNTIME_JSON` environment variable to SteamVR's
   `steamxr_win64.json`.
5. Loads SteamVR's `openxr_loader.dll` and starts the session through it.

The relevant source is around `OpenXRProbe.cpp:2343-2355`. Runtime discovery and
loader lookup helpers are around `OpenXRProbe.cpp:627-777`.

This means changing Virtual Desktop's Preferred OpenXR Runtime to VDXR does not
currently select VDXR for the game while SteamVR remains installed.

## Important earlier VDXR evidence

On July 30, 2026, Virtual Desktop registered its VDXR manifest as the system
active runtime. The mod reported:

```text
status=loader-unavailable
```

It failed before `xrCreateInstance`; therefore this was a loader-discovery
failure, not evidence that VDXR rejected the mod, its D3D11 device, swapchains,
frame loop, or controller actions.

The SteamVR process-local override was introduced as a recovery at that point
and was retained throughout all later physical testing. The full evidence is in
`DiagnosticFindings.md` under **Game-scoped SteamVR runtime selection**.

## Current machine runtime installation

At the time of this handoff, the Windows active runtime is SteamVR:

```text
C:\Program Files (x86)\Steam\steamapps\common\SteamVR\steamxr_win64.json
```

VDXR is installed and registered as an available runtime:

```text
C:\Program Files\Virtual Desktop Streamer\OpenXR\virtualdesktop-openxr.json
```

Its runtime binary is:

```text
C:\Program Files\Virtual Desktop Streamer\OpenXR\virtualdesktop-openxr.dll
```

That VDXR directory does not contain `openxr_loader.dll`. It contains the
runtime implementation and manifest. The application still needs a standard
OpenXR loader that reads the active-runtime manifest and negotiates with the
runtime.

## OpenXR functionality currently required

The native bridge requests and uses:

- OpenXR core instance, system, session, event, frame, view, space, action, and
  swapchain APIs.
- `XR_KHR_D3D11_enable`.
- `XrGraphicsBindingD3D11KHR` using Unity's existing D3D11 device.
- Primary stereo view configuration.
- Local reference space.
- Oculus Touch suggested controller bindings.
- Optional Valve Index suggested bindings; SteamVR previously rejected these
  with non-fatal `XR_ERROR_PATH_UNSUPPORTED`.
- Grip and aim poses; thumbsticks; triggers; squeeze/grip; primary, secondary,
  menu, and thumbstick-click actions.
- Unity render-thread-driven `xrWaitFrame` / `xrBeginFrame` / `xrEndFrame` and
  D3D11 swapchain transfers.

These are standard OpenXR mechanisms. VDXR describes itself as an OpenXR 1.0
and 1.1 runtime intended to run OpenXR applications through Virtual Desktop
without SteamVR:

- https://github.com/mbucchia/VirtualDesktop-OpenXR
- https://registry.khronos.org/OpenXR/specs/1.1/loader.html
- https://github.com/KhronosGroup/OpenXR-SDK-Source/blob/main/specification/loader/runtime.adoc

Compatibility is likely but remains unproven for this mod until a physical
headset test completes.

## Correct implementation direction

Do not simply delete the SteamVR override and deploy. The previous failure
shows that runtime-neutral loader availability must be solved at the same time.

Recommended implementation:

1. Preserve the current verified native and managed installed DLLs before any
   experiment.
2. Add a redistributable Khronos OpenXR loader to the mod package, or link the
   Khronos loader into the native bridge in a maintainable way.
3. If using a loader DLL, locate it deterministically relative to the mod's own
   native DLL rather than depending on SteamVR's directory, the process working
   directory, or a global PATH entry.
4. Remove the unconditional `FindSteamVrRuntime()` preference and process-local
   SteamVR `XR_RUNTIME_JSON` assignment.
5. In normal/automatic mode, let the Khronos loader use the Windows
   `ActiveRuntime` registration.
6. Retain an explicit, opt-in runtime-manifest override for diagnostics or
   recovery. It must not silently prefer SteamVR merely because SteamVR is
   installed.
7. Log the system active manifest, any explicit override, actual loader path,
   runtime name/version from `xrGetInstanceProperties`, required extension
   availability, D3D11 adapter LUID, swapchain formats, controller binding
   results, and session state.
8. Keep the existing behavior non-fatal when controller bindings unsupported by
   a runtime are optional.

Do not directly load `virtualdesktop-openxr.dll` and call it as though it were
the application-facing loader. OpenXR runtimes expose a loader/runtime
negotiation interface; the Khronos loader is the correct mediator and performs
manifest discovery and negotiation.

## Staged validation plan

Change and validate one layer at a time. Do not combine runtime migration with
rendering, input, UI, performance, or tool-position changes.

### Stage 1: Loader and VDXR instance probe

- Select VDXR as Windows/Virtual Desktop's active OpenXR runtime.
- Confirm the mod logs the VDXR manifest and runtime name.
- Confirm the loader is found without using a SteamVR path.
- Confirm `xrCreateInstance`, `xrGetSystem(HMD)`, extension enumeration, and
  D3D11 graphics-requirements queries succeed.
- If this stage fails, do not change render code. Restore the native baseline
  and diagnose the exact loader/runtime result.

### Stage 2: Session and stereo submission

- Confirm Unity's D3D11 adapter matches the VDXR-required adapter LUID.
- Confirm session and both swapchains are created.
- Confirm the session reaches READY, SYNCHRONIZED, VISIBLE, and FOCUSED as
  appropriate.
- Confirm predicted display period matches the headset refresh rate.
- Confirm both eyes are upright, single, correctly projected, and complete.
- Confirm head motion is stable with no face-locked image, doubled image,
  incorrect reprojection feeling, or pose mismatch.

### Stage 3: Controllers

- Confirm VDXR accepts the Oculus Touch suggested bindings.
- Confirm both grip and aim poses remain valid.
- Verify thumbsticks, triggers, grips, X/Y/A/B, and both stick clicks.
- Exercise locomotion, sprint, jump, smooth turning, pause/back, Tool Wheel,
  interaction laser, UI clicks, placement, rotation, and checkout controls.

### Stage 4: Rendering and UI regression

- Main menu, pause menu, tutorials, HUD, and popups.
- Products, boxes, shelves, NPCs, lighting, instanced renderers, and tools.
- Computer, checkout, card reader, cash register, and produce-scale displays.
- White reticle visibility and alignment.
- Pricing keypad, computer apps and filters, checkout cash/card workflows.

### Stage 5: Performance and soak test

- Compare VDXR with the physically verified SteamVR/72 Hz baseline.
- Record Virtual Desktop frame rate plus mod frame-timing logs.
- Check for hitches during computer/checkout panel activation.
- Run at least 10-15 minutes to test for the previously fixed progressive
  lighting/material/front-face flicker.
- Only call VDXR the preferred path if it is both functionally equivalent and
  measurably stable.

## Rollback baseline

Git:

- `master`: commit `918ebb8`, original accepted implementation.
- `development`: active work branch; start the VDXR change here.
- Do not merge into `master` until the user accepts a full VDXR regression test.

Last headset-verified installed DLL hashes:

```text
SupermarketSimulatorVR.dll
5A96C17FBED196E68F6A3216D6846D6F6ADD38D85C79C6006F8D0BD8FC43678F

SupermarketSimulatorVR.OpenXR.dll
43074E37428E18E047513F9A216BDEFBC931726A5338AC5B96D48B8A19D44674
```

The locally rebuilt native artifact currently has a different hash despite no
intended native behavior change. Do not replace the physically verified native
DLL merely to align hashes. Archive the installed verified DLL before the first
VDXR deployment.

## Build and deployment

Native build:

```powershell
& 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe' NativeOpenXR\SupermarketSimulatorVR.OpenXR.vcxproj /p:Configuration=Release /p:Platform=x64 /m
```

Native output:

```text
C:\Projects\SupermarketSimulatorVR\Builds\SupermarketSimulatorVR.OpenXR.dll
```

Deployment target:

```text
H:\Games\Steam\steamapps\common\Supermarket Simulator\BepInEx\plugins\SupermarketSimulatorVR\SupermarketSimulatorVR.OpenXR.dll
```

Confirm the game process is closed before deployment. Compare SHA-256 hashes
after copying and record every candidate and physical result in
`DiagnosticFindings.md`.

Runtime log:

```text
H:\Games\Steam\steamapps\common\Supermarket Simulator\BepInEx\LogOutput.log
```

## New-chat prompt

> Continue the Supermarket Simulator VR mod from
> `Notes/CurrentStatus.md` and implement the runtime-neutral VDXR migration in
> `Notes/VDXRMigrationPlan.md`. Work on `development`. Preserve the verified
> installed SteamVR baseline, solve loader availability before removing the
> SteamVR override, change only the native runtime-selection layer first, then
> build, deploy, and validate VDXR in the documented stages. Do not merge to
> `master` until physical headset regression testing is accepted.
