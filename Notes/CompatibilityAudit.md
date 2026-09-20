# Compatibility audit — September 19, 2026

Scope: tracked managed plugin, native OpenXR bridge, project files, deployment
documentation, and the existing headset/performance investigation. This is a
source audit. It does not establish runtime behavior on hardware that was not
physically tested. No production code or installed DLL was changed.

## Current support boundary

- The shipped path is Windows x64, Unity Direct3D 11, a primary-stereo OpenXR
  HMD, and a runtime offering `XR_KHR_D3D11_enable`. The bridge loads a bundled
  Khronos loader next to its native DLL and follows the system active runtime
  unless `XR_RUNTIME_JSON` is explicitly set. This is independent of SteamVR
  installation. See `NativeOpenXR/OpenXRProbe.cpp:640-751,2523-2540,2622-2637`.
- The D3D11 device is compared against the runtime-required adapter LUID and
  minimum feature level before session creation (`OpenXRProbe.cpp:2671-2700`).
  This is the correct vendor-neutral check. There is no NVIDIA-specific API or
  vendor-ID gate in the tracked runtime code. An AMD GPU is not excluded by the
  source. This does **not** prove an AMD headset run works.
- SteamVR and VirtualDesktopXR were physically tested as recorded in
  `Notes/CurrentStatus.md`. Other runtimes, controller layouts, and GPU vendors
  have no recorded physical validation.

## Findings, in priority order

### 1. Controller support is limited to two suggested profiles (high)

`OpenXRProbe.cpp:1474-1580` suggests only Oculus Touch and Valve Index bindings.
The code does not suggest a generic fallback or bindings for other distinct
controllers. The gameplay layer also assumes two thumbsticks, thumbstick clicks,
grips, triggers, and Quest-style face buttons (`D3D11OpenXRBridgeProbe.cs:1815-1833,3337-3405`).
OpenXR may emulate one of the two supported profiles, but that is a runtime
choice; it cannot be assumed for every headset. The return from each binding
suggestion is logged but not acted on, and `CreateControllerActions(report)` is
called without checking its result (`OpenXRProbe.cpp:2726`). A session can thus
start with missing or inactive controls and no clear user-facing diagnosis.

Add valid bindings profile by profile, query/log each hand's current interaction
profile and active action states, and define a workable fallback control scheme
for devices without the required buttons. Validate each binding against the
OpenXR allowlist; a single invalid path can reject that profile's suggestions.

### 2. Eye resolution is fixed to one headset baseline (high)

`VrSettingsMenu.cs:121-125,203-216` computes eye size from a fixed
`2212x2352` base and allows 50–200%. The managed bridge allocates that size
before starting OpenXR (`D3D11OpenXRBridgeProbe.cs:500-630`). Native code
enumerates each view's runtime-recommended and maximum dimensions but uses
neither for allocation or bounds checking (`OpenXRProbe.cpp:2728-2749,2794-2815`).
At 200%, each 4-byte eye image is roughly 83 MB, before other eye, UI, game,
and swapchain resources. Another runtime may recommend a very different size
or have a lower maximum. This can waste performance, reduce clarity, fail
texture allocation, or fail swapchain creation depending on the system.

Derive per-eye defaults from the runtime recommendation, apply the user's scale
to that baseline, cap at runtime/system limits, and make allocation failure
recover to a known smaller size. This requires a startup-order change because
textures are currently created before the OpenXR session probe.

### 3. Swapchain format selection does not prove copy compatibility (high)

`OpenXRProbe.cpp:2776-2791` prefers four RGBA/BGRA formats and otherwise
selects `formats.front()`. The source texture format is merely logged
(`:2468-2480`), while the normal frame path always calls D3D11 `CopyResource`
(`:2185-2191`). D3D11 requires source and destination dimensions/sample counts
to match and formats to be identical or in a compatible format group. A runtime
offering only an incompatible format could yield a copy failure or invalid
image even though swapchain creation succeeds. The optional brightness path
also creates a source SRV using the selected swapchain format (`:1865-1876`).

Choose an advertised format compatible with the actual Unity source texture,
or use an explicit, tested conversion path. Reject unsupported combinations
with a precise log instead of submitting an unverified copy. Test both the
100% copy path and non-default brightness on NVIDIA and AMD with at least
SteamVR and VDXR where available.

### 4. Graphics API and mixed-GPU cases need explicit handling (medium)

