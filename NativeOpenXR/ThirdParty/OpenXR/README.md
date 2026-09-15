# Khronos OpenXR loader

This directory contains the x64 Windows desktop `openxr_loader.dll` from the
Khronos Group's official OpenXR SDK release 1.1.63.

- Release: <https://github.com/KhronosGroup/OpenXR-SDK-Source/releases/tag/release-1.1.63>
- Archive: `openxr_loader_windows-1.1.63.zip`
- Archive SHA-256: `01C631AEABBFE0879540F77EF833416C532A20746285B494630160C23588B771`
- Loader SHA-256: `66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF`
- Architecture: x64 Windows desktop (`x64/bin/openxr_loader.dll`)

The native build copies the loader beside `SupermarketSimulatorVR.OpenXR.dll`.
The bridge loads only that adjacent copy, so runtime discovery does not depend
on SteamVR, VDXR, the process working directory, or a global `PATH` entry.

The upstream binary is not Authenticode-signed. Its provenance and hashes are
recorded above so the vendored file can be checked against the official release.
See `LICENSE.txt` for the upstream license.
