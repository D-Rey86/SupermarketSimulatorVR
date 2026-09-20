# Compatibility audit — September 19, 2026

Scope: tracked managed plugin, native OpenXR bridge, project files, deployment
documentation, and the existing headset/performance investigation. The initial
findings were a source audit. They do not establish runtime behavior on hardware
that was not physically tested. A resolution candidate is recorded below.

## Final audit outcome

The implemented and headset-tested changes cover runtime-relative eye sizing,
Unity/OpenXR format compatibility checks, explicit Direct3D 11 and adapter
validation, lightweight compatibility logging, and retry after transient
OpenXR startup failures. Galaxy XR, Quest 3, and PSVR2 worked on the user's
system. Quest 3 worked through Meta Link, VDXR, and SteamVR by user report;
PSVR2 worked through SteamVR. The exact tested managed/native/loader DLLs are
packaged in `Builds` and installed in the game, with hashes recorded in
`Notes/CurrentStatus.md`. Temporary orientation and performance diagnostics
are absent; the requested lightweight compatibility log remains.

Remaining findings depend on evidence from different hardware or later
updates: controller layouts and grip poses beyond the emulated Touch profile,
AMD and mixed-GPU systems, lower-end performance, true runtime process loss,
and game-version changes. Full arbitrary swapchain-format conversion is not
implemented; incompatible formats fail clearly before a broken copy. The
SteamVR auto-start inversion has a documented workaround in `README.md`; the
measured cold-start OpenXR view pose was inverted, so a fixed world rotation
would risk regressing normal headset runs. The sections below retain each
initial finding and its validation history.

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
  `Notes/CurrentStatus.md`, using the user's Galaxy XR headset. VDXR reported
  `systemName=Meta Quest 3` and an Oculus Touch interaction profile in those
  logs; these are runtime-reported identifiers, not proof that a Quest 3 was
  physically used. Later PSVR2 and Quest 3 headset runs also worked, as
  detailed below. Other runtimes, controller layouts, and GPU vendors have no
  recorded physical validation.

### PSVR2 physical check

The user reported that the mod worked on PSVR2 but frame rate fluctuated more
than with their Galaxy XR. The saved log identified the headset as
`SteamVR/OpenXR : playstation_vr2`, created both eye swapchains, and recorded
active controller profiles, gameplay input, equipment panels, and live settings
changes without a mod error. The runtime recommended `3500x3568` per eye;
the selected 150% scale allocated `3675x3747` per eye. The log does not
contain continuous frame times, so the cause of the fluctuation is unknown.
The run is saved in `Builds/Checkpoints/CompatibilityHeadsetPSVR2-20260919`.

The user then lowered SteamVR's PSVR2 resolution to roughly match the Galaxy
XR and reported steadier frame rate. The follow-up log shows SteamVR's
recommendation fell to `3188x3252`; the mod's unchanged 150% setting allocated
`3348x3414` per eye. This is about 17% fewer eye pixels than the initial PSVR2
run and within 3% of the Galaxy XR SteamVR pixel count. This supports
resolution load as a contributor, but frame times were not measured and other
causes are not excluded. The follow-up log is saved in
`Builds/Checkpoints/CompatibilityHeadsetPSVR2AdjustedSteamVR-20260920`.

### Quest 3 physical check and SteamVR cold-launch inversion

The user tested Quest 3 with Meta Link, VirtualDesktopXR, and SteamVR through
Virtual Desktop and reported that the mod worked on all three. The three logs
were not saved separately, so this is user-reported validation. A later
SteamVR log identifies `SteamVR/OpenXR : oculus` and records a running session
and gameplay input.

The user reproduced an upside-down game world on both Quest 3 and Galaxy XR
when Virtual Desktop was in SteamVR mode and the game launched SteamVR
automatically. Opening SteamVR before the game avoids the problem. The main
menu, pause menu, controller models, and SteamVR dashboard remain upright; the
world behind the pause menu remains inverted. The failing log is saved in
`Builds/Checkpoints/CompatibilitySteamVRColdLaunchUpsideDown-20260920`.
Its first sampled session state was `READY` with first projection pending,
whereas a prior normal SteamVR launch had reached `VISIBLE` and first
projection success by that sample. A temporary, managed-only orientation
diagnostic then reproduced the inverted world on a cold launch. The raw OpenXR
view and Unity eye camera both had `up.y` near `-0.97` throughout sampled
gameplay; the source camera and tracking-origin up remained `+1.00`. With
SteamVR already open, the user confirmed the world was upright and the same
diagnostic measured raw view and eye-camera `up.y` near `+0.96`. The projection
matrix's vertical value was unchanged across both runs. The cold and warm logs
are saved in `Builds/Checkpoints/CompatibilitySteamVRColdLaunchOrientationDiagnostic-20260920`
and `Builds/Checkpoints/CompatibilitySteamVRWarmLaunchOrientationDiagnostic-20260920`.
The user also saw the world become upright within the cold-start game session
after unfocusing the game, removing the headset, then refocusing and wearing it
again; the diagnostic had stopped sampling before that transition. These
observations identify the different OpenXR view pose supplied to the mod but
do not establish why SteamVR/Virtual Desktop supplied it. A fixed rotation
inside the mod would also affect valid headset poses, so no rendering transform
was changed. The prior binaries, config, and failing log are preserved in
`Builds/Checkpoints/CompatibilityColdStartBaseline-20260920`. The temporary
diagnostic was removed and the prior headset-tested DLL restored byte for byte.
The focus/headset reseat happened together, so desktop focus alone has not been
shown to correct the pose. Requesting foreground window focus would not prove
that the OpenXR view pose had become upright.
If automatic recovery is revisited, first record OpenXR orientation-tracked
flags and reference-space change events across the focus/headset transition;
the current log only records pose values before that transition.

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

