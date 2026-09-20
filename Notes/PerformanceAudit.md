# Performance audit — September 19, 2026

Branch: `codex/performance-audit` from `f1250a6`. The audit is complete and
the final managed DLL (`8052D471...B5F7E`) was headset-checked by the user,
who reported that everything looked good. The accepted code changes align the
tablet UI copy with the native screen rectangle and limit overlay layer
changes to canvas roots. Failed equipment-capture, desktop-render, and
no-overlay-layer experiments were reverted. Temporary timing, census,
geometry, and contact diagnostics were removed before completion. The final
managed DLL is self-contained; the unchanged native bridge and Khronos OpenXR
loader remain the other required plugin DLLs. No meaningful overall FPS gain
was demonstrated. The game's 15 shadowless real-time store lights produce a
repeatable roughly 10 FPS loss in the tested High/175% store view; the
remaining CPU cost was not fully attributed. Historical measurements and
rollback details follow.

## Measurements and experiments

- The first candidate added aggregated ten-second CPU wall timings for overlay
  capture and canvas updates, pointer raycast preparation, equipment captures,
  and the stereo eye render pair. The rendered scene, resolutions, AA, input
  routing, and native binary were unchanged. Timings include CPU waits and
  are not GPU timings. Its Release build had zero warnings and errors; built
  and deployed SHA-256 was
  `EB3138BFF60AE5D9F0FACDFC26841B63FB99000F22F61C156F1DAEC341C04B2D`.
- The headset run produced 19 gameplay ten-second windows. Sample-weighted
  average CPU wall times were 6.09 ms for overlay capture (9,703 samples),
  3.46 ms for the stereo eye pair (9,431 samples), and 0.74 ms for pointer
  raycast preparation (7,052 samples). Each overlay capture forced two canvas
  updates, averaging 0.50 ms per update (19,406 samples). Equipment captures
  averaged 6.18 ms over 583 samples, with some active-computer windows at
  14–17 ms per capture. These measurements establish work, not the precise
  GPU/CPU bottleneck or savings from a proposed rewrite. There were no new
  render errors in the log. The first timing DLL and log are preserved at
  `Builds/Checkpoints/PerformanceAuditFirstTiming-20260919`.
- A second candidate added subphase timings for overlay refresh/layer changes/
  camera render/restore, pointer prepare/event raycast/restore, equipment
  hierarchy/camera render, the stereo render components, and active tool
  gestures. It changes no rendering or control behavior. Release build:
  zero warnings and errors. Built and deployed SHA-256:
  `BDB1F7DE59009C66819220AEC02BEA74DA1A940930B1A4C284DDEB44C719875D`.
  Its tested DLL and log are preserved at
  `Builds/Checkpoints/PerformanceAuditDetailedTiming-20260919`.
- Across ten gameplay windows in the second run, overlay capture averaged
  5.79 ms over 5,380 samples. Applying the UI layer averaged 1.15 ms,
  restoring original canvases/layers averaged 1.52 ms, and rendering the UI
  camera averaged 2.13 ms. The two forced canvas updates averaged 0.45 ms
  each. Pointer work averaged 0.56 ms when valid; event raycasting itself was
  0.13 ms, with the rest largely in temporary canvas preparation/restoration.
  The stereo eye pair averaged 3.25 ms of CPU wall time. Equipment captures
  during computer use reached 9.7–16.9 ms in individual windows, including
  2.5–4.8 ms of hierarchy traversal/array creation. Tool gesture work was
  about 0.01 ms in most windows, though the run did not isolate active-tool
  strokes. These are CPU wall times and do not isolate GPU execution.
- The first optimization candidate caches `GameObject` references for overlay
  descendants and checks their layer before writing it. This preserves the
  capture/raycast route and final layer values while avoiding repeated
  `Transform.gameObject` lookups and redundant layer assignments. Built and
  deployed managed SHA-256:
  `102B8D8A5EDAB6F67CBF003521D7912E273EDD3609073DA9539DC5931EE74BE4`.
  Release build: zero warnings and errors. In the headset comparison the user
  saw no visual or control issue, but no noticeable overall performance gain.
  Gameplay overlay capture averaged 5.03 ms over 6,436 samples, down from
  5.79 ms over 5,380 samples in the prior detailed run. Layer application
  fell from 1.15 to 0.70 ms; total restore from 1.52 to 1.20 ms. The camera
  render stayed about 2.1 ms. This is a measured local gain across differing
  gameplay samples, but later equipment-screen regressions caused us to retire
  this candidate. Its DLL
  and log are preserved at
  `Builds/Checkpoints/PerformanceAuditOverlayLayerAccepted-20260919`.
- The next candidate reused per-panel arrays for temporary equipment layer
  and camera state and skipped redundant layer writes. It still traversed the
  live hierarchy on every capture. Rebuilt and installed managed SHA-256:
  `DE0A9657AC6D8FC4975E10A86035865741037E7F244F9498E9AEA515D74204B6`.
  The user reported black checkout and scale screens; they did not check the
  tablet or scanner, and the computer worked. The failed DLL and log are
  preserved at
  `Builds/Checkpoints/PerformanceAuditEquipmentBlackScreens-20260919`.
  The game was closed and the installed managed DLL was immediately restored
  from the verified overlay checkpoint; its SHA-256 matches `102B8D8A...74BE4`.
  Source was reverted as well. The failed log contains only a computer equipment-panel creation,
  while the prior verified run created checkout and scale panels. No equipment
  capture exception was logged. The candidate changed code after panel
  selection, so the current evidence does not establish why those panels were
  absent. Do not retry this optimization until that discrepancy is diagnosed.
