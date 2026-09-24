# Supermarket Simulator VR — Current Status

Last updated: September 23, 2026

## September 23 final prerelease cleanup and public-release handoff

The complete headset-accepted prerelease feature set is ready to merge. Newly
added test event logs for vehicles, online-order B timing, controller-ray proof,
reflection-pass proof, camera-setting changes, and center-reticle suppression
were removed together with their tracking flags. Permanent startup compatibility
reporting and bounded failure logs remain. Source contains no temporary
calibration hotkey, performance timer, development scanner, or per-frame test
log stream. The managed Release build passes with zero warnings and errors.

All calibrated runtime values needed for normal play are in managed source:
online-order paper and bag poses, tablet and garbage-bag poses, bat pose, and
vehicle camera defaults. The settings UI, controller visuals, aim suppression,
and VR keyboard are generated or compiled into `SupermarketSimulatorVR.dll`.
The native `SupermarketSimulatorVR.OpenXR.dll` and pinned Khronos
`openxr_loader.dll` remain required beside it because they are native runtime
components. The first-public-release checklist and complete feature handoff are
in `Notes/PublicReleaseHandoff.md`. The installed headset-tested native hashes
remain `C87FED9C...E06797` for the bridge and `66946EA6...932DF` for the loader.
A clean native rebuild produced a different PE timestamp/hash and was not
deployed over that verified baseline.

## September 23 online-order Back / Cancel split and controls guide

The headset-tested online-order B mapping is accepted. A quick B press exits
the online-order tool through the existing VR Back route. Holding B through the
0.50-second native cancel threshold cancels the order, and releasing that hold
does not also invoke Back. The run log records successful short presses at
0.10-0.14 seconds and held releases at 0.96-0.97 seconds with Back suppressed.
The user confirmed the behavior works. The installed managed DLL SHA-256 is
`0C8641356A4D8F8265D02D8A3CB1F374E971FB28D13E573C3F8AE0C4795F21F9`.
The accepted DLL, source patch, config, native runtime files, and headset log
are archived at `Builds/Checkpoints/OnlineOrderShortBackCandidate-20260923`.

`Docs/Supermarket Simulator VR Controls Guide.docx` now documents the verified
quick-press/hold B split, the first-person defaults for the sedan and pickup,
and the enabled-by-default Physical Skateboard option. The complete nine-page
guide was rendered and visually inspected with no clipping, overlap, or broken
tables.

## September 23 prerelease performance safe pass

Eight incremental managed-code performance candidates were headset-tested and
accepted on `codex/final-prerelease-polishing`. The final installed managed DLL
SHA-256 is
`2EA2199EDC38F76AF6C4B20693A620169C913E4E08D34FFD9705306352EF45FD`.
The seven-change safe-pass checkpoint is archived at
`Builds/Checkpoints/PrereleasePerformanceSafePassAccepted-20260923`. The final
DLL, current config, successful test log, native binaries, and working-tree
patch are archived at
`Builds/Checkpoints/PrereleasePerformanceCaptureArraysCandidate-20260923`.

The accepted changes reuse the per-frame eye-pose arrays and controller UI
scratch collections; cache stable held-tool roots, the bat mesh filter, and URP
camera components with scene/binding invalidation; cache stable tablet,
scanner, and notebook panel metadata; remove per-frame panel-selection delegate
allocations; classify discovered world-space canvases once per one-second
refresh; and reuse the refresh scratch lists and result arrays while their
sizes remain stable. Dynamic controller state, carried objects, active trash
bags, notebook selection, canvas activation, distance checks, and the global
canvas discovery remain live. The final isolated candidate also reuses each
panel's layer, camera, and plane-distance restoration arrays. Unity still
returns fresh descendant-transform and child-canvas arrays for every capture,
so live hierarchy changes cannot become stale.

The user validated each candidate independently, including tools, menus,
scene reloads, stereo/AA, checkout, scale, computer, tablet, scanner, online
orders, and the loading-area/Storage landmark panels. The final run log has no
managed exception or capture failure and records dynamic overlay counts plus
the expected panels before and after a main-menu reload. No controlled frame
time measurement was collected, so this pass proves removal of avoidable work
and functional compatibility but does not establish an FPS gain.

Caching the live per-capture descendant-transform or child-canvas results
remains deferred. A September 19 experiment combined cached layer objects,
skipped writes, reusable state, and changed restoration behavior and coincided
with black checkout and scale screens; its exact failure mechanism was not
established. The isolated restoration-array reuse accepted here does not cache
those hierarchy results or skip layer writes.

The accepted headset-tested build adds physical vehicle controls while keeping
the analog controls as fallbacks. Holding both grips steers the sedan and
pickup truck like a wheel and the scooter and bike like handlebars; releasing
either grip immediately returns steering to the left stick. The sedan's
separate steering-wheel mesh follows the measured hand rotation. The truck's
wheel is part of a combined mesh and is intentionally left visually static.
The Vehicles settings tab provides independent camera offsets for the sedan,
pickup truck, and scooter, plus separate first/third-person choices for the
sedan and pickup truck.

The skateboard now accelerates from a backward stroke made while holding
either grip. Moving that hand forward about 5 cm, or releasing and holding the
grip again, rearms the next stroke. The left controller's pointing direction
steers without requiring its grip; right trigger and the left stick remain
fallback acceleration and steering, left trigger brakes/reverses, and A jumps.
The final diagnostic headset run recorded 900 valid left-aim samples, 10 pump
strokes, steering from -0.50 to 0.83, and a maximum native board speed of
11.47. The user confirmed the resulting steering and pumping behavior works
great. Temporary per-frame diagnostics were then removed, the Release build
passed with zero warnings/errors, and the installed clean DLL SHA-256 is
`7D651CC8B49D49860CC1C4C341DE336458304360384824FB81B49DD1C4A6C300`.
The accepted clean DLL and source are at
`Builds/Checkpoints/PhysicalSkateboardAccepted-20260923`; the exact
headset-tested diagnostic build and its evidence are at
`Builds/Checkpoints/PhysicalSkateboardAcceptedDiagnostic-20260923`. The
controls guide was updated and all nine rendered pages were visually checked.

The accepted headset-tested build addresses three online-order issues.
After the bag is placed, the native interaction becomes disabled while
`PlayerObjectHolder.CurrentObject` may still reference that bag. The VR trigger
router now returns the right trigger to ordinary `PlayerInteraction` for world
targets, while keeping the placement press owned until release. When the
native online-order ray identifies a trash bin, right trigger calls the native
`OnUse` action for disposal; product grabs still call `OnTake`. The stereo
notebook capture now shows only the canvas belonging to
`OrderNotebookContainer.CurrentInstance`, leaving the game's swap action in
control of the selected page. Release build passed with zero warnings/errors;
installed SHA-256 is
`A95D89031635AEC11BA320ABBB1FAA6B88ABBB5AC512FFCCC80A2FCEE8B69D07`.
The accepted DLL, source, and available post-test log are at
`Builds/Checkpoints/OnlineOrderPostPlaceAccepted-20260920`; the exact prior
DLL, source, and run log are at
`Builds/Checkpoints/OnlineOrderPostPlaceBaseline-20260920`. The user confirmed
post-placement normal interactions, trash-can disposal, and selected-page-only
visibility all work in the headset. The available log was overwritten by a
later startup and does not retain those gameplay actions, so acceptance is
based on the user's physical test and the exact matching installed DLL hash.

