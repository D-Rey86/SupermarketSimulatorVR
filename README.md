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