- A retest on the restored overlay checkpoint reproduced black checkout and
  scale screens. The user also reported that tablet/scanner and some other
  tools did not appear. That log again records only a computer capture panel,
  without checkout or scale panel creation or a capture exception. It does
  record crate, bat, sponge, and mop attachments, so the tool report needs
  narrower diagnosis. The overlay DLL and retest log are preserved at
  `Builds/Checkpoints/PerformanceAuditOverlayEquipmentRegression-20260919`.
  The game was closed before installing the earlier detailed-timing DLL
  (`BDB1F7DE...719875D`), whose prior run created checkout and scale panels.
  The installed hash was verified. This is a controlled code-version
  comparison, not a new optimization.
- The detailed-timing comparison log at
  `Builds/Checkpoints/PerformanceAuditDetailedTimingRecovery-20260919` records
  checkout, scale, tablet, and scanner panel creation plus tablet/scanner
  controller attachments, unlike both overlay-build regression logs. No
  capture failure was logged. The user confirmed that everything works in the
  headset on this earlier build.
  The overlay optimization was reverted in source (commit `6be5c79`) to keep
  the branch aligned with the installed earlier build. The exact mechanism
  behind the difference remains unproven. Do not reintroduce the overlay or
  equipment optimization without explaining this regression first.
- `UpdateWorldSpaceCanvasPanels` keeps only the computer `Desktop Canvas`
  whenever it is an in-range candidate. Both failing logs created a computer
  panel, but panel creation is logged only once, and those logs do not prove
  that the computer was still an in-range candidate when other screens were
  black. The first overlay comparison log created both computer and checkout/
  scale panels. The user then tested the verified detailed-timing build with
  the computer interface open and closed: checkout and scale worked in both
  states. This rules out the computer interface's open/closed state alone as
  the explanation for the reported regression. It does not prove the
  in-range exclusivity rule never matters; do not alter it as a fix for this
  regression without evidence of overlapping candidates.
- The selection rule dates to an early performance recovery: capturing the
  computer plus many equipment panels at then-current 20/15 Hz rates had
  reduced gameplay to about 40 FPS. Current captures run at 6/4 Hz and retain
  inactive panel allocations, but lifting the rule without a bounded capture
  strategy could still cause hitches. A later log on the verified detailed-
  timing build created tablet, scanner, checkout, and scale panels before the
  computer panel; it was saved at
  `Builds/Checkpoints/PerformanceAuditComputerOverlapTest-20260919`. A later
  computer-open/closed headset comparison worked in both states; its log is
  preserved at `Builds/Checkpoints/PerformanceAuditComputerOpenClosed-20260919`
  and records computer, checkout, and scale panel creation without capture
  errors. Keep the working detailed-timing DLL installed while investigating
  the failed-build difference.
- The preceding installed managed/native/loader DLLs and VR config are backed
  up at `Builds/Checkpoints/PerformanceAuditBaseline-20260919`; the accepted
  managed rollback hash is `5C7FEEFC805B51B94C470B06D348A09D0772F1E77A1F38CB808BE2EE05957FA8`.
- To measure the original desktop render after the two eye renders, commit
  `5b53ae7` adds an aggregated `DesktopPipelineRender` CPU wall timer around
  the existing `UniversalRenderPipeline.Render` call. It changes no render
  decisions, scene state, UI, controls, settings, or native code. Release build
  passed with zero warnings and errors. Installed managed SHA-256:
  `9ED66705DB3037CE126C1E2C75C85DBB128F58651C4654A34FB85DFD47E32A04`.
  The headset-verified detailed-timing DLL, native/loader DLLs, config, and
  latest log are preserved at
  `Builds/Checkpoints/PerformanceAuditStableAfterRegression-20260919`.
  The user reported that the tablet model appeared but its screen was black;
  other checked equipment worked. Its panel was created and equipment capture
  samples continued without a logged exception, so the exact failure point is
  unknown. The candidate DLL and log are preserved at
  `Builds/Checkpoints/PerformanceAuditDesktopRenderTiming-20260919`. The
  installed DLL and source were immediately restored to the verified detailed-
  timing baseline (source revert `dda3411`). A repeat of the same computer,
  checkout, scale, then tablet sequence worked on the restored baseline. Its
  log is at
  `Builds/Checkpoints/PerformanceAuditTabletRecoverySameSequence-20260919`.
  Across 25 gameplay reporting windows, sample-
  weighted CPU wall times were 4.84 ms for overlay capture (14,616 samples),
  2.95 ms for the eye pair (14,287 samples), and 1.06 ms for each original URP
  call (29,013 samples). There were approximately two original URP calls per
  eye pair; this hook does not identify the individual cameras or measure GPU
  execution. A GPU capture remains necessary before changing rendering.
- RenderDoc 1.45 was tried without changing the verified DLL. Launching the
  game directly through `renderdoccmd capture` started Unity but did not start
  BepInEx, so it could not profile the VR mod. A later `renderdoccmd inject`
  into a normal Steam-launched, BepInEx-active game left the game responsive,
  but pressing F12 produced no `.rdc` file in the requested directory or the
  checked temporary locations. The RenderDoc helper was stopped; the user's
  game process was left running. Do not repeat this VR RenderDoc route without
  new evidence that it can capture this setup. A read-only five-sample Windows
  GPU-engine counter check during play showed the game process's 3D engine at
  about 73% mean utilization and copy engine at about 0.07%; this short sample
  neither attributes costs to passes nor proves GPU or CPU saturation.