The user calibrated the left-held tablet and garbage bag in the headset. The
last locked tablet pose is position `(0.0338,0.0211,-0.0147)` and quaternion
`(0.219885,0.084026,-0.648775,0.723659)`; the garbage bag pose is position
`(0.0020,-0.0596,-0.4430)` and quaternion
`(0.585625,0.311538,0.213728,0.717152)`. The calibrated runtime DLL, source,
and log are at `Builds/Checkpoints/TrashTabletCalibrationAccepted-20260920`.
These poses are now baked into the attachment path and the temporary calibration
controls are removed. Release build passed with zero warnings/errors; the
installed baked candidate SHA-256 is
`3172CC713B2284A9C1B3BCF6AB6C5C96AFA7279BB97434270EE45080265D1633`.
It is saved at `Builds/Checkpoints/TrashTabletBakedCandidate-20260920`.
Headset confirmation of the baked build is pending.

The garbage bag model now follows the left controller while the local trash
interaction is active. The user confirmed this in the headset. The log records
attachment of `Camera Pivot/Trashbag/SM_Trashbag` to the left grip, a native
trash-use release, B cancellation, and restoration of the original model pose.
Accepted DLL SHA-256 is
`B1702C299DF50140F6CC1AB4489A7E66DA3FF65AE5C49D40D4DE39CB4EE9C99B`.
The exact DLL, source, and run log are at
`Builds/Checkpoints/TrashBagLeftAccepted-20260920`. The user next requested
temporary pose calibration for this bag and for the left-held tablet.

The sponge now slides along a contacted window while retaining the physical
collision check against the window and other objects. The user confirmed in
the headset that this fixes the sticking during wiping. The original sweep
limited the entire motion to its first contact fraction, which also removed
motion parallel to the glass. A sponge-only tangent sweep now applies the
remaining parallel movement; the existing overlap correction still runs, and
the bat retains its original path. Release build passed with zero warnings and
errors. Installed SHA-256 is
`9A0F94F1A626716DF519CE7D861B6079FB8009823B927DFA1968478EBB6EE6E6`.
The accepted DLL, source, and run log are at
`Builds/Checkpoints/SpongeSlideAccepted-20260920`. The exact pre-change DLL
and source are at `Builds/Checkpoints/SpongeSlideBaseline-20260920`.

The accepted headset-tested build depth-tests the loading-area marker, Storage
sign, tablet screen, and scanner screen against world objects. The user
confirmed movement works and those four surfaces no longer show through
objects or buildings. The run log records all four panels using
`Universal Render Pipeline/Unlit` with `depthTested=True`, a locomotion event,
and no panel fallback or managed exception. The prior URP candidate stopped
movement because `Material.SetOverrideTag` threw in the game's IL2CPP interop;
this build removes that call and catches panel material setup failures. Release
build passed with zero warnings/errors; installed SHA-256 is
`A81676490E9639AB9A082BBE961B34E50C27C5BE57A91AEC4E25A41924F66394`.
The accepted DLL and run log are at
`Builds/Checkpoints/PhysicalCanvasOcclusionAccepted-20260920`.

The accepted headset-tested build shows the loading-area outline and Storage
sign during normal play. Both are World Space canvases in the game scene, so
the mod captures those two exact canvases within 16 m. The user confirmed they
appear, and the log records creation of both capture panels. The next reported
issue is that these panels, plus the tablet and scanner screens, show through
occluding world geometry. See `DiagnosticFindings.md` for the source paths.

This is the authoritative handoff for continuing development. Read this file
first, then consult `DiagnosticFindings.md` when the reasoning, runtime evidence,
or regression history behind a system is needed.

## Online-order paper and bag

The accepted headset-tested build maps the held online-order
bag controls to X close/tag, left/right grip swap previous/next, B hold cancel,
short Y drop, and held Y throw all. Release build passed with zero warnings/errors and
installed SHA-256 is
`B7B840173E759924B4749E11546C7A2E27A8235EF059F22952445513C4F40889`.
The user reports all mapped actions seem to work. The exact DLL and run log
are saved at `Builds/Checkpoints/OnlineOrderBagButtonsAccepted-20260920`.
The user then found that a bag placed on the floor shows the native Take hint
but right trigger cannot pick it up. The run log shows
`OnlineOrderInteraction.Enable=False` after placement while
`PlayerObjectHolder.CurrentObject` still reports an `OrderPaperBag`; the mod's
trigger ownership suppresses the normal click. A targeted pickup candidate is
now installed: when the online-order interaction is disabled and the current
native interactable is an `OrderPaperBag`, right trigger is allowed through
`PlayerInteraction.ClickSimulate`. The Release build passed with zero warnings
and errors; installed candidate SHA-256 is
`12DE49CC9AA796EE2C534CF0C303A8DBFB685C930F4D0D5046199E3316CEF167`.
The user confirmed headset pickup works. The exact DLL and log are saved at
`Builds/Checkpoints/OnlineOrderBagPickupAccepted-20260920`.
The next reported issue is that menus and the tool wheel remain unavailable
after putting the bag on the floor. The button router still treats the stale
`CurrentObject` bag reference as button ownership even after
`OnlineOrderInteraction.Enable=False`.
The accepted headset-tested build now uses the enabled online-order
interaction to own X/Y/B/grips and keeps an already-held button owned through
release. Its Release build passed with zero warnings/errors; installed SHA-256
is `6CB9FAD2A78956FB979B9412882740AF864F39A3C183FC1FE4BD30A8C2ED0937`.
The user confirmed that B menu and Y tool wheel work after placement. The
exact DLL and log are saved at
`Builds/Checkpoints/OnlineOrderBagMenusAccepted-20260920`.
The next request is to use right trigger, rather than left trigger, to confirm
online-order placement mode. The latest log proves that native
`OnlineOrderInteraction.OnUse(true)` on left trigger places the bag when
`m_PlacingMode=True`; the current right trigger invokes `OnTake` in that state.
An installed headset-test candidate moves native `OnUse` placement to right
trigger only in that mode, leaves shelf grab/remove unchanged, and requires a
new right-trigger press for floor pickup after placement. Release build passed
with zero warnings/errors; installed SHA-256 is
`9FB09386ED79E22CCEC5CA5AD60F0ED04CEF8DBA7EDD1646A7ED35C33632A35B`.
The user confirmed right-trigger placement works. The exact accepted DLL and
log are saved at `Builds/Checkpoints/OnlineOrderRightPlaceAccepted-20260920`.
The user adjusted the bat in the headset and accepted the final pose. The
last locked position is `(0.0002,-0.0477,-0.1655)` and rotation quaternion is
`(0.587755,0.025609,-0.011409,0.808554)`. The exact accepted DLL, source,
and log are at `Builds/Checkpoints/BatPoseAccepted-20260920`. The accepted
headset-tested build bakes this pose and removes the temporary bat,
online-order, and older disabled tool calibration controls. R3 held for 0.70 s
opens the native global map for as long as it remains held; a short solo R3
press still opens a waiting wholesale offer. L3+R3 retains the VR menu/end-day
chord. The user confirmed the R3 map works in the headset. The run log shows
repeated R3 holds opening the map and releases closing it.
Release build passed with zero warnings/errors; installed SHA-256 is
`00D7CBBFD71BB1B282C96AE0BEF2A76F8F94ABC368726DE3AAE28E54ED8E28AE`.
The accepted DLL and run log are saved at
`Builds/Checkpoints/BakedBatR3MapAccepted-20260920`.
See `DiagnosticFindings.md` for the routing and timing rationale.