Current physical coverage: Galaxy XR with VDXR, Quest 3 with SteamVR, and
PSVR2 with SteamVR all exposed the Oculus Touch interaction profile and active
inputs. The PSVR2 log also records menu click, movement, smooth turn, world
interaction, L3+R3 VR menu, back, and pause actions. The user reported Quest 3
working through Meta Link, VDXR, and SteamVR, but separate Meta Link/VDXR logs
were not retained. These headsets need no new binding based on the observed
behavior; the finding remains for runtimes that expose a different profile or
miss one of the required actions.

### 2. Eye resolution was fixed to one headset baseline (high)

At the audited baseline, `VrSettingsMenu.cs:121-125,203-216` computed eye size from a fixed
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

The original implementation preferred four RGBA/BGRA formats and otherwise
selected `formats.front()`. It logged the Unity source format but did not check
it against the selected format before D3D11 `CopyResource`. A runtime offering
only an incompatible format could create a swapchain yet fail to copy an image.
The optional brightness path also creates a source SRV using that selection.

A native candidate now chooses an advertised format valid for both Unity eye
sources and supported by the D3D11 device for rendering and shader sampling.
It retains the verified typeless RGBA8 to sRGB RGBA8 selection; typed sources
use an exact format. If no supported selection exists, startup reports
`status=swapchain-format-incompatible` before creating the swapchains. This is
a validation guard, not a format conversion. Native Release build passed and
the candidate DLL is installed. The user tested both SteamVR and VDXR at 100%
and adjusted brightness and reported that everything looked good in both.
The retained VDXR log shows both Unity sources as format `27`, the selected
swapchain as `29`, successful first projection and brightness shader creation,
and live brightness adjustments from 85% through 105%. The SteamVR run's log
was overwritten by a later VDXR launch, so its visual result is user reported.
The retained VDXR log is at
`Builds/Checkpoints/CompatibilityFormatCandidateVDXR-20260919`.
The last verified native DLL and logs are preserved in
`Builds/Checkpoints/CompatibilityFormatBaseline-20260919`. AMD hardware and
headsets with other source/runtime format lists remain untested.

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

### 5. Startup and runtime loss recovery (medium; candidate installed)

The prior bridge set `_started` before native startup and never reset it. A
failed headset probe or native session startup could leave the bridge idle
until game restart. Runtime exit and frame errors similarly stopped native
callbacks without a managed restart.

The candidate treats native startup status as authoritative. It retries
transient headset/runtime failures after 2, 4, 8, 16, then 30 seconds while
leaving unsupported graphics configurations stopped with a clear error. On
runtime loss it stops native work, releases managed textures, cameras, UI and
controller resources, clears session state, then probes and starts again. The
native stop path waits for any active Unity render callback before releasing
resources. The native module stays loaded so a queued callback still has a
valid function pointer and no-ops after stop. Native and managed Release builds
passed, built/installed hashes match, and the previously verified DLLs and log
are in `Builds/Checkpoints/CompatibilityStartupBaseline-20260919`.

The user reported that a normal VirtualDesktopXR headset run looked good. Its
log reached `status=started` and `firstProjection=success`, showed active Touch
profiles, controller clicks, and equipment panels without a new error. It is
saved in `Builds/Checkpoints/CompatibilityStartupCandidateNormalVDXR-20260919`.
A delayed VirtualDesktopXR headset connection also recovered without restarting
the game. The log recorded five `hmd-unavailable` attempts with 2, 4, 8, 16,
and 30 second retry delays, followed by `status=started`,
`firstProjection=success`, active Touch profiles, controller clicks, and
gameplay interaction. The user confirmed that the image and controls were
normal. Its log is saved in
`Builds/Checkpoints/CompatibilityStartupCandidateDelayedVDXR-20260919`.
In a second VDXR run, the user disconnected and reconnected Virtual Desktop
while the game remained open. Both eyes and tracking returned, and an in-game
controller action worked after reconnect. The log recorded controller profiles
disappearing on disconnect and both Touch profiles returning afterward. It did
not record a native session restart, so the runtime appears to have handled the
temporary disconnect within the existing session. The log is saved in
`Builds/Checkpoints/CompatibilityStartupCandidateReconnectVDXR-20260919`.
A normal SteamVR headset launch with this candidate also passed the user's
checks of both eyes, controls, settings menu, and an equipment screen. Its log
shows `status=started`, `firstProjection=success`, active Touch profiles, and
equipment panel creation without a new error. It is saved in
`Builds/Checkpoints/CompatibilityStartupCandidateNormalSteamVR-20260919`.
In a second SteamVR run, the user disconnected and reconnected Virtual Desktop
while the game remained open. Both eyes, tracking, and an in-game controller
action worked after the user refocused the game's desktop window. The log shows
normal startup and no native session error or restart; it does not expose a
distinct SteamVR disconnect transition. It is saved in
`Builds/Checkpoints/CompatibilityStartupCandidateReconnectSteamVR-20260919`.
The user also launched the game under SteamVR while Virtual Desktop was
disconnected, waited, then connected without restarting the game. Both eyes
and an in-game controller action worked. SteamVR offered an OpenXR session
from the beginning (`status=ready`, then `status=started` and
`firstProjection=success`); both Touch profiles became active after connection.
No retry was needed in this runtime scenario. Its log is saved in
`Builds/Checkpoints/CompatibilityStartupCandidateDelayedSteamVR-20260919`.
The actual native runtime-exit/restart path remains unexercised by these
physical tests; runtime loss behavior may differ across other runtimes and
headsets.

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