- Windows Performance Recorder's `GPU` trace was then attempted for a bounded
  gameplay sample, but it failed before recording with system profiling policy
  error `0xc5585011`. A status check confirmed WPR was not recording, no trace
  file was created, and the game and installed verified DLL were unchanged.
- The active VirtualDesktopXR runtime has its own GPU timestamp path: its
  [OpenXR frame implementation](https://github.com/mbucchia/VirtualDesktop-OpenXR/blob/main/virtualdesktop-openxr/frame.cpp)
  measures application GPU work across `xrBeginFrame`/`xrEndFrame` and sends
  `AppGpuTime` to Virtual Desktop. This is a potential headset-overlay source
  for total app GPU time at the current resolution without modifying this mod.
  It does not identify Unity eye, desktop, UI, or copy pass costs separately.
  We have not yet confirmed which statistics the user's Virtual Desktop overlay
  exposes or collected a sustained in-game GPU-time sample.
- A read-only comparison of the preserved logs shows two distinct failure
  patterns. Both checkout/scale-black runs created only the computer capture
  panel; the matching working run created checkout, scale, tablet, and scanner
  panels. In the tablet-black desktop-timing run, all seven expected equipment
  panels, including the tablet, were created and equipment capture samples
  continued. Panel creation proves the canvas passed selection at least once;
  the aggregate capture count does not prove the tablet texture held visible
  pixels. None of these runs logged a capture exception. The current logs lack
  per-panel selection, activation, and texture-content evidence, so they do
  not identify a shared root cause. The save contains checkout and scale data,
  but that does not establish which live interaction component the mod cached.
  Keep the verified DLL installed; equipment selection needs diagnostic
  evidence before another optimization is tried.
- A selection-only diagnostic candidate was installed for one headset run. It
  logs the existing equipment gate flags and canvas counts every two seconds,
  plus the selected canvas paths and whether computer exclusivity applied.
  It does not change panel selection, capture, rendering, settings, or input.
  Its Release build passed with zero warnings and errors; staged DLL SHA-256
  is `3F6934A894CD55E1385324DD713D56FFA1195B97C3A5C0EB0C6E4F616D457DDC`
  at `Builds/Checkpoints/PerformanceAuditSelectionDiagnostic-20260919`.
  This can locate where checkout/scale canvases are excluded if a regression
  recurs, but it cannot prove whether a captured tablet texture is black.
  The user checked computer, checkout, scale, tablet, and scanner and reported
  that everything looked right. The log records all seven expected panel
  creations and selection entries for each tested device, with no capture
  error. It also shows five checkout canvases eligible and in range while the
  existing cap selected the nearest three; this caused no reported issue in
  this run. Since the prior black-screen failure did not recur, the test does
  not establish its cause. The log is preserved beside the diagnostic DLL.
  The installed DLL and source were then restored to the last verified
  detailed-timing baseline `BDB1F7DE...719875D`. The diagnostic measurements
  are scenario-dependent and do not demonstrate a performance gain.
- The current save has four checkout records and one scale record. The mod's
  `RefreshEquipmentInteractions` caches the first `CheckoutInteraction` found
  with inactive objects included, then uses that single component's `Enable`
  flag for all checkout canvases. That is a concrete multi-checkout selection
  risk: a different checkout could be active while the cached one is not.
  The working diagnostic run does not identify which checkout was cached, and
  this observation does not explain the single-scale black-screen report.
  Do not present it as the root cause of the earlier failures without a
  targeted comparison of the cached and currently active interactions.
- The user supplied an fpsVR screenshot from a later SteamVR/OpenXR run. It
  shows approximately 58 FPS average, 17 ms CPU frame time, and 10 ms GPU
  frame time. The matching game log confirms SteamVR was the active runtime
  with 3871×4116 per eye (175%) and 3840×2160 UI capture (200%); the last
  verified managed DLL was installed. The screenshot and log are
  saved at `Builds/Checkpoints/PerformanceAuditFpsVrSteamVr-20260919`.
  This supports CPU work as the current limit in that SteamVR session. At a
  90 Hz target the frame budget is 11.1 ms, so the GPU time is also close to
  the target even if CPU time is reduced. fpsVR is a SteamVR utility, so this
  screenshot should not be treated as a direct measurement of the earlier
  VirtualDesktopXR runs. The screenshot is one sampled moment, not a p95/p99
  frame-time distribution or a per-pass GPU capture. Across the matching log's
  gameplay windows with at least 100 samples, overlay capture averaged
  4.66 ms of CPU wall time over 2,005 calls and the stereo eye pair averaged
  2.93 ms over 1,739 calls. These scopes are substantial but do not account
  for the full CPU frame time shown by fpsVR.
- To locate the remaining CPU time, a candidate added four aggregated
  wall-time scopes around the bridge's full active `LateUpdate`, pose/camera
  setup, equipment-panel update, and post-capture gameplay/input work. It also
  starts [Unity `ProfilerRecorder`](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Unity.Profiling.ProfilerRecorder.html)
  for broad main-thread, PlayerLoop, script-update, UI, camera, and wait
  markers where the release player exposes them. These markers can overlap;
  their values must not be summed as independent frame costs. They are CPU
  timings, not GPU timings. The candidate makes no rendering, selection,
  resolution, input, or native-code changes. Release build passed with zero
  warnings/errors. The verified baseline DLL/config/log and native/loader
  binaries are backed up at
  `Builds/Checkpoints/PerformanceAuditBroadCpuBaseline-20260919` (managed hash
  `BDB1F7DE...719875D`). The staged managed candidate is at
  `Builds/Checkpoints/PerformanceAuditBroadCpuTiming-20260919`, SHA-256
  `2A6F7991276FD1A99FDA2B5BE2CA68248D076F78E9080C423F5F5359502C0F45`.
  The headset run covered 21 full gameplay reporting windows after startup.
  Sample-weighted CPU wall times were 5.92 ms for the full bridge `LateUpdate`
  (11,835 frames), including 4.89 ms for overlay capture; the stereo eye pair
  averaged 3.02 ms (11,559 frames). Pose/camera setup averaged 0.11 ms,
  equipment-panel update 0.16 ms, and post-capture gameplay/input 0.30 ms.
  These scopes overlap and must not be added. Every attempted Unity profiler
  marker failed to start with `MissingMethodException`, so this run gives no
  `PlayerLoop` or overall main-thread breakdown. The user reported the tablet
  screen floating above its model. A subsequent run on the restored verified
  DLL still showed a slight hover, so the timing candidate is not established
  as the cause. The log records tablet/scanner panel
  creation and attachment, but it has no panel transform or canvas-bounds
  measurements, so it does not identify the placement cause. This candidate
  failed visual validation and was rolled back immediately. Its real-test log
  is saved beside the DLL. The installed managed DLL again hashes to the
  headset-verified `BDB1F7DE...719875D`; native DLL and loader are unchanged.
  The candidate source was reverted to the verified revision. The two
  accidental earlier launches did not overwrite the saved real-test log.
  History review found the accepted tablet/scanner panel placement in commit
  `8f12ead`: tablet placement uses canvas-renderer mesh bounds cached when the
  panel is first updated, while the scanner uses its explicit screen rect.
  This placement code and the recorded tablet attachment offset were identical
  in the working and failed builds. A bad first cached tablet bound is a
  possible explanation, not a demonstrated cause; neither log records the
  bounds, panel transform, or visible screen location. Do not alter its offset
  or bounds logic without a direct comparison from working and failed runs.
- An external Visual Studio CPU sampler attached to the normally launched game
  while the restored `BDB1F7DE...719875D` DLL remained installed. It captured
  about three minutes of normal store gameplay without changing the mod or
  launching the game through the profiler. The `.diagsession`, extracted ETL,
  and contemporaneous BepInEx log are at
  `Builds/Checkpoints/PerformanceAuditCpuSampling-20260919`. The game process
  yielded 72,531 sampled CPU hits; its busiest thread had 15,078 hits. Of
  that thread's samples, 9,999 landed in `UnityPlayer.dll`, 2,947 in
  `GameAssembly.dll`, and 246 in `Il2CppInterop.Runtime.dll`. These are
  **active CPU samples**, not frame wall time. The mod's managed code calls
  Unity engine functions, so `UnityPlayer.dll` cannot be labeled base-game
  work. The next busiest sampled thread had 10,414 hits, including 4,845 in
  `UnityPlayer.dll` and 2,035 in `d3d11.dll`; another thread had 7,007 hits,
  including 6,292 in NVIDIA's user-mode driver. This distribution identifies
  busy game, render, and driver work on this machine, but its module-level
  summary cannot attribute the engine work to
  individual game or mod call paths. This capture ran on the user's current
  NVIDIA/AMD-equipped PC; conclusions and any eventual fix must remain valid
  on other CPUs, NVIDIA GPUs, and AMD GPUs. The user reported that the tablet
  screen still hovered slightly on the restored build; all other checked
  behavior was fine.
  PerfView exported managed call-stack samples from the same ETL. Within the
  mod's visible managed stacks, `D3D11OpenXRBridgeProbe.LateUpdate` had 6.59 s
  inclusive sampled CPU time and `CaptureGameplayUiToPanel` 4.84 s over the
  trace; `RenderScheduledEyes` had 3.17 s. This supports the earlier ordering
  of overlay capture ahead of eye scheduling in sampled mod code. Native
  Unity work appears in `UnityPlayer.dll` and is not reliably attached to the
  managed caller in this export, so these inclusive numbers are incomplete
  and must not be converted to per-frame savings. The PerfView CSV is saved
  beside the ETL.
- The user's 18-second tablet video (`C:\Users\Dustin\Downloads\Video Project 91.mp4`)
  shows the VR display and the tablet body occupying separate planes, with
  the apparent gap changing as the tablet rotates. Representative frames are
  saved at `Builds/Checkpoints/TabletAlignmentVideo-20260919`. Read-only
  inspection of the installed game's `level3` scene asset identified
  `Tablet/Canvas/Tablet Screen` as an active `RectTransform`, size
  `65 × 109.727` canvas units, local position `(0, 0, -0.0051)`, and local
  scale approximately `0.0023987`. The tablet mesh spans local Z
  approximately `-0.00295` to `0.00584`; the explicit screen rectangle sits
  just beyond that surface. The scanner has an analogous `Scanner Screen`
  rectangle that the mod already uses for panel placement. The tablet path
  instead caches bounds from rendered canvas meshes. The asset and video
  identify a precise screen surface and a real alignment fault, but do not
  prove the live cached mesh bounds are wrong. A diagnostic candidate therefore
  logs the tablet panel's current offset, dimensions, and plane alignment
  against the screen rectangle up to 40 times at 0.5-second intervals. It does
  not change placement, capture, selection, input, or native code. Release
  build: zero warnings/errors. Verified baseline DLL/log and native/loader are
  preserved at `Builds/Checkpoints/TabletAlignmentGeometryBaseline-20260919`.
  The candidate DLL is staged at
  `Builds/Checkpoints/TabletAlignmentGeometryDiagnostic-20260919` and installed
  with matching hash `9AB1A61230E79A8B5F11E007A17FEA5F9DF5A30808B659FB138668D4E48D1C5D`.
  The headset run measured 40 tablet poses: its panel was consistently
  5.6 mm sideways and 11.2 mm wider than the native screen rectangle, with
  equal height and parallel planes. It was usually 6.2 mm off the native
  screen plane; one rotation put it 5.8 mm on the other side because the
  panel normal flips toward the viewer. The user reported scanner, checkout,
  and scale normal, while the tablet gap remained. The log is saved beside
  the diagnostic DLL. This directly identifies incorrect positioning and
  width from the mesh-bounds anchor, and a depth jump from the existing
  viewer-facing offset. The targeted candidate uses the same explicit-screen
  rectangle placement already used for the scanner, finding `Tablet Screen`
  beneath the tablet canvas. It uses the rectangle's center, axes, width, and
  height and the scanner's 0.5 mm surface separation. Tablet capture and input
  remain unchanged, as do all other equipment paths. If the tablet screen
  child is absent in another game version, it falls back to the old mesh-bounds
  path. Release build passed
  with zero warnings/errors, and the candidate DLL is staged at
  `Builds/Checkpoints/TabletAlignmentScreenAnchorCandidate-20260919` with
  deployed SHA-256
  `71F02CDEEDB3A5A1108803B3677917E0C8A41786B28A0B5663540BADDC62D8FB`.
  The user tested this build in the headset and reported the tablet screen
  fixed, its full UI visible and selectable, and scanner, checkout, and scale
  all working. All 20 logged tablet poses matched the native screen width and
  height, with zero lateral/vertical offset, a 0.5 mm plane separation, and
  parallel planes; no capture error was logged. The short log records tablet
  and scanner panel creation, while checkout and scale confirmation comes from
  the user's visual check. This is now the headset-verified tablet baseline.
  Bounded geometry logging remains in this DLL and can be removed in a later
  headset-validated build.
  The verified baseline remains at
  `Builds/Checkpoints/TabletAlignmentGeometryBaseline-20260919`.
  Hardware-specific offsets were not used; the explicit game geometry should
  work across headset and PC specs, including NVIDIA and AMD GPUs.
- A no-overlay-layer candidate (`e12e9c4`, managed SHA-256
  `3692DEE1A10A876DB527BA5E523742C83C4995C6A2E1EAFC37F6A78B51AD59C9`)
  removed gameplay UI descendant layer changes and their periodic snapshot.
  The documented screen-space culling exception and the menu-eye path made
  this plausible, but did not prove equivalence for the gameplay capture
  camera. The user saw a possible small performance gain, but the main-menu
  white cursor square, pause menu, and pricing screen disappeared. The game
  was closed; its log and DLL were saved at
  `Builds/Checkpoints/PerformanceAuditNoOverlayLayerCandidate-20260919`.
  The installed managed DLL was immediately restored from
  `Builds/Checkpoints/PerformanceAuditNoOverlayLayerBaseline-20260919` and
  rehashed to the verified `71F02CDE...D62D8FB`; source revert is `b1c1828`.
  The failed log records `SettingPriceCanvas` opening, overlay canvas counts
  changing, and continuing capture without a capture exception, so the UI
  activation path ran but its image was absent. Read-only `level1`/`level3`
  scene inspection found many overlay canvas roots on layer 0, including
  `Escape Menu` and `Setting Price Canvas`; the mod-created cursor canvas also
  defaults to layer 0. The capture camera's culling mask contains only layer
  5. Removing the layer normalization left those roots outside the camera's
  intended capture set, explaining the visual regression. The older menu-eye
  path renders directly into eye cameras and is not equivalent to this
  dedicated layer-5 capture. The candidate's shorter overlay wall times are
  confounded by missing UI and cannot be counted as an acceptable gain.
- The next candidate uses the failure's identified root-layer requirement.
  Read-only `level1`/`level3` asset traversal found that `Escape Menu`,
  `Setting Price Canvas`, `Ingame Canvas`, and other overlay roots start on
  layer 0; their inspected descendants contain CanvasRenderers and no 3D
  Renderer components. The mod-created white cursor canvas also starts on
  layer 0. This supports changing only each active overlay canvas root to
  layer 5 for capture, then restoring its actual layer. Descendant layers are
  left alone, and the once-per-second descendant traversal is removed. A
  dynamically created visual could still differ, so runtime appearance and
  interaction are unverified. Canvas modes/cameras, UI texture size, pointer,
  equipment capture, and native code remain unchanged. Release build passed
  with zero warnings/errors. Installed/staged managed SHA-256:
  `259CFA0AD4589AF65D70CF409EFCE416469E70B018AAA8A36A15B0A19AABFD48`.
  The previously headset-verified tablet build and log are backed up at
  `Builds/Checkpoints/PerformanceAuditRootOnlyOverlayBaseline-20260919`;
  candidate DLL is at
  `Builds/Checkpoints/PerformanceAuditRootOnlyOverlayCandidate-20260919`.
  Headset validation must cover the main-menu white square, pause and pricing
  screens, HUD/tutorial, controller pointer, and computer/checkout/scale/
  tablet/scanner before comparing timing or FPS.
- The user headset-tested that root-only candidate and reported the visual and
  control paths working. Any perceived performance gain was very small. Its
  logged layer-change work was about 0.015 ms/frame in sustained gameplay,
  but UI capture still took about 4 ms/frame across the sampled gameplay
  windows. The candidate is therefore retained as a validated incremental
  improvement, not a solution to the frame-rate target. The exact FPS gain
  cannot be isolated from runs with different scenes or player activity.
- The user observed a roughly 10 FPS loss when switching on the store lights.
  A controlled High-quality run at the unchanged 175% eye and 200% UI scales
  is saved at `Builds/Checkpoints/PerformanceAuditLightsHigh-20260919`.
  After warm-up, five stable 10-second windows averaged 530.4 overlay and
  stereo-eye samples/window; after the logged light-switch interaction, four
  stable windows averaged 424.0, with a 447-sample transition window omitted.
  The corresponding stereo-eye-pair CPU wall time rose from 3.066 to 3.857
  ms/frame, and overlay capture rose from 2.766 to 3.087 ms/frame. The timing
  sections explain only about 1.1 ms of the roughly 4.7 ms/frame implied by
  the frame-rate difference. The user's 112-second video shows the lights off
  at 15–45 seconds and on from about 65 seconds in a similar store view.
  Representative fpsVR readings are 52–54 FPS, 17–18 ms displayed CPU time,
  and 1.7–1.8 ms displayed GPU time before; 42–43 FPS, about 19–21 ms CPU time,
  and 1.8–2.1 ms GPU time after. This supports a predominantly CPU-side cost
  or CPU waiting when the store lights are on. The uninstrumented game/URP
  work and exact runtime light count are still unknown. The fpsVR GPU figure
  is reported as displayed; it is not an isolated per-eye shader cost. Static asset
  inspection found 373 scene Light components, most of which are inactive
  exterior street lights; that number must not be described as store lights.
  The saved `5_InteriorSpotLight/Light` prefab is a real-time spotlight with
  shadows disabled, but its runtime instance count and relation to the switch
  remain unmeasured. Do not alter light shadows, range, count, or quality
  without equivalent-appearance evidence and a measured cause.
- Read-only `Assembly-CSharp` IL2CPP interop inspection identifies the game's
  `StoreLightManager.m_InteriorLights` list and `m_IsOn` state, along with each
  `InteriorSpotLight.m_Light` object. A temporary diagnostic now samples this
  list once per 10-second timing report and counts active objects, enabled
  `Light` components, and enabled lights with shadows. It makes no light or
  render changes. The Release build passed with zero warnings/errors;
  deployed/staged managed SHA-256 is
  `8BDA13A5712B371FFFB7B67BBFE48A12211CEE8AFD98E61893A8835BCCF928E8`.
  The exact headset-verified root-only DLL is backed up as immediate rollback
  at `Builds/Checkpoints/PerformanceAuditLightCensusCandidate-20260919`.
  The completed headset run log, saved beside the DLLs, records 15 registered
  interior spotlights, with zero active/enabled while off and all 15
  active/enabled while on. None of the enabled lights cast shadows. Five
  stable off windows averaged 538.6 stereo-eye samples/10 seconds, 3.059 ms
  stereo-eye-pair CPU wall time, and 3.165 ms overlay capture. Four stable on
  windows averaged 441.75 samples, 3.947 ms eye time, and 3.254 ms overlay
  capture. The 444-sample first-on window was excluded as transitional.
  This confirms the switch state and points away from the overlay as the
  dominant light-related cost. Game main-thread or render-thread work outside
  these scopes remains unmeasured. The exact verified DLL was restored and
  hash-checked immediately after the run; diagnostic code was removed from
  the current source. The user noticed no visual/control difference in this
  limited run but did not recheck every equipment/UI path.
- A camera-event delegate candidate was built and briefly staged, then
  rejected before headset testing: read-only inspection of the installed
  `Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate` showed it rejects
  value-type parameters, while the callback requires
  `ScriptableRenderContext`. The exact verified DLL was restored and source
  reverted in `f1e1f6f`.
- A separate diagnostic instead used optional Harmony hooks on Unity's
  begin/end camera render methods. The hooks attached in the headset run,
  and the user reported equipment seemed fine. No render or light decision
  changed. The log at
  `Builds/Checkpoints/PerformanceAuditCameraHooksCandidate-20260919`
  shows four stable off windows averaging 544.25 frames/10 seconds and six
  stable on windows averaging 438.83. Corresponding per-frame CPU wall times:
  Main Camera 1.408 to 1.831 ms, VR eye pair 3.430 to 4.200 ms, overlay
  capture 3.024 to 3.233 ms, and minimap approximately 0.39 to 0.40 ms.
  The 506-frame transition window and later equipment interactions are
  excluded. Those measured increases total roughly 1.4 ms of the roughly
  4.4 ms/frame implied by the rate difference. About 3 ms remains in game
  loop, render preparation outside these hooks, driver waits, or other
  unmeasured work; the hooks cannot attribute it. The exact verified DLL
  was restored and hash-checked after the run, and diagnostic code was
  source-reverted in `5e19c08`. No production lighting change was made.
- The earlier external Visual Studio CPU sample (from different gameplay,
  with no recorded light-switch state) contains active Unity engine samples
  in `IsSpotLightCulledByFrustum`, `AddLight`, and `CullPerObjectLights`, along
  with render-object preparation and driver work. These function names show
  that light and render setup run on the CPU; they cannot attribute the new
  3 ms remainder or justify changing the 15 lights. A controlled native CPU
  sample split into marked off/on intervals is the next attribution step.
  It should attach externally to a user-launched game, keep the verified DLL
  installed, and compare per-thread native stacks in the two intervals.
  The WPR GPU route previously failed with system profiling policy error
  `0xc5585011`; the prior Visual Studio CPU sampler succeeded. Native desktop
  app control is unavailable in this session, so this profile is not yet
  captured. Do not substitute another lighting tweak for the missing trace.

## Evidence and limits

- At the start of the audit, the installed managed and native DLL hashes
  matched the accepted values in `CurrentStatus.md`:
  `5C7FEEFC...EE05957FA8` and `122E3543...64AEDE84C`. That pre-audit log
  predated the managed cleanup and contained gesture diagnostics, so it was
  not a clean performance sample. The final installed managed DLL is the
  headset-verified diagnostic-free build recorded above.
- The active config and latest log show 175% eye resolution
  (`3871×4116` per eye), 200% UI capture (`3840×2160`), and TAA. These are
  3.06 times the eye pixels and 4 times the UI pixels of the 100% settings.
  That is real render/copy workload, but changing these settings may change
  appearance. The fixed `renderScale=0.70` first-frame log string does not
  itself prove a 0.70 URP render scale: the constant is used only in that log.
- `DiagnosticFindings.md` documents earlier measured regressions from per-frame
  scene searches (about 72 to 40, then 30 FPS in prior candidates), and later
  progressive hitching from panel allocation/churn and verbose logging. Those
  causes were addressed and physical testing confirmed the first hitch fix.
  They establish regression-sensitive areas, not the cause of today's rough
  performance.
- The current log has startup/status counters but no sustained CPU/GPU frame
  timings. The reported 240 `targetFrameRate` is a requested desktop setting,
  not proof that 240 frames render. The first OpenXR display period in that log
  is startup state and cannot establish sustained headset refresh. The prior
  89–90 Hz observation in `CurrentStatus.md` was for a different tested session.

## Ranked opportunities that preserve image quality

### 1. Remove repeated overlay hierarchy changes and canvas rebuilds

`D3D11OpenXRBridgeProbe.CaptureGameplayUiToPanel` (lines 3844–3949) runs
every Main Menu/gameplay frame with an overlay. It applies VR layer 5 across
every cached descendant, changes root Canvas camera/render mode, calls
`Canvas.ForceUpdateCanvases`, renders a separate UI camera, restores all of
those properties, then forces another canvas update. The last log enumerated
roughly 2,200 overlay transforms in gameplay. When the laser is over a captured
overlay, `ProcessControllerUiPointer` (2244–2310) temporarily binds the
canvases to the capture camera and forces two more canvas updates for the
raycast. This is directly proven, repeated CPU/UI rebuild work at full frame
frequency. The detailed headset run measured about 5.79 ms per overlay
capture, including about 1.15 ms applying layers, 1.52 ms restoring state,
2.13 ms rendering its camera, and two canvas updates of about 0.45 ms each.
The headset-verified tablet-anchor build's short run still measured roughly
4.6–5.1 ms per overlay capture in its final reporting windows; the tablet fix
did not target this cost. The earlier cached-object/redundant-write variant
reduced this scope by about 0.76 ms in different gameplay samples, produced
no noticeable FPS gain, and later coincided with missing equipment panels.
Its causal role remains unproven. Do not redeploy that variant as a performance
fix. A worthwhile larger gain would need to remove substantial capture work,
likely both layer/canvas state changes and some auxiliary camera cost, while
preserving image and input behavior. The current measurements give an upper
bound on this route, not a predicted FPS increase.

Measure the layer/camera changes, each canvas update, capture camera render,
and pointer preparation separately. Design a persistent capture/raycast
representation, or maintain separate stable layer/camera state so that the
same image and pointer coordinates are produced without flipping thousands
of objects every frame. Preserve the accepted fixed-layout Pause/Settings,
Main Menu, HUD/tutorial, and pricing paths; past pointer-offset and TAA blur
regressions make a broad rewrite inappropriate without screenshots and headset
checks. Dirty-driven capture is promising only for UI proven unchanged; HUD
and animated widgets still need same-frame updates.

### 2. Reuse pointer raycast storage and avoid redundant pointer setup

`ProcessControllerUiPointer` creates a new IL2CPP `List<RaycastResult>` on
each valid pointer frame (line 2288). The capture-camera rebinding and canvas
updates above happen on the same path. Reusing and clearing a persistent list
is a contained allocation fix; then profile whether the full pointer setup can
share work with UI capture while preserving current hover/click behavior.
`LateUpdate` also allocates two-element position and rotation arrays each
frame (around line 3181). Those are small but needless GC pressure.

### 3. Cache equipment capture hierarchies and limit rebuilds to changes

Active equipment captures run at 6 Hz for the computer and 4 Hz for other
screens (`UpdateWorldSpaceCanvasPanel`, 4947–5008). Each capture fetches all
descendant transforms and canvases, creates several arrays, reassigns layers
and cameras, calls `Canvas.ForceUpdateCanvases` twice, and renders an auxiliary
camera. The computer source can be a large hierarchy. Cache per-panel
descendants and original state, invalidating on a verified hierarchy change;
measure the canvas rebuild and camera render separately. Retain current
capture resolution and the established 6/4 Hz behavior until visual testing
proves a different schedule equally responsive. Existing panel textures are
already retained when inactive; preserve that fix.

### 4. Profile the third (desktop) world render and full-resolution eye copies

`UniversalRenderPipelineStereoPatch.Prefix` calls `RenderScheduledEyes`, which
manually renders both eye cameras (`D3D11OpenXRBridgeProbe`, 3752–3832), then
lets the original URP call render the normal desktop camera. This suggests
three world-camera passes during gameplay, plus UI capture. The native loop
copies each Unity eye texture to an OpenXR swapchain image (`OpenXRProbe.cpp`,
2150–2200); at 175% that is two full-resolution GPU copies per submitted
frame. These are plausible GPU costs, but neither has an isolated timing yet.

First capture per-camera GPU timings and a representative RenderDoc frame.
If the monitor render is substantial, investigate a display mirror based on a
completed eye image while verifying monitor/UI usability and Unity game logic.
If eye copies dominate, investigate direct swapchain rendering only as a
separate native milestone: texture lifetime, format, brightness, runtime
compatibility, and frame synchronization make that a high-risk change. Do not
remove an eye copy or desktop pass on source inspection alone.

### 5. Narrow active-tool physics work after profiling

Bat and sponge contact constraints run while those tools are visible
(`PhysicalToolGestures`, 269–620). They make multiple `SphereCastNonAlloc` and
overlap queries and up to three `ComputePenetration` passes using broad `~0`
masks. The arrays are already reused, and mop/sponge cleaning queries use
interaction layer masks. Profile bat/sponge-equipped frames against empty
hands, then cache stable mesh/component lookups and consider narrower collision
masks only after measuring all accepted contacts: walls, products, employees,
customers, pedestrians, windows, and dirty spots. An overly narrow mask would
silently regress physical contact.

### 6. Remove small native per-frame allocations if CPU samples justify it

`OpenXRProbe.cpp` creates `std::vector<XrView>` and projection vectors in the
frame callback (about 2026–2135), copies a two-view vector, and maintains a
64-entry pose history with front erasure. Fixed stereo arrays and a ring buffer
would avoid this work without changing pixels. This is lower priority than
Unity UI and rendering until CPU samples show it matters.

## Single pass stereo: viable in principle, an architectural project here

Unity's URP supports single pass instanced stereo when rendering is driven by
an XR display provider: both views render into slices of a texture array, with
shared scene traversal and compatible shaders. This mod instead creates two
ordinary Unity cameras/textures, calls `RenderSingleCamera` separately for
each eye, and hands those textures to its own native OpenXR bridge. Changing a
stereo setting alone cannot merge those calls. It would require an XR display
integration or a substantial custom URP stereo path, plus compatible game and
mod shaders, per-eye TAA/UI handling, instanced product rendering, and native
submission changes. Pixel shading in both eyes would still occur, so benefit
is likely larger for CPU/culling/draw overhead than for high-resolution GPU
pixel cost. Profile those costs first; prototype on a preserved baseline only
if the render passes are a major measured bottleneck.

References: [Unity stereo rendering](https://docs.unity3d.com/2023.2/Documentation/Manual/SinglePassStereoRendering.html),
[Unity XR SDK display subsystem](https://docs.unity3d.com/2022.3/Documentation/Manual/xrsdk-display.html), and
[single pass shader requirements](https://docs.unity3d.com/2022.3/Documentation/Manual/SinglePassInstancing.html).

## September 19 diagnostic cleanup

The last headset-verified managed build (`259CFA0A...19AABFD48`) still included
the temporary `PerformanceAuditTiming` hooks around pointer raycasts, stereo
eye rendering, UI capture, equipment capture, and physical tool gestures. It
sampled timestamps during normal play and wrote 217 `[PerformanceAudit]` lines
in the saved run. A bounded tablet geometry diagnostic also logged 15 lines.
Those were inadvertently left in the working build. They have been removed
without changing the wrapped rendering, input, equipment placement, or tool
logic. The earlier camera/light census hooks were already source-reverted.

Release build passed with zero warnings/errors. Managed SHA-256
`8052D471C9692B0A63EF7864716CE3184BFD78AD613A7CAB47B13355383B5F7E`
is installed and headset-verified by the user; the exact prior DLLs and log
are saved at `Builds/Checkpoints/PerformanceAuditCleanupBaseline-20260919`.
A clean rebuild with `SourceRevisionId=3faf067c5e8bd84d3defd1714a913033cebdf340`
reproduced the installed DLL byte for byte. Building on a later commit changes
the SDK-generated Git revision metadata but not the compiled code.
The once-per-second native status poll remains for
operational health; it logs the full status only at startup or on failure. The
native timing-stat export is not called by the managed plugin. No native DLL,
OpenXR loader, resolution, or quality setting was changed. There is no measured
FPS claim for this cleanup.

## Measurement sequence if performance work resumes

1. Preserve the current DLL/config/log baseline and record the exact headset
   runtime, refresh rate, eye/UI scales, AA, brightness, and desktop size.
2. Capture repeatable 2–3 minute segments in normal store movement, computer
   use, checkout, and bat/sponge/mop use. Record headset app FPS, reprojection,
   CPU/GPU frame times (median, p95, p99), Unity GC allocations/collections,
   and the native `openXRFrames`, `unityStereoRenders`, and
   `repeatedUnityFrames` deltas. Record values after warm-up.
3. Add scoped, aggregated diagnostic timing to one candidate at a time for
   overlay capture/rebuild, pointer raycast, equipment captures, eye renders,
   desktop render, and native copy/wait. GPU timestamp queries or a RenderDoc
   capture are needed to distinguish GPU time from CPU submit/wait time. Avoid
   per-frame log lines; that previously caused hitching.
4. Change one measured bottleneck at a time on this branch. Compare identical
   settings and scenarios against the baseline; test a 10–15 minute soak for
   progressive hitching and culling/lighting flicker. Have the user validate
   the headset image, UI clarity/alignment, computer/checkout, and physical
   tool contacts before accepting a candidate.

## Not recommended as a free optimization

- Lowering eye/UI resolution or changing TAA can improve speed but may reduce
  clarity or alter shimmer. The 175%/200% settings should be an A/B diagnostic,
  not described as a quality-neutral fix.
- Reducing UI capture rates or tool collision checks without measuring visible
  changes can introduce lag or missed contact.
- Restoring MSAA, replacing billboard foliage, or changing relative
  `GL.invertCulling` repeats previously documented visual failures.