On `codex/final-prerelease-polishing`, a managed-only change keeps the
online-order paper on the left controller and moves
`PlayerObjectHolder.m_ObjectHolder` to the right controller only while its
current object is an `OrderPaperBag`. The accepted hand-split managed SHA-256
is `B83EABB82FE4D65480D194DDC74BB35C35B127609C11412EFA5AD827C6472CFD`.
Its Release build passed. The user confirmed both objects follow the
requested hands and positioned both with tracked-controller pose grabs. The
run log confirms `CurrentObject` is `OrderPaperBag` and `Object Holder` is
attached to the right grip. Order-product placement and delivery were not
specifically reported in this validation. The exact working DLLs, config, and
log are preserved at `Builds/Checkpoints/PaperBagSplitAccepted-20260920` for
pose-calibration rollback. The managed-only pose-calibration build was
headset tested with built/deployed SHA-256
`EE761338FE0D77E0BD8F634729DB5E83BB0F7F9EAB10F8E122FAD4A952EE2F8B`.
The user accepted the paper and bag positions. Their locked offsets were
preserved from the run log at
`Builds/Checkpoints/OnlineOrderPoseAcceptedBlankPaper-20260920` and baked into
the installed build (SHA-256
`52A6C50B5D328A3FBE184B9C6D80C65F6D7590FBD24C4AB2A7FE2A730063E4E9`).
Its Release build passed with zero warnings/errors; persistence across a new
headset run still needs confirmation. The previous stick-based
calibration candidate (`A445B8...DA923C6`) was rejected because its controls
were too limited; the run log, DLL, and rollback are preserved at
`Builds/Checkpoints/OnlineOrderCalibrationLimited-20260920`. The new candidate
uses the free controller as a tracked pose handle. While the bag is held,
press R3 then hold right grip to adjust the paper, or press L3 then hold left
grip to adjust the bag. Move and rotate that controller; release both controls
to lock the pose. The change is limited to the online-order objects, and the
bag pose is stored separately from boxes and other objects carried by the
shared holder. The older compatibility baseline is at
`Builds/Checkpoints/PaperBagSplitBaseline-20260920`. The
first candidate failed the headset test; its log and DLL are preserved at
`Builds/Checkpoints/PaperBagSplitFailed-20260920`, and the verified installed
DLL was restored before this second change. See the top of
`Notes/DiagnosticFindings.md` for the evidence and test scope.

The user reports that the online-order paper is blank when orders arrive and
suspects this predates the hand split. The user confirmed that the desktop
paper has the order text while the headset paper is blank. Static asset
inspection found the notebook page
mesh and its world-space order canvas are separate: both start on game layer
31, while the mod currently moves only `Renderer` descendants to VR tool
layer 29. The game main and tool cameras include layer 31 in serialized
culling masks. A diagnostic run logged a populated active notebook and
11-character order name, confirming that the missing text is specific to the
headset render. The diagnostic managed build had SHA-256
`29D0124F174BD59B2C149693EB270E4FE66489C94A15AFDBCCF0A2AD05816B89`.
Its exact log and DLL are saved at
`Builds/Checkpoints/OnlineOrderNotebookDiagnostic-20260920`.
A notebook-only world-space-canvas capture candidate with managed SHA-256
`9D456070138267B372ABB5D9A174EBA834799CA9C6037728A96FE0AB5BEEDE9A`
made the order text visible in VR, but the user reported that it floats in
front of the page. Its log and DLL are saved at
`Builds/Checkpoints/OnlineOrderNotebookVisibleOffset-20260920`. Asset
inspection found the source canvas at the paper surface; the generic panel
path added 6 mm toward the viewer. The currently installed candidate uses
the established 0.5 mm tablet/scanner clearance for the notebook only,
with managed SHA-256
`B795A129021EF5D8215DE37F42F0EFFE84C644C4B0605F2C17C2528B633A08AF`.
Release build passed with zero warnings/errors. The user confirmed that the
order text appears in VR and the reduced depth looks much better. Its exact
DLL and log are saved at
`Builds/Checkpoints/OnlineOrderNotebookFlushAccepted-20260920`. The baked-pose build is saved at
`Builds/Checkpoints/OnlineOrderPoseBaked-20260920` for immediate rollback.

Current work is on online-order bag interaction. The user wants physical
right trigger to grab products into the bag and left trigger to remove them.
A diagnostic
run proved that right trigger called native `OnlineOrderInteraction.OnUse(true)`
but the native selection ray was about 0.5 m away from the controller ray and
no product was selected. Left trigger never called native `OnTake`. The exact
diagnostic log and DLL are at
`Builds/Checkpoints/OnlineOrderInputDiagnostic-20260920`. A scoped candidate
is installed with managed SHA-256
`750850211CF836534EC40E4280E3A351CE2A60C8C4805EF350DA209928691BF9`.
The user confirmed both actions work, but the game interprets native `OnTake`
as grabbing a shelf item into the bag and `OnUse` as removing one. Bag-count
logs showed left trigger increasing the count and right trigger decreasing it.
That reversed-action run is saved at
`Builds/Checkpoints/OnlineOrderInputWorkingReversed-20260920`.
The currently installed build swaps only the native action mapping: physical
right trigger invokes `OnTake(true/false)` and physical left trigger invokes
`OnUse(true/false)` while the local player holds an `OrderPaperBag`.
The controller ray correction, native camera restoration, and notebook
rendering remain as in the working candidate. It passed Release build with
zero warnings/errors; managed SHA-256 is
`BEB4A2EFBE3CE7786E6CAE9A3EE3D29299F9B98B54959DB64DF5CEBF5EB9F8C7`.
The user confirmed the corrected add/remove mapping works. Its exact log and
DLL are saved at `Builds/Checkpoints/OnlineOrderAddRemoveAccepted-20260920`.
See the top of
`Notes/DiagnosticFindings.md`.

## Compatibility audit final state

The last headset-verified compatibility build uses managed DLL SHA-256
`A5C6CEF8CFC58D1F652303D81301E7AB9511A217584927F8DB403DA97BE5C4C1`,
native DLL SHA-256
`C87FED9C67FB4ADA160FB86A962F0B36647BC0962891BE7256AF62E937E06797`,
and loader SHA-256
`66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF`.
Its archived checkpoint matches these hashes. Managed and native Release
builds pass; the exact managed DLL retained for rollback is the headset-tested
build. The temporary orientation probe and earlier
performance diagnostics are absent from source and distributed DLLs. The
requested lightweight compatibility log remains embedded in the DLL.

Runtime-relative eye sizing, D3D11/adapter and swapchain-format guards, concise
compatibility logging, and transient OpenXR startup retry are implemented.
Galaxy XR, Quest 3, and PSVR2 passed the physical tests recorded below; PSVR2
frame pacing improved when SteamVR resolution was lowered. Quest 3 passed
Meta Link, VDXR, and SteamVR runs by user report. A SteamVR cold-start issue
through Virtual Desktop remains: if the game auto-starts SteamVR, the world can
appear upside down on Quest 3 or Galaxy XR. Starting SteamVR first is the
verified workaround, documented in `README.md`. The OpenXR view pose itself
was inverted in the failing run; a fixed mod-side rotation was not applied
because it could regress valid poses.

Open items require new evidence: AMD and mixed-GPU hardware, other controller
profiles/tool grips, lower-end performance, real native runtime exit/restart,
and later game versions. The findings and evidence are in
`Notes/CompatibilityAudit.md`; the paragraphs below retain the individual
development checkpoints and rollback hashes.

## Current baseline