The September 19 lightweight diagnostics change records a startup
`[VRCompatibility]` environment summary, source texture and adapter details,
format-candidate reasons only if format selection fails, and controller
profile/input availability when it changes. It keeps the existing BepInEx log
and avoids per-frame writes. Release builds passed. A VirtualDesktopXR headset
run reached successful projection and gameplay, logged both active Touch
profiles and the expected `27` to `29` format pair, and the user confirmed
normal image and controls. The 24,325-byte log is saved in
`Builds/Checkpoints/CompatibilityLoggingCandidateVDXR-20260919`; rollback
DLLs and the preceding log are in
`Builds/Checkpoints/CompatibilityLoggingBaseline-20260919`. SteamVR with this
diagnostics build and AMD GPU hardware have not been tested.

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

## Runtime-relative eye-resolution result — SteamVR and VDXR verified

The prior investigation records SteamVR's `3160x3360` recommendation and a
deliberate 70% reduction to the headset-verified `2212x2352` base. Therefore
menu 100% now means 70% of the **current runtime's** recommendation, not 100%
of its recommendation. This preserves the accepted SteamVR pixel workload.
At the user's saved 175% setting, the standalone candidate probe returned
`3160x3360` recommended and `8192x8192` maximum; the resulting requested eye
size remains `3871x4116`, exactly the installed baseline size. A separate
process-local VDXR probe returned `3072x3264` recommended and `16384x16384`
maximum. At menu 100%, that runtime would allocate about `2150x2285` per eye,
slightly smaller than the prior fixed `2212x2352`. The user tested VDXR at
150%; menu 100% clarity on VDXR has not been checked.

The native `SSVR_QueryStereoViewSizeLimits` export uses the existing OpenXR
instance-only probe to return shared per-eye recommended and maximum dimensions
before Unity allocates eye textures. It takes the larger recommendation of the
two eyes and the smaller maximum, further bounded by the system swapchain
maximum. Managed startup also caps by Unity's `SystemInfo.maxTextureSize` and
updates the menu's preset labels. The full native session rechecks allocated
textures against current runtime view and system maxima before making
swapchains. An invalid-runtime standalone probe returned zero size limits; the
managed startup treats those as a clear failure rather than using an unbounded
fixed fallback.

Native and managed Release builds succeeded with zero warnings/errors.
Candidate SHA-256 values are:

- Managed: `74330884FAC516FC20970E75E940A0AC2574771731307D8AF89F8454A44A846A`
- Native: `45F3102C678637EADB0D08D5EC97092DB920C4E221DFCE9776339522774B6492`
- Unchanged loader: `66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF`

The candidate managed/native pair was installed while the game was closed and
installed hashes match the build. Exact verified rollback DLLs and the prior
log/config are in `Builds/Checkpoints/CompatibilityResolutionBaseline-20260919`.
The SteamVR headset run succeeded: the user checked equipment and different
settings and reported that everything looked good. The first launch retained
the prior `3871x4116` 175% eye size. The user selected 150% in the VR menu;
the next launch logged `3318x3528` Unity eye textures and matching OpenXR
swapchains, successful projection submission, gameplay and equipment panels,
and no new error. The complete second-run log is preserved at
`Builds/Checkpoints/CompatibilityResolutionCandidateSteamVR-20260919`.
The VDXR headset run also succeeded at the user-selected 150%. The log shows
VDXR's `3072x3264` recommendation, `3225x3428` Unity eye textures and matching
OpenXR swapchains, focused stereo projection, gameplay, input, and equipment
panels without a new error. The user reported that it looks good with far
better performance. That is a perceived improvement; the runtime and eye size
both changed between runs, so the cause was not isolated. The full VDXR log
and config are preserved at
`Builds/Checkpoints/CompatibilityResolutionCandidateVDXR-20260919`. Other
headsets and AMD GPU hardware remain untested.
