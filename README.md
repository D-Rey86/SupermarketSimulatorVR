# Supermarket Simulator VR

(Disclaimer: This was coded with AI assistance)

Supermarket Simulator VR is an unofficial VR mod for **Supermarket Simulator**.
It adds native OpenXR stereo rendering, motion-controller interaction, physical
tools and vehicle controls while preserving the original game's menus and save
flow.

Version `1.0.0` carries forward the gameplay features and native bridge of
`0.1.0`, which was tested with Supermarket Simulator `v1.6.0(223)` on Windows
11 and Direct3D 11. The release archive includes the exact tested 64-bit
Windows IL2CPP build of BepInEx 6, so no separate mod loader download is needed.

## Requirements

- Supermarket Simulator from Steam. See Tested compatibility for the tested build.
- Windows 11 and a Direct3D 11-capable GPU.
- An OpenXR headset and an active PC OpenXR runtime.
- Enough free space for the bundled BepInEx 6 IL2CPP runtime and its generated
  first-launch files.

## Installation

1. In Steam, open **Library**, right-click **Supermarket Simulator**, choose
   **Manage > Browse local files**, and close the game.
2. Extract the complete mod archive directly into that game directory. If
   prompted, allow its folders to merge with an existing BepInEx installation.
3. Confirm that the game directory contains the loader and mod files:

   ```text
   winhttp.dll
   doorstop_config.ini
   BepInEx/
     core/
     plugins/
       SupermarketSimulatorVR/
         SupermarketSimulatorVR.dll
         SupermarketSimulatorVR.OpenXR.dll
         openxr_loader.dll
   ```

4. Select the OpenXR runtime you want to use, connect the headset, and launch
   the game normally through Steam.

The mod creates
`BepInEx/config/com.dustinreyes.supermarketsimulatorvr.cfg` on first launch.
Do not copy another user's configuration when installing the mod.

## OpenXR runtime selection

The mod uses the active Windows OpenXR runtime. Select the runtime from its own
desktop application before starting the game:

- Meta Link: set Meta Quest Link as the active OpenXR runtime.
- SteamVR: choose **Settings > OpenXR > Set SteamVR as OpenXR Runtime**.
- Virtual Desktop: choose VDXR or SteamVR in Virtual Desktop Streamer.
- PlayStation VR2: start SteamVR and the PlayStation VR2 App first.

When Virtual Desktop is configured for SteamVR, start SteamVR before the game.
Allowing the game to cold-start SteamVR has produced an upside-down world on
Quest 3 and Galaxy XR.

The game and OpenXR runtime must use the same GPU. This matters especially on
laptops and other systems with integrated and discrete graphics. A mismatch is
reported in `BepInEx/LogOutput.log` as `status=graphics-device-incompatible` or
`adapterLuidMatches=false`.

## First launch and settings

On a clean install, BepInEx needs internet access on first launch to download
the matching Unity base libraries. It then generates interop files locally,
which can take a little longer than a normal launch. In the game, hold both
stick-click buttons (`L3 + R3`) to open
the VR settings panel. Settings include rendering scale, brightness, world
scale, stereo separation, post-process anti-aliasing, height, UI placement,
turning, movement and vehicle camera offsets.

For the full controller map and tool/vehicle instructions, see
[Supermarket Simulator VR Controls Guide](Docs/Supermarket%20Simulator%20VR%20Controls%20Guide.docx).

## Updating

1. Close the game.
2. Extract the complete new release into the game directory and replace its
   existing files. This keeps the bundled BepInEx and all three mod DLLs on the
   tested versions.
3. Keep or remove the generated configuration file depending on whether the
   release notes ask you to reset settings.

Never mix the managed DLL, native bridge and OpenXR loader from different
releases.

## Uninstalling

Close the game and remove:

```text
BepInEx/plugins/SupermarketSimulatorVR/
```

To remove saved mod settings as well, delete
`BepInEx/config/com.dustinreyes.supermarketsimulatorvr.cfg`. Do not remove the
whole BepInEx installation if other mods use it. If no other mod uses BepInEx,
you may also remove the root `winhttp.dll`, `doorstop_config.ini`,
`.doorstop_version`, `dotnet/`, and the remaining `BepInEx/` folder.

## Tested compatibility

The `0.1.0` build was tested with:

- Supermarket Simulator `v1.6.0(223)`.
- BepInEx `6.0.0-be.785+6abdba4` Unity IL2CPP x64.
- Windows 11 and Direct3D 11.
- NVIDIA RTX 5070 Ti.
- Galaxy XR through VirtualDesktopXR and SteamVR.
- Quest 3 through Meta Link, VirtualDesktopXR and SteamVR.
- PlayStation VR2 through SteamVR.

AMD GPUs, other game versions, other controller profiles and OpenXR paths not
listed above are currently untested. They are not intentionally blocked.

## Known limitations

- Direct3D 11 is required.
- Camera-facing tree and hedge billboards can shift slightly with head
  movement.
- The pickup truck's steering wheel is part of a combined mesh, so it remains
  visually static while physical steering is active.
- A game update can change IL2CPP methods or layouts and break the mod. Check
  the tested game version before troubleshooting other causes.

## Troubleshooting and bug reports

If the mod does not load, first confirm that `winhttp.dll` and
`doorstop_config.ini` are beside the game executable, `BepInEx/core` exists,
all three mod DLLs are in the same plugin folder, and BepInEx produced a log.
For a black headset, desktop-only output or startup failure:

1. Confirm the game is running with Direct3D 11.
2. Confirm the intended OpenXR runtime is active and the headset is connected.
3. Confirm the game and runtime use the same GPU.
4. When using Virtual Desktop with SteamVR, start SteamVR before the game.
5. Reproduce the problem once, then close the game.

Before launching again, copy `BepInEx/LogOutput.log` somewhere safe because
BepInEx replaces it on every launch. When reporting a bug on the page where you
downloaded the mod, include:

- mod and game versions;
- headset, connection method and active OpenXR runtime;
- GPU model and driver version;
- exact reproduction steps and expected/actual behavior; and
- the preserved `LogOutput.log`.

Review the log before sharing it. It contains hardware details and local file
paths. The most useful lines begin with `[VRCompatibility]`, `[OpenXRProbe]`,
`[D3D11Bridge]` and `[D3D11Frame]`.

## For developers

Build prerequisites are .NET 6 SDK and Visual Studio 2022 with the Desktop
development with C++ workload and Windows 11 SDK `10.0.26100.0`. Local reference
assemblies belong in `GameReferences`; game and Unity/Photon assemblies must
never be committed or redistributed. BepInEx is redistributed only as the
unaltered, hash-pinned official package recorded in the third-party notices.

```powershell
dotnet build ModPlugin\SupermarketSimulatorVR\SupermarketSimulatorVR.csproj --configuration Release --no-restore
& 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe' NativeOpenXR\SupermarketSimulatorVR.OpenXR.vcxproj /p:Configuration=Release /p:Platform=x64 /m
git diff --check
```

The release packaging tool is `Tools/New-ReleasePackage.ps1`. It intentionally
accepts only the headset-tested native bridge hash recorded for this release.
Development history and validation evidence are under `Notes/`.

## License and legal

Supermarket Simulator VR is open-source software licensed under the
[MIT License](LICENSE). The release archive includes the same license.

This is an unofficial community mod and is not affiliated with or endorsed by
Nokta Games, BepInEx, Valve, Meta, Virtual Desktop, Khronos Group, Sony or Unity
Technologies. Supermarket Simulator and third-party names and trademarks belong
to their respective owners. See
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for dependency and redistributed
component notices.