- Git repository: `C:\Projects\SupermarketSimulatorVR`
- Stable baseline branch: `master`
- Integration branch: `development`
- Completed feature branch: `codex/misc-fixes`
- Completed physical-tool branch: `codex/gestures` (merged into `development`)
- Accepted pre-menu UI milestone: merge commit `8c2f01b`
- Accepted miscellaneous-fixes milestone: September 18 headset-verified merge
- No Git remote is configured; all history is local.
- Steam app: Supermarket Simulator (`2670630`)
- Installed game directory:
  `H:\Games\Steam\steamapps\common\Supermarket Simulator`
- Plugin deployment directory:
  `H:\Games\Steam\steamapps\common\Supermarket Simulator\BepInEx\plugins\SupermarketSimulatorVR`
- Active system OpenXR runtime at the September 19 fpsVR screenshot:
  `C:\Program Files (x86)\Steam\steamapps\common\SteamVR\steamxr_win64.json`
- Runtime: VirtualDesktopXR through Virtual Desktop and SteamVR/OpenXR have
  both been used; verify the active runtime before comparing measurements.
- Physical headsets tested so far: Galaxy XR, PSVR2, and Quest 3, per the user. VDXR logs
  identify the OpenXR system as `Meta Quest 3` and expose Oculus Touch
  controller profiles while the user was using Galaxy XR; those runtime labels
  do not identify the physical headset. Quest 3 later worked through Meta Link,
  VDXR, and SteamVR through Virtual Desktop, per the user.

The accepted, headset-verified rollback binaries are:

- Managed `SupermarketSimulatorVR.dll`:
  `8052D471C9692B0A63EF7864716CE3184BFD78AD613A7CAB47B13355383B5F7E`
- Native `SupermarketSimulatorVR.OpenXR.dll`:
  `122E3543253A001924F6DC89B785A6285D97C7BA978BDF15BDE7C0E64AEDE84C`
- Khronos `openxr_loader.dll`:
  `66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF`

A runtime-relative eye-resolution change was headset-verified on
`codex/compatibility-audit`. Managed DLL SHA-256 is
`74330884FAC516FC20970E75E940A0AC2574771731307D8AF89F8454A44A846A`;
native DLL SHA-256 is
`45F3102C678637EADB0D08D5EC97092DB920C4E221DFCE9776339522774B6492`.
The loader is unchanged. Exact rollback DLLs, the prior game log, and VR config
are preserved in `Builds/Checkpoints/CompatibilityResolutionBaseline-20260919`.
The game was closed for deployment and built/installed hashes match. The
candidate passed Release builds and standalone SteamVR/VDXR size probes. In a
SteamVR headset run, the user checked equipment and different settings and
reported that everything looked good. The log confirms successful stereo
submission at the original 175% size, then a restart at the user-selected
150% size. The user also headset-tested VDXR at 150% and reported that it
looks good with far better performance. The VDXR log confirms `3225x3428`
eye textures and matching swapchains, projection, input, and equipment panels.
Because runtime and eye size both changed, the cause of the perceived speedup
was not isolated. See `Notes/CompatibilityAudit.md`.

A native swapchain-format validation change was also headset-verified on the same branch.
It selects an advertised format compatible with both Unity eye sources and
checks D3D11 rendering/sampling support before creating swapchains. If none is
available, startup reports `status=swapchain-format-incompatible`. The native
Release build passed. The user tested SteamVR and VDXR at default and adjusted
brightness and reported that both look good. The retained VDXR log confirms
Unity format `27`, selected swapchain format `29`, successful projection and
brightness pipeline creation, and live brightness changes. Its log is saved in
`Builds/Checkpoints/CompatibilityFormatCandidateVDXR-20260919`; the SteamVR
candidate log was overwritten by the later VDXR launch. The previous verified
DLL pair, loader, game log, and config remain in
`Builds/Checkpoints/CompatibilityFormatBaseline-20260919`.

A lightweight compatibility-diagnostics change was installed as an intermediate
milestone and headset-verified with VirtualDesktopXR. Its managed and native Release builds
passed with zero warnings, and the installed
hashes match the builds: managed
`B80EC1478A4D60F6282D6A40A8914B27FBBCC84DA5206A60A0D205333A7F79B7`
and native
`5D4A7CB52BAD20507E445E3425E17A6ECA234E594D0FDF249E26D464144704DA`.
The loader is unchanged. It adds one-time game, Unity, OS, CPU, GPU, and
graphics-API details, native adapter and texture details, format rejection
reasons on failure, and a sampled controller profile/input-availability
snapshot. It also reports non-D3D11 graphics API use and incomplete native
startup clearly. It uses the existing BepInEx `LogOutput.log` rather than a
second log or per-frame writes. The previous headset-verified DLL pair, loader,
log, and config are preserved in
`Builds/Checkpoints/CompatibilityLoggingBaseline-20260919`. The user confirmed
normal headset image and controls. The retained VDXR run logged
`systemName=Meta Quest 3` while the user was using Galaxy XR,
Direct3D 11, Ryzen 7 7800X3D, RTX 5070 Ti, both active Touch profiles,
`27` Unity source textures, `29` OpenXR swapchains, successful projection,
and gameplay input without a new mod error. Its 222-line, 24,325-byte log is
saved in `Builds/Checkpoints/CompatibilityLoggingCandidateVDXR-20260919`.
The preceding baseline log was 213 lines and 23,242 bytes, although the two
runs contain different gameplay activity. SteamVR had not yet been tested at
that milestone; later SteamVR headset runs are recorded below. AMD GPU hardware
remains untested.

The accepted startup/reconnect recovery build was installed on
`codex/compatibility-audit`. Managed SHA-256 is
`A5C6CEF8CFC58D1F652303D81301E7AB9511A217584927F8DB403DA97BE5C4C1`;
native SHA-256 is
`C87FED9C67FB4ADA160FB86A962F0B36647BC0962891BE7256AF62E937E06797`.
The loader is unchanged. Both Release builds passed, and built/installed hashes
match. It retries transient startup/runtime failures with capped backoff and
cleans up the native session and managed rendering resources before each retry.
The prior headset-verified DLL pair, log, and config are in
`Builds/Checkpoints/CompatibilityStartupBaseline-20260919`. A normal VDXR
headset run looked good to the user and logged successful projection, active
Touch profiles, controller clicks, and equipment panels. That log is in
`Builds/Checkpoints/CompatibilityStartupCandidateNormalVDXR-20260919`.
Delayed VDXR startup also recovered without a game restart after five
`hmd-unavailable` retries; the user confirmed normal image and controls, and
the log shows successful projection and gameplay input. That log is in
`Builds/Checkpoints/CompatibilityStartupCandidateDelayedVDXR-20260919`.
An active-session VDXR disconnect/reconnect also restored both eyes, tracking,
and a tested in-game controller action without restarting the game. Its log is
in `Builds/Checkpoints/CompatibilityStartupCandidateReconnectVDXR-20260919`.
The log shows both controller profiles disappear and return without a recorded
native session restart; the runtime appears to have handled the temporary
disconnect within the existing session.
A normal SteamVR launch passed the user's checks of both eyes, controls,
settings menu, and an equipment screen. Its log shows successful projection,
active Touch profiles, and equipment panel creation. The log is in
`Builds/Checkpoints/CompatibilityStartupCandidateNormalSteamVR-20260919`.
A SteamVR active-session disconnect/reconnect also restored the headset image,
tracking, and an in-game action after the user refocused the game's desktop
window. Its log shows no native session error or restart and is saved in
`Builds/Checkpoints/CompatibilityStartupCandidateReconnectSteamVR-20260919`.
Delayed SteamVR headset connection also passed: the game launched while
Virtual Desktop was disconnected, then the headset image and an in-game action
worked after connection without restarting the game. SteamVR supplied a
session from launch, so this run did not exercise the retry path. The log is in
`Builds/Checkpoints/CompatibilityStartupCandidateDelayedSteamVR-20260919`.
Native runtime exit/restart remains untested on physical hardware.

