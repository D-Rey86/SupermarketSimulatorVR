# Third-party notices

Supermarket Simulator VR is built against and runs with third-party software.
The release archive does not include Supermarket Simulator or its Unity/Photon
assemblies. It does include the official BepInEx distribution and the Khronos
OpenXR loader described below.

## Redistributed component

### BepInEx 6 Unity IL2CPP x64

The release includes the unmodified contents of the official
`BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip` distribution.

- Project: <https://github.com/BepInEx/BepInEx>
- Exact source: <https://github.com/BepInEx/BepInEx/tree/6abdba47eeebe08552282e7a58ef0f4a9ab60b62>
- Source archive: <https://github.com/BepInEx/BepInEx/archive/6abdba47eeebe08552282e7a58ef0f4a9ab60b62.zip>
- Official binary archive: <https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785%2B6abdba4.zip>
- License: GNU Lesser General Public License 2.1 or later
- Binary archive SHA-256: `2A7CBF74D26ABE4765C3E662DB1721B923BAC39849EBFEF2CA5DC7DE7E2D9B7F`

The complete BepInEx LGPL 2.1 license is included at
`ThirdPartyLicenses/BepInEx-LGPL-2.1.txt`. BepInEx's official distribution also
contains its runtime dependencies, including HarmonyX `2.10.2`, MonoMod
`22.7.31.1`, Cpp2IL `2022.1.0`, Il2CppInterop `1.5.3`, and the BepInEx .NET
runtime `6.0.7`. Their upstream project references are recorded in the BepInEx
source and README at the exact source revision above.

### Khronos OpenXR Loader 1.1.63

The release includes the unmodified x64 Windows desktop `openxr_loader.dll`
from Khronos Group's OpenXR SDK release 1.1.63.

- Project: <https://github.com/KhronosGroup/OpenXR-SDK-Source>
- Release: <https://github.com/KhronosGroup/OpenXR-SDK-Source/releases/tag/release-1.1.63>
- License: Apache License 2.0
- DLL SHA-256: `66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF`

The complete Apache License 2.0 text is included in the release archive at
`ThirdPartyLicenses/OpenXR-Loader-Apache-2.0.txt` and in this repository at
`NativeOpenXR/ThirdParty/OpenXR/LICENSE.txt`.

Supermarket Simulator and its Unity/Photon assemblies are used only as local
compile-time references and are not redistributed.
