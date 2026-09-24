# Supermarket Simulator VR

A VR mod for **Supermarket Simulator**, built as a BepInEx 6 IL2CPP plugin.

Start with [Notes/CurrentStatus.md](Notes/CurrentStatus.md) when continuing
development. It records the current verified baseline, controls, known issues,
build/deployment workflow, and the next-session handoff. The complete
chronological investigation remains in
[Notes/DiagnosticFindings.md](Notes/DiagnosticFindings.md).

The planned runtime-neutral OpenXR/VDXR work has its own focused handoff in
[Notes/VDXRMigrationPlan.md](Notes/VDXRMigrationPlan.md).

The physical bat, sponge, and mop interaction history and accepted behavior
are recorded in [Notes/GesturesPlan.md](Notes/GesturesPlan.md).

For the first public release packaging pass, use
[Notes/PublicReleaseHandoff.md](Notes/PublicReleaseHandoff.md). It identifies
the verified feature baseline, required runtime files, release checklist, and
known limitations.

## Tested compatibility

The current build was tested with Supermarket Simulator `v1.6.0(223)`, BepInEx 6
IL2CPP, Windows 11, Direct3D 11, and an NVIDIA RTX 5070 Ti. The user tested
Galaxy XR through VirtualDesktopXR and SteamVR, Quest 3 through Meta Link,
VirtualDesktopXR, and SteamVR, and PSVR2 through SteamVR. SteamVR and VDXR
exposed working Oculus Touch-compatible controls for these headset runs. AMD
GPUs, other controller profiles, and other game versions have not been tested.

This mod requires Direct3D 11. On a computer with multiple GPUs, the game and
OpenXR runtime must use the same graphics adapter. If startup reports
`status=graphics-device-incompatible` or `adapterLuidMatches=false`, compare
`unityAdapterLuid` and `runtimeAdapterLuid` in `BepInEx/LogOutput.log` and
configure the game/runtime to use the same GPU.

## Known SteamVR startup issue

When Virtual Desktop is set to SteamVR and the game starts SteamVR automatically,
the game world may appear upside down. This has occurred with Quest 3 and
Galaxy XR. **Start SteamVR before launching the game** to avoid it. The menus
and SteamVR dashboard can remain upright even when the game world is inverted.

## Reporting a compatibility issue

After a failed run, save `BepInEx/LogOutput.log` from the game's installation
directory **before launching the game again**; BepInEx replaces it on each
launch. Include the runtime and headset you used and what happened in the
headset. The `[VRCompatibility]`, `[OpenXRProbe]`, `[D3D11Bridge]`, and
`[D3D11Frame]` lines record the game/mod/Unity versions, computer and GPU
details, active OpenXR runtime, headset, eye sizes, controller profiles,
texture formats, adapter checks, and startup status. Diagnostics are written
at startup or when controller compatibility state changes, with no extra
per-frame log stream. Review the file before sharing it: it contains hardware
details and local installation paths.