The user also tested PSVR2 with the current candidate and reported that the
mod worked, though the frame rate fluctuated more. SteamVR identified
`playstation_vr2`; the log records `3675x3747` per-eye textures at the selected
150% scale, active controller profiles, gameplay input, equipment panels, and
live settings changes without a mod error. Continuous frame timing was not
recorded, so the source of the fluctuation is unknown. The log is saved in
`Builds/Checkpoints/CompatibilityHeadsetPSVR2-20260919`.
After the user lowered SteamVR's PSVR2 resolution to roughly match Galaxy XR,
they reported steadier frame rate. The later log shows the runtime recommendation
changed from `3500x3568` to `3188x3252` and the mod's 150% allocation from
`3675x3747` to `3348x3414` per eye, about 17% fewer eye pixels. This supports
resolution load as a contributor but does not isolate it without frame times.
The follow-up log is in
`Builds/Checkpoints/CompatibilityHeadsetPSVR2AdjustedSteamVR-20260920`.

The user reported that Quest 3 works with Meta Link, VDXR, and SteamVR through
Virtual Desktop. However, launching the game while Virtual Desktop is in
SteamVR mode and SteamVR is closed automatically starts SteamVR with the game
world upside down. This reproduces on Quest 3 and Galaxy XR. Main/pause menus,
controller models, and SteamVR dashboard stay upright; the world behind the
pause menu stays inverted. Starting SteamVR before the game avoids it. The
failing log is in
`Builds/Checkpoints/CompatibilitySteamVRColdLaunchUpsideDown-20260920`.
The previous DLLs and config are in
`Builds/Checkpoints/CompatibilityColdStartBaseline-20260920`. A managed-only,
bounded orientation diagnostic build (SHA-256
`D86B03B7614146B175CA8E3B120E442C511FEA51094C77C1386FA659F0335A15`)
measured raw OpenXR view and eye-camera `up.y` near `-0.97` in the inverted
cold launch and near `+0.96` in an upright launch with SteamVR already open.
The projection value and source camera up were unchanged. The user also saw
the world self-correct after unfocusing the game and removing/reseating the
headset, although that transition occurred after the bounded log samples.
The comparison logs are in
`Builds/Checkpoints/CompatibilitySteamVRColdLaunchOrientationDiagnostic-20260920`
and `Builds/Checkpoints/CompatibilitySteamVRWarmLaunchOrientationDiagnostic-20260920`.
The reason for SteamVR/Virtual Desktop's inverted cold-start view pose is not
established. No rotation correction was added because it could alter valid
poses on other headsets. The temporary diagnostic was removed and the previous
headset-tested DLL restored byte for byte.

The September 19 performance audit is complete. The final managed DLL contains
the headset-accepted tablet screen alignment and root-only overlay-layer
capture change. Temporary CPU timing, camera/light census, tablet geometry,
and tool-contact diagnostics are absent from the final source and DLL. The
final cleanup removed per-frame `PerformanceAuditTiming` calls and ten-second
reports plus the bounded tablet geometry logger. Release build passed with
zero warnings/errors, and built/deployed hashes match. A clean rebuild using
the original `SourceRevisionId` (`3faf067c5e8bd84d3defd1714a913033cebdf340`)
reproduced the installed DLL byte for byte; a normal rebuild on a later commit
changes only Git provenance metadata. The user checked the
final installed build and reported that everything looked good. The latest
game log contains tablet, checkout, and scale panel creation with no audit or
geometry entries. No meaningful overall FPS gain has been demonstrated; the
user perceived any improvement as very small. The exact preceding managed,
native, and loader DLLs and log are preserved at
`Builds/Checkpoints/PerformanceAuditCleanupBaseline-20260919`. The earlier
pre-audit managed DLL was
`5C7FEEFC805B51B94C470B06D348A09D0772F1E77A1F38CB808BE2EE05957FA8`.