The managed bridge passes `RenderTexture.GetNativeTexturePtr()` to native code
without checking `SystemInfo.graphicsDeviceType`
(`D3D11OpenXRBridgeProbe.cs:629-643`). Native code immediately treats those
pointers as `ID3D11Texture2D*` (`OpenXRProbe.cpp:2440-2470`). A game launched
with a different graphics API is outside this bridge's supported path; the
cast could fail before the adapter diagnostic. Add a managed D3D11 guard and
clear launch guidance. Do not attempt to cast other API textures to D3D11.

On dual-GPU computers the existing LUID check correctly rejects a Unity device
on a different adapter from the runtime (`OpenXRProbe.cpp:2486-2518,2680-2696`).
That protects correctness but means a laptop using an integrated GPU for the
game and a discrete GPU for the headset may fail until GPU selection is aligned.
The log provides both LUIDs; deployment guidance should explain how to collect
them and select the intended graphics adapter without claiming cross-adapter
copy support.

### 5. Startup and runtime loss have no recovery path (medium)

`D3D11OpenXRBridgeProbe.cs:532` sets `_started` before native startup, and no
later assignment resets it. A native failure report is logged at `:673-677`,
while `Update()` retries only when `_started` is false (`:818-827`). Native
runtime exit and frame errors stop the callback (`OpenXRProbe.cpp:1961-2019,
2230-2269`) without a managed restart. A headset/runtime that is not ready
three seconds after plugin load, or that disconnects and reconnects, therefore
requires a game restart in the current design. Recovery must stop/release all
native and Unity resources in the correct thread order and be tested with
deliberate startup delay and disconnect scenarios.

### 6. Tool poses were calibrated for the current controllers (medium)

The bat, mop, tablet, scanner, and other held tools use fixed grip-relative
offsets and baked rotations (`D3D11OpenXRBridgeProbe.cs:1394-1447,1741-1766`).
Runtime tool calibration is disabled (`:70-72`). OpenXR grip poses differ by
controller design, so visibility, floor reach, and physical contact can vary
on other controllers even if action bindings work. Profile-specific defaults
or persistent user calibration should be considered only after measuring the
pose difference and checking bat, sponge, mop, scanner, tablet, and placement
regressions in the headset.

### 7. Lower-end CPU/GPU performance is unqualified (medium)

The mod renders separate left/right Unity eye passes and a UI capture, and
the native bridge copies both full-size eye textures each submitted frame
(`D3D11OpenXRBridgeProbe.cs:3750-3840`, `OpenXRProbe.cpp:2130-2225`). The
September 19 audit measured a substantial CPU-side frame-rate drop when the
store's 15 lights were enabled, with the full cause still unmeasured; see
`Notes/PerformanceAudit.md`. This is a capacity concern across vendors,
especially at 150–200% resolution. Avoid a quality-reducing default or a
speculative render rewrite. Publish measured settings guidance after a test
matrix covering GPU vendor, VRAM, CPU, headset refresh rate, and eye scale.

### 8. Game-version and asset-name coupling is a separate release risk (medium)

The plugin compiles against locally copied game/BepInEx assemblies and uses
Harmony patches, scene indices, layers, component types, and named hierarchy
paths (`GameplayVrBinding.cs:3229-3605`,
`D3D11OpenXRBridgeProbe.cs:1346-1378,3843-3850,4860-4866`). A game or
BepInEx update can break the mod regardless of headset/GPU. Record supported
game/BepInEx versions and perform a smoke test whenever those references
change. Diagnostic scripts under `Tools/` contain developer-machine paths but
are not runtime or release dependencies.

## Validation order

1. Freeze the current headset-verified managed/native/loader hashes and logs.
2. Add diagnostics for graphics API, actual source/swapchain formats, current
   interaction profiles and action activity, runtime view recommendations and
   maxima, and startup failure state. Keep measurement separate from fixes.
3. Resolve controller coverage and copy-format compatibility, one change at a
   time. Validate existing Touch/Index/SteamVR/VDXR behavior after each change.
4. Implement runtime-based resolution defaults and bounded fallback, then
   validate visual clarity, UI alignment, memory use, and frame pacing.
5. Test NVIDIA and AMD, plus a dual-GPU laptop if available, at default and
   high resolution; test a distinct controller profile and runtime restart.

## External specification checks

- OpenXR [suggested bindings](https://registry.khronos.org/OpenXR/specs/1.1/man/html/xrSuggestInteractionProfileBindings.html)
  and [interaction profile selection](https://registry.khronos.org/OpenXR/specs/1.1/html/xrspec.html#input-current-interaction-profile).
- OpenXR [per-view recommended and maximum dimensions](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrViewConfigurationView.html).
- Microsoft [D3D11 CopyResource requirements](https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11devicecontext-copyresource).