Performance-audit history (September 19): the prior headset-verified managed
DLL was the root-only overlay-layer candidate, SHA-256
`259CFA0AD4589AF65D70CF409EFCE416469E70B018AAA8A36A15B0A19AABFD48`.
It changes only active screen-space overlay canvas roots to the capture layer
during the gameplay UI pass; child layers remain as the game assigned them.
The user checked the main-menu white square, pause and pricing screens,
equipment displays, and controls, and reported that everything looked and
worked normally. Any perceived performance gain was very small. The final
cleanup DLL above supersedes it without changing rendering. In a later
High-quality, 175%-eye-resolution
lights run, stable 10-second log windows fell from about 530 to 424 rendered
frames after a light-switch interaction. The user's video shows the ceiling
lights changing from off to on in the same store view; fpsVR falls from about
52–54 to 42–43 FPS, its displayed CPU time rises from about 17–18 to 19–21 ms,
and its displayed GPU time stays near 2 ms. Stereo-eye CPU wall time rose from
3.07 to 3.86 ms per frame; UI capture rose from 2.77 to 3.09 ms. The captured
log and extracted video frames are at
`Builds/Checkpoints/PerformanceAuditLightsHigh-20260919`. The evidence points
to CPU-side work or waiting associated with the lights, but these instrumented
sections do not explain the full frame-time increase. The actual runtime store
light count was later measured; the responsible CPU phase remains unmeasured.
That verified DLL is staged at
`Builds/Checkpoints/PerformanceAuditRootOnlyOverlayCandidate-20260919`.
The read-only store-light census diagnostic candidate, SHA-256
`8BDA13A5712B371FFFB7B67BBFE48A12211CEE8AFD98E61893A8835BCCF928E8`,
was installed for one headset run, then the exact verified DLL above was
restored and hash-checked. The diagnostic recorded 15 registered interior
spotlights: all 15 disabled with the switch off, all 15 enabled with it on,
and zero casting shadows in either state. Stable 10-second windows averaged
about 539 rendered frames with lights off and 442 with lights on. The stereo
eye pair rose from 3.06 to 3.95 ms CPU wall time; UI capture changed only
from 3.17 to 3.25 ms. Thus the light switch is confirmed to activate 15
shadowless real-time lights, and UI work is not the primary source of the
drop. The remaining uninstrumented frame cost still needs attribution.
The user noticed no visual or control difference during this run, while noting
that they did not test many paths; the prior root-only build had the fuller
equipment/UI validation. The diagnostic was removed and the verified DLL
restored regardless.
Both candidate and immediate verified rollback DLLs and the run log are at
`Builds/Checkpoints/PerformanceAuditLightCensusCandidate-20260919`.
The camera-boundary diagnostic was headset-tested next. Unity's camera hooks
attached successfully, and the user reported that equipment seemed fine.
In four stable lights-off 10-second windows, the run averaged 544 rendered
frames, 1.408 ms Main Camera CPU wall time, 3.430 ms VR eye-pair wall time,
and 3.024 ms UI capture. Six stable lights-on windows averaged 439 frames,
1.831 ms Main Camera, 4.200 ms eye pair, and 3.233 ms UI capture. The
minimap stayed about 0.39–0.40 ms. These observed increases account for
roughly 1.4 ms of the approximately 4.4 ms/frame difference; about 3 ms is
still outside the measured camera/UI scopes. The run log and diagnostic DLL
are at `Builds/Checkpoints/PerformanceAuditCameraHooksCandidate-20260919`.
The exact verified root-only DLL was restored and hash-checked, and diagnostic
source was reverted in `5e19c08`. No production lighting change was made.
An earlier camera-event delegate candidate was rejected before headset
testing because this installed Il2CppInterop runtime cannot convert the
callback's value-type `ScriptableRenderContext` argument; it was source-
reverted in `f1e1f6f` without a headset run.
The headset-verified tablet screen-anchor DLL, SHA-256
`71F02CDEEDB3A5A1108803B3677917E0C8A41786B28A0B5663540BADDC62D8FB`,
is the immediate rollback at
`Builds/Checkpoints/PerformanceAuditRootOnlyOverlayBaseline-20260919`.
The no-overlay-layer candidate (`3692DEE1...AD59C9`) made the main-menu
white cursor square, pause menu, and pricing screen disappear in the headset.
Its log and DLL are at
`Builds/Checkpoints/PerformanceAuditNoOverlayLayerCandidate-20260919`.
The verified DLL was restored immediately, and the source was reverted in
commit `b1c1828`. Read-only `level1`/`level3` asset inspection shows that
many overlay canvas roots, including `Escape Menu` and `Setting Price Canvas`,
are on layer 0 while the capture camera renders only layer 5. The cursor
canvas created by the mod also defaults to layer 0. The removed layer
normalization was therefore required for these visual paths. Do not retry
this no-layer route without a separate proven means of isolating every canvas.
The user reported that this build fixed the tablet screen in the headset.
Its 20 logged samples place the panel 0.5 mm off the native screen rectangle,
with matching width, height, and plane. The run created tablet and scanner
panels and no capture error. The user confirmed that the full tablet UI and
controls, scanner, checkout, and scale all worked; the log itself did not
record checkout/scale panel creation in this short run. The preceding geometry-only diagnostic
run measured a tablet panel 5.6 mm sideways, normally 6.2 mm off the native
screen plane, and 11.2 mm wider than the screen. One rotation moved it to
the opposite side of the plane. Scanner, checkout, and scale appeared normal
in that run. The accepted fix anchors the tablet copy to the game's explicit
`Tablet Screen` rectangle using the established scanner placement path. It
does not change the scanner, checkout, scale, capture selection, or input.
Its bounded geometry logging was removed in the final cleanup. The last headset-verified
detailed-timing DLL, SHA-256
`BDB1F7DE59009C66819220AEC02BEA74DA1A940930B1A4C284DDEB44C719875D`,
is backed up at `Builds/Checkpoints/TabletAlignmentGeometryBaseline-20260919`
and `Builds/Checkpoints/PerformanceAuditBroadCpuBaseline-20260919`.
The broader CPU timing candidate (`2A6F799...C0F45`) was headset-tested, and
the user saw the tablet screen floating above the tablet. On the subsequent
verified-baseline run, the tablet screen still hovered slightly while all
other checked behavior worked. The timing candidate is therefore not proven
to have caused the tablet placement issue. Its Unity profiler
markers all failed to start with `MissingMethodException`. The candidate DLL
and real-test log are preserved at
`Builds/Checkpoints/PerformanceAuditBroadCpuTiming-20260919`; installed DLL
and source were immediately restored to the verified baseline. The later
geometry diagnostic identified the tablet placement fault in the cached
mesh-bounds anchor and viewer-facing depth offset. A three-minute external CPU sample
on the restored build is preserved at
`Builds/Checkpoints/PerformanceAuditCpuSampling-20260919`; it does not change
the mod or game binaries.
An equipment-selection diagnostic candidate (`3F6934A...457DDC`) was tested
with computer, checkout, scale, tablet, and scanner; the user reported all
looked right. The diagnostic log is at
`Builds/Checkpoints/PerformanceAuditSelectionDiagnostic-20260919`. It did not
reproduce the earlier screen regression. Its DLL and code were rolled back
after the run; the installed hash was rechecked.
A subsequent desktop-render timing candidate measured the original URP call,
but the user reported a visible tablet with a black screen. It was rolled back
immediately; the same computer, checkout, scale, tablet sequence worked on the
restored build. The exact mechanism is unresolved;
its DLL and log are preserved at
`Builds/Checkpoints/PerformanceAuditDesktopRenderTiming-20260919`.
The overlay optimization
DLL, SHA-256
`102B8D8A5EDAB6F67CBF003521D7912E273EDD3609073DA9539DC5931EE74BE4`,
is retained as a failed-equipment comparison checkpoint.
The three DLLs and VR config preceding this experiment are preserved under
`Builds/Checkpoints/PerformanceAuditBaseline-20260919`. The pre-audit managed
hash above remains an earlier rollback point. The first timing build and its
headset log are preserved at
`Builds/Checkpoints/PerformanceAuditFirstTiming-20260919`; the user reported
no visual or control change. The finer timing build and log are preserved at
`Builds/Checkpoints/PerformanceAuditDetailedTiming-20260919`, also tested
without a visual or control change. The overlay optimization was headset-tested
without visual or control issues and reduced measured overlay capture from
5.79 to 5.03 ms on average; the user saw no noticeable overall performance
gain. An equipment-capture optimization was subsequently tested, but the user
reported black checkout and scale screens. That build and log are preserved at
`Builds/Checkpoints/PerformanceAuditEquipmentBlackScreens-20260919`; its
source and installed DLL were rolled back to the overlay checkpoint. Checkout
and scale remained black on that restored overlay build, and the user also
reported that the tablet/scanner and some tools did not appear. That run's
DLL and log are preserved at
`Builds/Checkpoints/PerformanceAuditOverlayEquipmentRegression-20260919`.
The earlier detailed-timing DLL was headset-tested. Its log records creation of
checkout, scale, tablet, and scanner panels and tablet/scanner attachments;
the user confirmed that everything works in the headset. The mechanism behind
the overlay-build failure remains undiagnosed, so that optimization is retired
pending further investigation. A separate headset comparison on the working
build found checkout and scale screens working with the computer interface
both open and closed; the computer's open state alone does not explain the
failed runs.
Native DLL and loader are unchanged. See
`PerformanceAudit.md`.

The physical bat, sponge, and mop behavior was headset-verified on the
pre-cleanup managed DLL (`419AB12E...EFE6F8A`). The cleanup removes only the
gesture contact probe and measurement logs. The final audit DLL was rebuilt,
deployed, hash-checked, and headset-checked by the user before merge.
The accepted pre-cleanup DLL is preserved under
`Builds/Checkpoints/GesturesAcceptedPreCleanup-20260919`.

The previous SteamVR-verified native DLL (`43074E...4674`) and unchanged managed
DLL are archived under `Builds/Checkpoints/VDXRMigrationPreDeploy-20260914`.

## Verified working behavior

### VR runtime and rendering

- Runtime selection is now OpenXR-runtime-neutral. The bundled Khronos loader
  follows Windows `ActiveRuntime`; an explicit `XR_RUNTIME_JSON` is honored only
  when supplied by the user or launcher.
- Physical testing confirmed the game starts and runs through
  `VirtualDesktopXR 1.0.10` without a SteamVR override. Runtime logs confirm a
  focused session, matching D3D11 adapter, two stereo swapchains, successful
  projection submission, active controller tracking, and a 90 Hz display
  period.
- Native OpenXR runtime/HMD/session/D3D11 probing works with SteamVR.
- The game renders stable, upright stereo views with correct head tracking.
- Head movement and frame pacing are smooth at the verified baseline.
- Main menu, pause menu, Settings, end-of-day, tutorials, HUD, and gameplay UI
  render in the headset.
- Headset eye buffers default to `2212x2352` per eye and can be configured from
  50-200%; Unity and OpenXR use matching dimensions after restart. HUD/Main Menu
  capture defaults to `1920x1080`, has its own 50-200% restart-applied scale,
  and remains independent of the desktop game resolution.
- UI is kept in front of world geometry where required.
- Products, stockroom boxes, tools, NPCs, lighting, and instanced objects render
  in both eyes.
- Progressive hitching was removed by caching/reusing equipment panels and
  reducing capture/logging work.
- Progressive lighting/material/front-face flicker was fixed by explicitly
  controlling and restoring `GL.invertCulling` around every eye render.

### World and UI interaction

- The configured dominant-controller laser drives world interaction and UI
  pointing; Right is the default.
- The white reticle remains visible over menus, computer screens, pricing UI,
  checkout displays, and equipment screens.
- Main menu, pause menu, tutorial dialogs, and in-world screen controls accept
  laser clicks.
- Pause-menu rendering now uses the fixed 16:9 capture panel. The visual menu,
  raycast coordinates, and white reticle share the same layout, eliminating the
  scale-dependent pointer offset seen with direct portrait eye-texture layout.
- Main menu, end-of-day, pause, and Settings screens show the laser reticle.
  Settings opens directly from Pause in the headset at the correct scale, and
  its dropdowns support controller selection and scrolling.
- Price tags open the price dialog. Its VR keypad edits and commits prices.
- Checkout supports product scanning, cash/card handoff, making and removing
  change, cash approval, card-terminal entry, decimal entry, and card approval.
- The card-reader tutorial and indicator clear without forcing the desktop
  zoom-in behavior.
- Computer apps render and accept clicks: Market, Management, Pricing, Bank,
  and Music Player.
- The computer capture uses `2048x2048`; other captured checkout/scale equipment
  panels use `1024x1024`. Physical testing found both clear and performance
  remained approximately 89-90 Hz.
- Computer scrolling uses the faster accepted rate. Market, Management, and Pricing filters use a
  popup-free selector that does not leave the computer input locked.
- Computer text fields open a compact VR keyboard near the bottom of the view.
  The dominant laser types and drags it, edits appear immediately, and its
  capture/pointer path is stable in both eyes without highlight blinking.

### VR settings menu

- Hold L3+R3 for 0.70 seconds to open or close the fixed-resolution headset
  menu. A short L3+R3 press retains end-day behavior on release.
- The menu is a fixed `2880x1600` capture displayed on a VR-only quad, so its
  clarity does not follow the desktop window resolution.
- Left/right grips cycle Picture, Controls, and UI. Left stick selects rows,
  right stick changes values, and A activates reset actions.
- Picture provides 50-200% eye resolution, Low/Medium/High/Ultra/Max presets,
  Off/FXAA/SMAA/TAA, 50-150% world scale, 50-150% brightness, and 0-200% stereo
  separation. TAA is applied to the world while UI is composited afterward to
  remain sharp.
- Controls provides Smooth/Snap turning, 15/30/45/90-degree snap angles,
  adjustable smooth-turn sensitivity, Smooth/Teleport movement, Left/Right
  dominant hand, and a live -75 to +75 cm Height Adjustment directly below
  Dominant Hand.
- Teleport uses the dominant laser while the left stick is held forward and
  commits on release. Ground layers, slope, and player clearance are validated.
- Dominant Hand owns the only visible selectable laser, UI/world interaction,
  placement, teleport aim, and reticle. Right is the default.
- UI provides 50-200% restart-applied capture resolution, 50-150% live size,
  horizontal/vertical offsets of -100 to +100 cm, and 0.75-4.00 m distance.
- Each tab has an explicit reset action. Live values reset immediately;
  resource-resolution changes continue to show `RESTART REQUIRED`.

### Locomotion, items, tools, and equipment

- HMD-relative analog locomotion, sprint, jump, and smooth turning work.
- Boxes attach to the left controller correctly on the first day as well as
  after day transitions. They can be picked up, opened/closed, stocked one
  product at a time, dropped, and picked up again without losing interaction.
- Stocking targets the shelf slot indicated by the dominant-controller laser.
- Closed and open boxes target the exact storage-rack slot indicated by the
  laser instead of falling back to a middle shelf.
- Crates take the product indicated by the dominant laser with left grip,
  including dropped/stolen products when the game's native target is valid.
- Held objects and boxes follow the laser in placement mode.
- Trash can be collected repeatedly and disposed of; B exits trash-bag mode.
- Bat, crate, tablet, scanner, sponge, mop, paper bag, and online-ordering paper
  render in VR. Their assigned hand attachments work.
- The bat's visible striking section contacts walls, objects, indoor NPCs, and
  outside pedestrians. A physical swing triggers the game's native hit action
  for customers and shoplifters only; employees and outside pedestrians have
  visual contact without a hit reaction.
- The sponge stays visible and contacts clean or dirty windows. Wiping the
  surface drives native cleaning when grime is present. Its accepted motion
  threshold is 6 cm travel and 4 cm net displacement over 0.25 seconds.
- The mop has a baked controller offset, reaches the floor, is constrained from
  visibly penetrating valid ground, and cleans dirty spots after a normal
  floor stroke (8 cm travel and 5 cm net displacement over 0.25 seconds).
- The original tool right-trigger actions remain available alongside gestures.
- Tablet and scanner have baked user-calibrated orientations. Their native
  displays are mirrored onto controller-following VR panels; the mirrors exist
  only while the corresponding device is active.
- Tablet controls use dominant trigger to add the aimed item, nondominant
  trigger to remove it, and X to purchase the order. Its cart display updates
  with the native cart contents.
- With the scanner open, holding left grip modifies dominant-trigger add to the
  game's native x5 action and nondominant-trigger remove to five bounded native
  removals.
- Right-stick click opens a pending wholesale offer without interfering with
  the L3+R3 VR-menu/end-day chord.
- Holding the dominant trigger for 0.35 seconds while targeting movable equipment
  enters the game's native furniture-placement mode without activating the
  equipment's normal short-click action.
- Equipment placement follows the dominant-controller laser.
- In any placement mode, left grip rotates counterclockwise, right grip rotates
  clockwise, and the dominant trigger confirms placement.

## Current controller bindings

Names below use the Oculus/Quest-style layout exposed through OpenXR.

| Control | Normal action | Context-sensitive action |
| --- | --- | --- |
| Left stick | HMD-relative movement | Teleport: hold forward to aim and release; menu: navigate rows |
| Left-stick click | Sprint while held | With right-stick click: hold 0.70 s for VR menu, short press ends day |
| X | Drop held object / enter placement mode | Tablet: purchase order |
| Y | Hold Tool Wheel; release to equip | Point at/use a checkout: open or close it |
| Left grip | Take shelf product into an open box or aimed product into a crate | Scanner: hold with dominant trigger for native x5 add, or with nondominant trigger for five bounded removals; placement: rotate counterclockwise; menu: previous category |
| Right stick | Smooth or snap turning | Menu: adjust value; Tool Wheel selection; computer scroll/filter navigation |
| Right-stick click | Open a waiting wholesale offer | With left-stick click: hold 0.70 s for VR menu, short press ends day |
| A | Jump | Menu: activate reset; checkout: approve cash or card transaction |
| B | Toggle pause menu | Back out of active station/computer/trash interaction |
| Dominant trigger | Aim, click, interact, scan, take/give payment, use tools | Tablet: add aimed item to cart; placement: confirm; hold movable equipment to place it |
| Nondominant trigger | Open or close a held box | Tablet: remove aimed item from cart; with dominant trigger: take back aimed change |
| Right grip | Throw held object | Placement: rotate clockwise; menu: next category |

Additional context:

- Hold Y and move the right stick to choose a Tool Wheel item; release Y to
  equip it. Smooth turning and the UI pointer are suppressed during selection.
- On the computer, right stick scrolls. For Market/Management/Pricing filters,
  right trigger enters the selector, right stick changes the value, and right
  trigger confirms.
- Controller system/menu buttons are deliberately unused because SteamVR
  intercepts them.
- Runtime tool calibration is deliberately disabled during normal play.

## Deferred or unresolved work

- The VDXR migration milestone is accepted. Other conformant Windows OpenXR
  runtimes will be selected through the same loader path when active, provided
  they expose the mod's required primary-stereo HMD and D3D11 extension. They
  remain individually untested; SteamVR retains its earlier physical baseline.
- Tree and hedge foliage uses the game's camera-facing billboard shader, so
  some leaves shift slightly with head movement. Replacing it with fixed URP/Lit
  geometry removed the motion but made vegetation unacceptably sparse; that
  experiment was fully reverted. Preserve the original foliage unless a future
  fix retains the billboard shader's density without camera-relative motion.
- The scanner display uses a VR-only copy of the native screen because the
  original world-space Canvas appears on the monitor but is not submitted by
  the custom stereo eye path. Its small render/capture overhead exists only
  while the scanner is out and was accepted by the user.
- Raising the HUD capture from `1920x1080` to `2560x1440` produced no visible
  clarity improvement and was reverted. Future HUD readability work should use
  an explicit VR-menu scale/readability option or investigate an OpenXR
  compositor layer rather than increasing the existing capture texture again.
- MSAA restart candidates produced black/white headset output and were removed
  from the menu. Do not restore that path without first proving compatible
  multisample resolve and submission behavior on a preserved baseline. FXAA is
  subtle; TAA best addresses shimmer but must retain the accepted post-TAA UI
  composite to avoid blurring UI.
- Continue broad physical play-testing as additional equipment and game systems
  are unlocked. Runtime and visual correctness cannot be established by a
  successful build alone.
- There is no configured remote backup. Add one only when the user requests it.

## Architecture map

- `ModPlugin/SupermarketSimulatorVR/D3D11OpenXRBridgeProbe.cs`
  owns managed stereo rendering, UI/equipment capture panels, controller poses,
  the laser/reticle, computer interaction, and the managed/native bridge.
- `ModPlugin/SupermarketSimulatorVR/VrSettingsMenu.cs` owns menu presentation,
  controller navigation, configuration persistence, active/selected status,
  and explicit per-tab defaults.
- `ModPlugin/SupermarketSimulatorVR/GameplayVrBinding.cs`
  owns gameplay input mapping and narrowly scoped Harmony patches for rays and
  interaction lifecycles.
- `ModPlugin/SupermarketSimulatorVR/PhysicalToolGestures.cs` owns bat and sponge
  visible contact constraints and physical bat, sponge, and mop actions. It is
  compiled into the managed plugin; no separate gesture asset is installed.
- `Notes/GesturesPlan.md` records the gesture investigation, rejected
  candidates, headset results, and accepted thresholds.
- `ModPlugin/SupermarketSimulatorVR/VrVirtualKeyboard.cs` owns the generated,
  draggable VR keyboard and native TMP input-field synchronization.
- `NativeOpenXR/OpenXRProbe.cpp`
  owns OpenXR loader/runtime/session setup, frame submission, swapchains,
  controller actions, and native D3D11 transfer/flip work.
- `Notes/DiagnosticFindings.md`
  is the chronological evidence and rejected-experiment record.
- `Notes/VDXRMigrationPlan.md`
  is the focused handoff for removing the current SteamVR preference and
  validating Virtual Desktop's VDXR runtime safely.
- `Builds/Checkpoints/`
  contains local binary checkpoints and is intentionally ignored by Git.

## Safe development workflow

1. Begin on `development`; keep `master` at the last accepted baseline.
2. Inspect the latest source, this handoff, and the relevant portion of
   `DiagnosticFindings.md` before changing a regression-sensitive system.
3. Diagnose with logs or source tracing before modifying code. Do not deploy
   guessed transforms, timing changes, or broad render/input patches.
4. Change one behavior at a time. Preserve known-good binaries before an
   experiment and restore them immediately if the hypothesis fails.
5. Build and run proportionate static checks.
6. Confirm the game process is closed before copying DLLs into its plugin
   directory.
7. Compare source/build/deployed SHA-256 hashes.
8. Have the user physically validate the exact behavior and nearby regression
   paths in the headset.
9. Record the result in `DiagnosticFindings.md` and update this file when the
   verified current state changes.
10. Commit accepted work on `development`. Merge a tested milestone into
    `master` only after the user accepts it.

## Build commands

Managed build (writes the plugin DLL to `Builds` through the project target):

```powershell
dotnet build ModPlugin\SupermarketSimulatorVR\SupermarketSimulatorVR.csproj --configuration Release --no-restore
```

Native x64 build (Visual Studio 2022 Community on the current machine):

```powershell
& 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe' NativeOpenXR\SupermarketSimulatorVR.OpenXR.vcxproj /p:Configuration=Release /p:Platform=x64 /m
```

The native build writes both `SupermarketSimulatorVR.OpenXR.dll` and the pinned
Khronos `openxr_loader.dll` to `Builds`.

Deploy only the DLLs intentionally changed in the candidate. Runtime-neutral
native candidates require both native DLLs:

```powershell
Copy-Item -LiteralPath 'Builds\SupermarketSimulatorVR.dll' -Destination 'H:\Games\Steam\steamapps\common\Supermarket Simulator\BepInEx\plugins\SupermarketSimulatorVR\SupermarketSimulatorVR.dll' -Force
Copy-Item -LiteralPath 'Builds\SupermarketSimulatorVR.OpenXR.dll' -Destination 'H:\Games\Steam\steamapps\common\Supermarket Simulator\BepInEx\plugins\SupermarketSimulatorVR\SupermarketSimulatorVR.OpenXR.dll' -Force
Copy-Item -LiteralPath 'Builds\openxr_loader.dll' -Destination 'H:\Games\Steam\steamapps\common\Supermarket Simulator\BepInEx\plugins\SupermarketSimulatorVR\openxr_loader.dll' -Force
```

The native copy command is included for future native changes; do not run it
for managed-only work.

## Runtime logging

- Primary BepInEx runtime log:
  `H:\Games\Steam\steamapps\common\Supermarket Simulator\BepInEx\LogOutput.log`
- The release plugin retains concise startup, state-transition, and error logs.
  Development-only scene scanners, graphics inventory probes, interaction
  lifecycle patches, raycast dumps, equipment-display traces, and render-timing
  telemetry are not compiled into the final managed DLL.
- Look for operational tags such as `[OpenXR]`, `[Stereo]`, `[ControllerUI]`,
  `[GameplayVR]`, `[CheckoutVR]`, `[PlacementVR]`, and `[FurnitureVR]`.
- RenderDoc helper scripts live under `Tools/`; captures and generated summaries
  are intentionally ignored by Git.
- When a physical test fails, leave the game open if live state/log inspection
  is useful; otherwise close it before deployment. State explicitly which is
  needed for that test.

## Next-session prompt

Use this when starting a separate Codex chat:

> Continue the Supermarket Simulator VR mod from `Notes/CurrentStatus.md`.
> Treat the accepted September 19 physical-tools merge and verified DLL
> hashes as the rollback baseline. Work on `development`, diagnose before
> changing code,
> preserve validated rendering and controls, build and deploy only the changed
> component, and update both status documents after physical validation.
