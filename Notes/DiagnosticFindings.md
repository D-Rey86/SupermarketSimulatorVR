# Runtime diagnostic findings

## Final prerelease diagnostic cleanup (2026-09-23)

After the final headset validations, temporary positive-path logs added while
proving the new vehicle controls, online-order B press split, paint/skateboard
controller rays, reflection-only render deferral, vehicle camera settings, and
native center-reticle suppression were removed. Their one-time tracking fields
were removed as well. No input route, threshold, camera transform, render guard,
or configuration behavior changed. Failure logging and the established startup
compatibility report remain available for public bug reports.

The source audit finds no calibration hotkey, performance timing hook,
development-only diagnostic component, or newly added positive-path log block.
The managed Release build completes with zero warnings and errors. The accepted
evidence remains preserved in the ignored local checkpoints and in the earlier
sections of this chronological record. `Notes/PublicReleaseHandoff.md` carries
the clean-install, packaging, licensing, hash, tag, and publication checklist
for the next chat.

## Online-order short Back and held Cancel accepted (2026-09-23)

The online-order tool previously sent B only to the native cancel input, so it
had no controller path equivalent to keyboard Escape. The accepted mapping
starts the native cancel press on B down, measures the same press, and on B up
invokes the existing VR Back route only when the press stayed below the
0.50-second cancel threshold. A held release suppresses Back, which prevents a
cancel from also exiting the tool.

The headset log records four short releases between 0.10 and 0.14 seconds with
`invoked=True`, plus two held releases at 0.96 and 0.97 seconds with
`backSuppressed=true`. It contains no managed exception for the tested run.
The user confirmed the mapping works. The installed managed DLL SHA-256 is
`0C8641356A4D8F8265D02D8A3CB1F374E971FB28D13E573C3F8AE0C4795F21F9`.
The exact accepted artifacts are archived at
`Builds/Checkpoints/OnlineOrderShortBackCandidate-20260923`.

## Online-order post-placement interaction, bin, and page selection (2026-09-20)

The user reported that ordinary register, computer, light-switch, and scale
interactions failed after placing an online-order bag. The earlier runtime log
records `OnlineOrderInteraction.Enable=False` immediately after native
`OnUse(true)` placement, while `PlayerObjectHolder.CurrentObject` remains an
`OrderPaperBag`. The same run shows repeated
`[OnlineOrderVR] trigger unavailable` presses with `enabled=False`. In
`SetOpenXrOnlineOrderTriggers`, that stale held-bag reference made the method
return `ownsTriggers=True`, blocking `PlayerInteraction.ClickSimulate` for all
world targets. The candidate returns trigger ownership only while native
online-order mode remains enabled. A native right-trigger `OnUse` press retains
ownership through physical release so placement does not immediately re-pick
the bag. The placed bag can still be picked up on a new aimed press via the
existing ordinary Take path.

The user also reported that multiple order papers show through one another.
The existing capture path treated every active `OrderNotebook` canvas as a
candidate; the earlier run log shows multiple notebook instance IDs with
active canvases while grip swaps change
`OrderNotebookContainer.CurrentInstance`. The candidate captures only the
canvas under that current instance and deactivates the prior cached panel on
the same update. It does not alter the native notebook swap or order data.

For trash-can disposal, generated game interop exposes
`OnlineOrderInteraction.m_CurrentTrashBin` and the native
`ThrowIntoTrashBin` method. The VR right trigger previously called `OnTake`
for every target outside placement mode, which is the product grab path. After
the native controller-ray `CheckForInteraction` finds a trash bin, the candidate
calls native `OnUse(true)` instead and routes its release through `OnUse(false)`.
This preserves the game's own disposal conditions and side effects. The user
confirmed physical trash-can disposal works with right trigger.

Release build passed with zero warnings/errors and `git diff --check` passed.
The installed candidate SHA-256 is
`A95D89031635AEC11BA320ABBB1FAA6B88ABBB5AC512FFCCC80A2FCEE8B69D07`.
The user confirmed in the headset that normal interactions work after placing
the bag and that overlapping papers are gone while native swapping still works.
The accepted DLL, source, and available post-test log are at
`Builds/Checkpoints/OnlineOrderPostPlaceAccepted-20260920`. The log had been
overwritten by a later startup and contains no retained gameplay actions, so
the physical results are user-reported rather than log-correlated. The exact
pre-change DLL, source, and run log are at
`Builds/Checkpoints/OnlineOrderPostPlaceBaseline-20260920`.

## Tablet and trash bag pose bake (2026-09-20)

The temporary calibration used the prior validated tracked-hand pose grab,
scoped to either the left-held tablet or local active trash bag. L3 plus right
grip moved and rotated the visible target with the right controller. Gameplay
inputs were suppressed through complete chord release. Its Release build passed
with zero warnings/errors; exact calibrated DLL, source, and headset log are at
`Builds/Checkpoints/TrashTabletCalibrationAccepted-20260920`. The user reported
both items calibrated. The final locked log entries are:

- Tablet: position `(0.0338,0.0211,-0.0147)`, rotation quaternion
  `(0.219885,0.084026,-0.648775,0.723659)`.
- Trash bag: position `(0.0020,-0.0596,-0.4430)`, rotation quaternion
  `(0.585625,0.311538,0.213728,0.717152)`.

The calibrated tablet was closed and reopened, and the trash bag was disabled
and re-equipped afterward in the same log. The source was restored to the
accepted pre-calibration attachment baseline, then only those logged pose
values were added as fixed overrides. The temporary gesture and input
suppression were removed. Release build passed with zero warnings/errors and
`git diff --check` passed. Installed baked DLL SHA-256 is
`3172CC713B2284A9C1B3BCF6AB6C5C96AFA7279BB97434270EE45080265D1633`.
The candidate DLL and source are saved at
`Builds/Checkpoints/TrashTabletBakedCandidate-20260920`.
The baked build has not yet been physically retested; the calibrated build is
the rollback baseline for the two accepted poses.

## Left-held trash bag accepted (2026-09-20)

The garbage bag uses `TrashbagInteraction.m_TrashBag.TrashBagModel`, outside
the ordinary `PlayerObjectHolder` carrier. The VR renderer already checked
the local bag's active/enabled state for visibility, but the attachment path
did not place its model on a controller. The change applies the existing
world-pose attachment to only the local player's active bag model and restores
its original pose when the bag is disabled. No native pickup/disposal route was
modified. The Release build passed with zero warnings/errors. The user
confirmed the bag follows the left controller. Runtime log records the model
path `PlayerManager/Player/Camera Pivot/Trashbag/SM_Trashbag`, left-grip
attachment, native `OnUse(false)` release, B cancellation, and pose restore.
Accepted DLL SHA-256 is
`B1702C299DF50140F6CC1AB4489A7E66DA3FF65AE5C49D40D4DE39CB4EE9C99B`.
Accepted DLL, source, and run log are saved at
`Builds/Checkpoints/TrashBagLeftAccepted-20260920`.

## Sponge contact slide accepted (2026-09-20)

The user reported that the sponge stops moving when pressed against a window,
preventing a wiping stroke despite working physical collision. Source tracing
found `PhysicalToolGestures.ConstrainDisplayPose` swept sponge corner samples
from the previous pose toward the desired pose and selected one minimum contact
fraction for the complete translation and rotation. A first contact at the
glass therefore discarded motion parallel to the surface too. The sponge
cleaning path measures motion of the constrained display pose, so it could not
see a wiping stroke while the display was stuck.

The accepted change retains the original contact sweep and overlap correction.
For the sponge only, it projects the remaining translation onto the first
contact plane and sweeps the sponge samples along that tangent. Other blocking
surfaces can still limit this slide. The bat calls the original behavior.
Release build passed with zero warnings/errors and `git diff --check` passed.
The user confirmed the deployed candidate fixed the sticking in the headset.
This confirms the reported wiping motion; individual collision edges and other
hardware remain untested in this run. Accepted DLL SHA-256:
`9A0F94F1A626716DF519CE7D861B6079FB8009823B927DFA1968478EBB6EE6E6`.
The exact accepted DLL, source, and run log are saved at
`Builds/Checkpoints/SpongeSlideAccepted-20260920`; the prior accepted baseline
is at `Builds/Checkpoints/SpongeSlideBaseline-20260920`.

## URP panel material IL2CPP regression and accepted fix (2026-09-20)

The first URP Unlit panel candidate reached gameplay, then threw repeatedly
from `UnityEngine.Material.SetOverrideTag("RenderType", "Transparent")` in
`CreateWorldSpaceCanvasPanel`. The exception reports missing
`Il2CppSystem.ReadOnlySpan<T>.GetPinnableReference` from the game's interop
binding. The user's movement stopped and the two landmark panels disappeared.
The failed DLL, full run log, and source are preserved at
`Builds/Checkpoints/PhysicalCanvasOcclusionUrpCandidate-20260920`. The
accepted SHA-256 `810A6625...2849EF4E` DLL and source were restored before
the next change.

Generated `UnityEngine.Material` interop decompilation confirms that
`SetOverrideTag` uses the span marshalling path, while the candidate's
`EnableKeyword(string)`, `SetInt`, `SetFloat`, `SetTexture`, and `SetColor`
methods use direct string/object bindings already used by the mod. The guarded
candidate removes only `SetOverrideTag`. URP transparent queue and blend state
remain explicitly configured. The new material setup has a local catch that
falls back to the accepted visible `UI/Default` material if another interop
call fails, allowing the gameplay update loop to continue. Release build
passed with zero warnings/errors. Installed SHA-256 is
`A81676490E9639AB9A082BBE961B34E50C27C5BE57A91AEC4E25A41924F66394`.
The candidate DLL is at
`Builds/Checkpoints/PhysicalCanvasOcclusionInteropSafeCandidate-20260920`.
A hidden startup smoke test loaded the plugin and reached Main Menu without a
managed exception; its OpenXR session remained waiting for the headset, so no
eye frame or gameplay panel was rendered. The exact startup log is in that
checkpoint. The subsequent headset run confirmed movement and that the four
surfaces no longer show through foreground objects and buildings. Its log
records creation of all four panels with `depthTested=True`, shader
`Universal Render Pipeline/Unlit`, and no material fallback or managed
exception. The accepted DLL and run log are at
`Builds/Checkpoints/PhysicalCanvasOcclusionAccepted-20260920`.


## Loading-area marker and storage sign accepted (2026-09-20)

The user reports that the loading-area outline and the Storage sign appear in
the headset only while paused. The run log confirms a render-path switch:
normal gameplay uses scheduled `UniversalRenderPipeline.RenderSingleCamera`
eyes, while pause uses synchronous `Camera.Render` eyes. The game scene asset
identifies both as active root World Space canvases. The loading marker is
`---MANAGERS---/SortableBoxManager/Sort Area Canvas` on layer 2 with an
`Indicator` and `Loading Area` text. The sign is
`---GAME---/Store/Storage &&/Walls/Showcase_Store_08/Table Canvas (2)` on
layer 0 with a background and `Title` text serialized as `Depo` (localized
in-game to Storage). Existing normal-gameplay canvas capture selects equipment
canvases and the online-order notebook, so these two canvases are excluded.

The candidate includes only these two exact scene canvases in the established
world-space canvas capture, with a 16 m range for the outdoor view. Equipment
canvases retain capture priority. It does not change the normal world eye
rendering or pause rendering. The user confirmed both objects appear in the
headset, and the run log records creation of the two capture panels.

The user's video shows those panels and the tablet/scanner screens drawing
through foreground world objects. All four use `UI/Default` on a world quad.
The mod sets global `unity_GUIZTestMode=Always`, so that shader ignores world
depth. The head-up HUD intentionally uses the same setting; depth changes must
be scoped to the physical panels.


## Baked bat pose and R3-held map accepted (2026-09-20)

The accepted bat pose run ended with controller-local position
`(0.0002,-0.0477,-0.1655)` and quaternion
`(0.587755,0.025609,-0.011409,0.808554)`. The candidate bakes those exact
values in `GetBakedToolPosition`/`GetBakedToolRotation` while preserving the
bat's base grip offset `(-0.04,-0.05,0.22)`. It removes the bat pose grab,
online-order paper/bag pose grabs, and the already-disabled generic tool
calibration; their accepted offsets remain baked. The accepted bat run is
archived at `Builds/Checkpoints/BatPoseAccepted-20260920`.

The controller router now distinguishes R3 duration. A solo press released
before 0.70 s retains the native wholesale-offer callback when an offer is
shown. At 0.70 s it invokes the native `MiniMap.OnMapButtonPressed` and, if
the global map opened, holds it until R3 release, then closes it through
`ShowGlobalMap(false)`. A map hold consumes the wholesale release. L3+R3
and unavailable gameplay cancel the map hold; the VR menu chord retains
priority. While the held map is open, controller gameplay routes are
suspended. The user confirmed the map works in the headset. The run log shows
the native map found, allowed, opened, and visible on repeated R3 holds, with
matching close events on release.
Release build passed with zero warnings/errors; built and installed SHA-256
is `00D7CBBFD71BB1B282C96AE0BEF2A76F8F94ABC368726DE3AAE28E54ED8E28AE`.
The accepted DLL and run log are at
`Builds/Checkpoints/BakedBatR3MapAccepted-20260920`.

## Bat-only tracked calibration candidate (2026-09-20)

The user requested a bat calibration session before removing temporary
calibration controls. The older `ProcessAttachmentCalibration` path is disabled
and would move every active right-hand tool, so this candidate leaves it off.
The bat's verified starting attachment is base offset
`(-0.04,-0.05,0.22)` plus baked rotation `(75.37,0,0)` degrees. The new
session uses the already validated tracked pose-grab geometry: with the bat
visible, L3 plus left grip picks only the bat model as the calibration target;
the left controller's translation and rotation are converted to right-grip
local `UserPosition` and `UserRotation`. Releasing either control locks the
pose and logs the exact position/quaternion. Both gameplay input paths are
suppressed during the grab and until the chord is fully released. The global
tool calibration stays disabled, and mop/sponge/online-order attachment
states are not modified. Release build passed with zero warnings/errors;
built SHA-256 is
`FF1A550D9C5D3AE6D8F49236F1AF0121871C42B9E41DB7D7BD1776A1BB821546`.
The user positioned the bat in headset and accepted it. The final locked log
entry records `UserPosition=(0.0002,-0.0477,-0.1655)` and
`UserRotation=(0.587755,0.025609,-0.011409,0.808554)`, following three
earlier locks in the same run. The exact DLL, source, and log are saved at
`Builds/Checkpoints/BatPoseAccepted-20260920`. Bat contact at the final pose
has not been separately reported.

## Online-order bag button mapping candidate (2026-09-20)

The user accepted the corrected trigger mapping, then requested X to close/tag,
left/right grip to swap backward/forward, B to cancel by holding, short Y to
drop, and held Y to throw all. The game's `OnlineOrderInteraction` interop
exposes `OnClose`, `OnSwap(bool)`, `OnSell(bool)`, `OnThrow(bool)`, `OnDrop(bool)`,
and the static `m_HoldingInteractionTime`. The screenshot shows cancel and
throw-all as hold actions. The managed controller router formerly assigned X
to generic drop, Y to the tool wheel (or checkout), B to back/pause, and grips
to generic take/throw or placement rotation.

The accepted build gives those buttons to the native online-order interaction only
while the local held object is an `OrderPaperBag`. Native throw and cancel
receive paired press/release calls. Short Y invokes Drop only after releasing
before the native hold duration, with a frame-boundary margin; an elapsed hold
cannot invoke Drop. Button ownership remains until physical release if the
bag disappears during a hold. Gameplay menus and pose-calibration grabs still
suppress the online-order actions. The user tested the build and reported all
mapped actions seem to work. The exact build and log are at
`Builds/Checkpoints/OnlineOrderBagButtonsAccepted-20260920` (SHA-256
`B7B840173E759924B4749E11546C7A2E27A8235EF059F22952445513C4F40889`).

The same run exposed a placed-bag pickup failure. A screenshot shows the bag
on the floor with the native Take prompt under the controller ray. After
placement, the log records `OnlineOrderInteraction.Enable=False` and repeated
right-trigger presses that the mod classifies as online-order triggers because
`PlayerObjectHolder.CurrentObject` still points to an `OrderPaperBag`. The
normal `PlayerInteraction.ClickSimulate` path is therefore suppressed. This
distinguishes a stale ownership decision from a missing physical trigger edge.

The pickup candidate keeps the bag's left-trigger ownership unchanged. It
allows the ordinary right-trigger `ClickSimulate` only when the online-order
interaction is disabled and the game's `CurrentInteractable` is specifically
an `OrderPaperBag`. The controller ray is already supplied to
`PlayerInteraction.Update`, so this uses the native Take path shown in the
screenshot. The user confirmed right-trigger pickup works. The
exact successful DLL and log are preserved at
`Builds/Checkpoints/OnlineOrderBagPickupAccepted-20260920` (SHA-256
`12DE49CC9AA796EE2C534CF0C303A8DBFB685C930F4D0D5046199E3316CEF167`).
The log shows the native Take click immediately re-enables the online-order
interaction. The user then reported that menus and the tool wheel cannot open
after placing the bag. Source inspection shows the button router also claims
X/Y/B/grips whenever `CurrentObject` still points to an `OrderPaperBag`,
regardless of the now-disabled online-order interaction.

The menu/tool-wheel candidate treats bag buttons as owned only while both the
bag is referenced and `OnlineOrderInteraction.Enable=True`. It also retains
ownership for a button that was already down at the transition, until that
same physical button is released. A new B or Y press after placement is thus
routed to back/pause or the tool wheel, while no held press can leak into a
different action. Trigger routing and the confirmed native Take exception are
unchanged. Headset validation of menu, tool wheel, pickup, and re-equipped
bag controls is pending.

The user confirmed the menu/tool-wheel fix works. The exact accepted DLL and
run log are saved at `Builds/Checkpoints/OnlineOrderBagMenusAccepted-20260920`
(SHA-256 `6CB9FAD2A78956FB979B9412882740AF864F39A3C183FC1FE4BD30A8C2ED0937`).
The user next requested right trigger for placing the online-order bag. In
the accepted log, right trigger invokes `OnTake` while
`OnlineOrderInteraction.m_PlacingMode=True` and does not place. Left trigger
invokes `OnUse(true)` in that state, followed by `Enable=False` and
`m_PlacingMode=False`, establishing native `OnUse` as the placement action.
The placement candidate branches on this native mode: while placing, right
trigger calls `OnUse(true/false)` and left trigger sends no placement action;
outside placement mode, right remains `OnTake` for shelf grab and left remains
`OnUse` for item removal. A paired right-trigger release is tracked separately
from shelf grab. Floor pickup now requires a fresh right-trigger rising edge,
preventing the placement press from immediately taking the same bag back.
This is a compile-verified candidate; headset placement, pickup, shelf
grab/remove, and post-placement menu/tool-wheel checks remain pending.
The user confirmed right-trigger placement works. The run log includes
`OnUse(true)` with `m_PlacingMode=True` followed by `right trigger place`,
and separate right-trigger floor Take events. The exact accepted DLL and log
are saved at `Builds/Checkpoints/OnlineOrderRightPlaceAccepted-20260920`
(SHA-256 `9FB09386ED79E22CCEC5CA5AD60F0ED04CEF8DBA7EDD1646A7ED35C33632A35B`).

## Online-order bag add/remove input (2026-09-20)

The accepted paper rendering and calibrated-pose run, log, and managed DLL
are saved at `Builds/Checkpoints/OnlineOrderNotebookFlushAccepted-20260920`
(SHA-256 `B795A129021EF5D8215DE37F42F0EFFE84C644C4B0605F2C17C2528B633A08AF`).
The user then reported that right trigger could not add products to the held
online-order bag and requested right trigger to add, left trigger to remove.
The mod's right trigger went through `PlayerInteraction.ClickSimulate`; the
left-trigger path was scoped to tablet and box functions. A read-only
diagnostic build logged right-trigger attempts and Harmony entry into the
game's `OnlineOrderInteraction.OnUse`, plus ray state, while the bag was held.
It logged 18 right presses and 18 `OnUse(true)` calls, but no selected native
product. The bag's native ray origin was approximately 0.5 m from the
right-controller aim ray, which hit shelf `Display Slot` colliders on the
game's online-order interaction mask. It logged no `OnTake` call for left
trigger. These observations establish both the stale ray and missing left
action route. The diagnostic log and DLL are saved at
`Builds/Checkpoints/OnlineOrderInputDiagnostic-20260920`.

The installed candidate routes physical right trigger to the native
`OnlineOrderInteraction.OnUse(true/false)` lifecycle and physical left trigger
to `OnTake(true/false)` only while the local player holds an `OrderPaperBag`.
Other trigger actions are suppressed during that ownership. Native
`CheckForInteraction`, `CheckForPlacingItem`, `CheckForTakingItem`, `OnUse`,
and `OnTake` temporarily use the tracked right-controller aim ray; main and
tool camera transforms are restored after each call. The candidate logs
bag product-count changes and native actions for runtime verification.
Release build passed with zero warnings/errors; built/installed SHA-256 is
`750850211CF836534EC40E4280E3A351CE2A60C8C4805EF350DA209928691BF9`.
Headset add/remove, paper rendering, bag pose, and unrelated box/checkout
regression checks remain pending.

The next headset run confirmed the native actions worked but exposed their
actual meaning: left trigger called `OnTake` and increased `OrderPaperBag`
product count from 0 to 1 to 2; right trigger called `OnUse` and decreased it
from 2 to 1 to 0. The user clarified the desired mapping: physical right
trigger grabs shelf items into the bag, and physical left trigger removes them.
The verified reversed-action run and DLL are preserved at
`Builds/Checkpoints/OnlineOrderInputWorkingReversed-20260920` with SHA-256
`750850211CF836534EC40E4280E3A351CE2A60C8C4805EF350DA209928691BF9`.
Only the native action mapping and paired release calls were swapped: right
now invokes `OnTake(true/false)` and left invokes `OnUse(true/false)`.
Controller ray routing and paper rendering are unchanged. Release build passed
with zero warnings/errors; built/installed SHA-256 both equal
`BEB4A2EFBE3CE7786E6CAE9A3EE3D29299F9B98B54959DB64DF5CEBF5EB9F8C7`.
Physical validation of the corrected mapping is pending.
The user subsequently confirmed the corrected mapping works; the exact
accepted run and DLL are saved at
`Builds/Checkpoints/OnlineOrderAddRemoveAccepted-20260920`.

## Blank online-order notebook investigation (2026-09-20)

The user reports a blank online-order paper when new orders arrive and suspects
it predates the hand split. The user confirmed the same order text appears on
the desktop paper while the headset paper is blank. The accepted
tracked-controller pose-grab run was saved at
`Builds/Checkpoints/OnlineOrderPoseAcceptedBlankPaper-20260920`. Its final
locked paper offset was position `(0.3313, 0.2329, 0.0822)` and quaternion
`(0.759766, -0.124318, -0.163415, 0.616926)`; the bag offset was position
`(-0.2885, 0.0178, -0.1015)` and quaternion
`(0.499756, -0.018204, 0.034608, 0.865283)`. These were baked as initial
offsets without removing the pose-grab controls. Release build passed with zero
warnings/errors, and built/installed SHA-256 both equal
`52A6C50B5D328A3FBE184B9C6D80C65F6D7590FBD24C4AB2A7FE2A730063E4E9`.
Restart persistence has not yet been headset checked.

Static inspection of the game's `sharedassets2.assets` found the
`OrderNotebook` prefab. Its `SM_Notebookpaper` MeshRenderer and its separate
world-space `Canvas` subtree start on game layer 31. That canvas contains
`OrderName`, `Entries`, prices, and time UI children. The mod's
`RegisterToolRenderers` moves only `Renderer` descendants to layer 29, leaving
the canvas subtree on layer 31. Serialized `level3` main and tool camera masks
both include layer 31. The generated interop API shows that `OrderNotebookContainer` owns
`CurrentInstance`/`CurrentOrder`, and `OrderNotebookDisplay` owns the order
name TMP text and entry dictionary. A temporary diagnostic build (managed
SHA-256 `29D0124F174BD59B2C149693EB270E4FE66489C94A15AFDBCCF0A2AD05816B89`)
logged a new active notebook with `currentOrder=True`, order data on the
notebook and display, an 11-character order name, `canvasActive=True`, and
layer 31 included in both runtime main and eye camera masks. The exact log and
DLL are preserved at `Builds/Checkpoints/OnlineOrderNotebookDiagnostic-20260920`.
Thus the game populates the order and the blank headset page is in the eye
rendering of the world-space canvas. A candidate registers only
`OrderNotebook` canvases in the existing equipment-canvas capture system.
That system captures the canvas into a texture and places a stereo-view panel
at its measured world bounds during eye rendering, then restores layers for
the desktop frame. The candidate Release build passed with zero warnings and
has built/installed SHA-256
`9D456070138267B372ABB5D9A174EBA834799CA9C6037728A96FE0AB5BEEDE9A`.
Headset and desktop regression checks are pending. The baked-pose build is
preserved at `Builds/Checkpoints/OnlineOrderPoseBaked-20260920` for rollback.

The user confirmed that the captured order text now appears in VR, but floats
in front of the paper. The successful run's log and DLL are saved at
`Builds/Checkpoints/OnlineOrderNotebookVisibleOffset-20260920`. The capture
panel was created for the active `OrderNotebook/.../SM_Notebookpaper/Canvas`
and no capture error was logged. The user clarified the displacement is in
depth, not toward the paper's top edge. The game's prefab places its notebook
Canvas at the mesh surface (paper mesh local Y bounds approximately -0.001
to 0; canvas local Y = 0). The shared equipment-panel code deliberately adds
`0.006` world units along the viewer-facing normal to generic canvases. That
accounts for the visible 6 mm gap. A scoped candidate uses the existing
tablet/scanner clearance of `0.0005` units for this notebook canvas only;
other equipment panels retain their offsets. Release build passed with zero
warnings/errors and built/installed SHA-256 both equal
`B795A129021EF5D8215DE37F42F0EFFE84C644C4B0605F2C17C2528B633A08AF`.
Headset flushness and order-text visibility are pending validation.

## Paper bag and online-order paper split (2026-09-20)

The accepted build moves the entire `Camera Pivot/OnlineOrderToolsContainer`
with the left controller, so its paper and bag share one hand. Read-only
inspection of the installed game's `level3` scene found two direct children:
`OrderNotebookContainer` and `PaperBagContainer`. The first managed candidate
kept the parent on the left controller and positioned `PaperBagContainer` at
the right grip, preserving that child's original local offset and rotation.

The exact installed baseline DLLs, config, and log are preserved in
`Builds/Checkpoints/PaperBagSplitBaseline-20260920`. Baseline managed SHA-256
was `A5C6CEF8CFC58D1F652303D81301E7AB9511A217584927F8DB403DA97BE5C4C1`.
The first candidate managed Release build passed with zero warnings/errors. Built and
installed managed SHA-256 both equal
`BC93392C7342CA43F96C6CB80803CE60E7C54EFF0BBBE075F2DAA2ECD590B72D`.
The user reported that both paper and bag remained attached to the left
controller. The saved log proves the moved `PaperBagContainer` was attached to
the right grip, but the visible spawned `OrderPaperBag` was instead under
`Camera Pivot/Object Holder`, outside `PaperBagContainer`. The log also shows
`Object Holder` attached to the left grip when the bag appeared. Thus moving
the static bag container did not move the live bag. The failed run's log and
DLL are at `Builds/Checkpoints/PaperBagSplitFailed-20260920`. The installed
managed DLL was immediately restored to the verified baseline SHA-256 above,
and the first candidate's source change was removed before another edit.

The second candidate routes the existing `Object Holder` attachment to the
right grip only while `PlayerObjectHolder.CurrentObject` has an `OrderPaperBag`
component. All other carried objects retain the original left-grip route; the
online-order tools parent remains on the left. It logs the current held-object
identity once per object so the condition can be checked without per-frame
logging or component lookups. Managed Release build passed with zero
warnings/errors; built and installed SHA-256 both equal
`B83EABB82FE4D65480D194DDC74BB35C35B127609C11412EFA5AD827C6472CFD`.
Native bridge and loader were not replaced. Physical validation is pending:
check paper on the left, bag on the right, order-product placement and delivery,
then switch away from and back to the tool. Also check a normal held box or
crate still follows the left hand. Preserve the run log before another launch.

The user confirmed that the paper and bag now follow the requested left and
right controllers. The saved log records
`heldObject='.../Object Holder/OrderPaperBag'; orderPaperBag=True` and attaches
`Object Holder` to `SSVR Right Controller Grip`. It also records the online
tools parent on the left and later activation of unrelated bat, tablet,
scanner, crate, sponge, and mop models without a new mod error. Their full
gameplay behavior was not explicitly tested. This build, log, and config are
preserved at `Builds/Checkpoints/PaperBagSplitAccepted-20260920` as the next
pose-calibration rollback. The user requested position and rotation tuning
for the online-order paper and bag; their current hand assignment is accepted.

A temporary, scoped pose-calibration candidate is installed. It activates only
while the live `OrderPaperBag` is held, and applies changes only to
`OnlineOrderToolsContainer` (paper) or `PlayerObjectHolder.m_ObjectHolder`
(bag). The existing general tool-calibration path remains disabled. A one-second
hold of L3 cycles the paper through position, rotation, and locked modes;
R3 does the same for the bag. In position mode, the matching stick moves
left/right and up/down; holding that hand's trigger converts vertical stick
movement to depth. In rotation mode, the stick changes yaw/pitch; holding that
hand's grip converts horizontal stick movement to roll. Only one object is in
calibration mode at a time. Gameplay input is suppressed while a mode is active,
and each pose change and lock is logged as `[OnlineOrderCalibration]`. Runtime
offsets are temporary until baked into source after headset validation.
The managed Release build passed with zero warnings/errors and built/deployed
SHA-256 both equal
`A445B8B78C029398FDC00A5BF68215954BB1DBFEF5A98D73092409B01DA923C6`.
The accepted hand-split DLL, config, and log remain at
`Builds/Checkpoints/PaperBagSplitAccepted-20260920`. The user found these
controls too limited to place the objects precisely. The saved run log shows
many stick adjustments to the paper, including position and rotation changes,
but its depth offset stayed at zero. The bag was not adjusted in that run.
This candidate was rejected, its log and DLL were saved at
`Builds/Checkpoints/OnlineOrderCalibrationLimited-20260920`, and the accepted
hand-split DLL was restored with matching SHA-256 before another source edit.

The replacement candidate uses tracked-controller movement to set all three
position axes and wrist rotation directly. While the live bag is held, right
stick click plus right grip moves/rotates the paper, and left stick click plus
left grip moves/rotates the bag. Press the stick click before the grip so the
calibration chord owns the grip press. The initial object pose is captured at
grab start without a snap; translation follows the free controller's translation
and rotation follows its orientation change independently. Releasing both
controls locks the current pose and logs position to four decimal places and
quaternion rotation to six. Re-grabbing permits further travel without the
previous one-meter clamp. Gameplay input is suppressed during the grab and
until both chord controls are released. The offsets are cached separately for
paper and bag; non-bag objects on the shared `Object Holder` keep zero pose
adjustment. The prior general tool-calibration path remains disabled.
Managed Release build passed with zero warnings/errors and built/deployed
SHA-256 both equal
`EE761338FE0D77E0BD8F634729DB5E83BB0F7F9EAB10F8E122FAD4A952EE2F8B`.
Headset behavior and unrelated held-object regression checks are pending.

Captured from Supermarket Simulator on Unity `6000.3.6f1` with the
`SupermarketSimulatorVR` BepInEx IL2CPP diagnostic probe.

## Scene

- Gameplay scene: `Main Scene` (build index `3`)

## Local player hierarchy

```text
PlayerManager
├── ---CAMERA---
│   └── Main Camera
│       ├── Onboarding Indicator Camera
│       ├── ToolCamera
│       └── UI Camera
└── Player
    └── Camera Pivot
        └── FPS VCam
            ├── cm
            └── RigLookTarget
```

## Selected integration points

### Local-player identity

- `PlayerManager.LocalPlayer` is the authoritative local `PlayerInstance`.
- `PlayerManager.OnLocalPlayerUpdated` is the appropriate lifecycle signal.
- Avoid selecting the first `PlayerInstance`; multiplayer creates remote instances.

### Rendering and head pose

- Real output camera: `PlayerManager/---CAMERA---/Main Camera`
- Camera driver: `Cinemachine.CinemachineBrain`
- First-person virtual camera:
  `PlayerManager/Player/Camera Pivot/FPS VCam`
- Pose target owned by `FirstPersonController`:
  `CinemachineCameraTarget`
- Companion cameras under the main camera:
  `ToolCamera`, `UI Camera`, and `Onboarding Indicator Camera`

The initial VR rig should attach to the local player's camera pivot/target and
preserve the companion-camera layer masks. Directly replacing the main camera
would risk losing held tools and UI layers.

### Locomotion and view rotation

- `FirstPersonController` owns:
  - `Move()`
  - `CameraRotation()`
  - `GroundedCheck()`
  - `Gravity()`
  - `Jump()`
  - `CinemachineCameraTarget`
  - `_verticalAngle`, `_horizontalAngle`, and `_cinemachineTargetPitch`
- `UnityEngine.CharacterController` remains the correct collision/movement body.
- `InputActions.MoveInput(Vector2)`, `LookInput(Vector2)`, and
  `SprintInput(bool)` are the least invasive input injection points.

For VR, retain `FirstPersonController` for body locomotion, gravity, collision,
and multiplayer state. Suppress or bypass only its desktop
`CameraRotation()` contribution while HMD tracking owns view pose.

### Interaction

- `PlayerInteraction` is the central interaction coordinator.
- It owns `m_MainCamera`, `m_Ray`, `m_InteractionDistance`,
  `m_CurrentInteractable`, and `Raycast()`.
- Existing action surfaces include `ClickSimulate()`, `HoldClickSimulate()`,
  `Interact(...)`, and the public input callbacks.

The first controller implementation should redirect the interaction ray from
`m_MainCamera` to a VR hand/controller ray while continuing to use
`PlayerInteraction` for interactable detection and game actions.

## First VR implementation boundary

1. Resolve `PlayerManager.LocalPlayer` after `OnLocalPlayerUpdated`.
2. Preserve the existing player root and `CharacterController`.
3. Attach an HMD pose node around `Camera Pivot`/`CinemachineCameraTarget`.
4. Prevent desktop look input from fighting HMD rotation.
5. Keep the main, tool, UI, and onboarding camera layers available to stereo
   rendering.
6. Continue routing movement through `InputActions` and interactions through
   `PlayerInteraction`.

## Native OpenXR runtime/HMD probe

Implemented and verified on July 30, 2026.

- Active runtime manifest:
  `C:\Program Files (x86)\Steam\steamapps\common\SteamVR\steamxr_win64.json`
- Loader:
  `C:\Program Files (x86)\Steam\steamapps\common\SteamVR\bin\win64\openxr_loader.dll`
- Runtime: `SteamVR/OpenXR in Meta compatibility mode` (`2.17.6`)
- HMD system: `SteamVR/OpenXR : oculus`
- Orientation and position tracking: available
- Primary stereo configuration: 2 views at a recommended `3160x3360` per view
  and 1 sample
- Maximum swapchain dimensions: `8192x8192`
- Maximum composition layers: `16`

Both the standalone native export test and installed BepInEx in-process test
completed with `status=ready`. The probe creates only an OpenXR instance; it
does not create a graphics session or submit frames.

## Unity graphics device probe

Implemented and verified in-process on July 30, 2026.

- Unity version: `6000.3.6f1`
- Graphics API: `Direct3D11`
- Feature level: `11.1`
- Adapter: `NVIDIA GeForce RTX 5070 Ti`
- Vendor/device IDs: `10DE:2C05`
- Reported graphics memory: `15995 MB`
- Multithreaded rendering: enabled
- Maximum texture size: `16384`
- 2D texture arrays, instancing, and render textures: supported

The native rendering bridge should therefore use
`XR_KHR_D3D11_enable`/`XrGraphicsBindingD3D11KHR`. Before creating the
OpenXR session, it must retrieve Unity's live `ID3D11Device`, query
`xrGetD3D11GraphicsRequirementsKHR`, and confirm that the active adapter LUID
matches the runtime requirement.

## D3D11/OpenXR graphics-session bridge

Implemented and verified in-process on July 30, 2026.

- Unity's live `ID3D11Device` was recovered from a native `RenderTexture`.
- Unity adapter LUID: `00000000:0000F14B`
- SteamVR required adapter LUID: `00000000:0000F14B`
- Adapter match: yes
- Unity D3D feature level: `11.1`
- SteamVR minimum D3D feature level: `11.0`
- `xrGetD3D11GraphicsRequirementsKHR`: success
- `xrCreateSession` with `XrGraphicsBindingD3D11KHR`: success

The validation session is immediately destroyed and does not submit frames.
The next rendering milestone is to retain the instance/session, create stereo
color swapchains, and implement the OpenXR event and frame lifecycle on the
correct Unity/render threads.

## Persistent OpenXR session and frame lifecycle

Implemented and verified in-process on July 30, 2026.

- Session startup is deferred until Unity's update loop is active. Starting
  OpenXR during the BepInEx load callback prevented normal Unity startup.
- The earlier transient runtime probe was removed from startup so the process
  owns only one OpenXR instance.
- Persistent D3D11 session state reached `FOCUSED`.
- Selected color format: `DXGI_FORMAT_R8G8B8A8_UNORM_SRGB` (`29`)
- Created two color swapchains at `3160x3360`, one per stereo view.
- The native worker processes OpenXR events and completes
  `xrWaitFrame`/`xrBeginFrame`/`xrEndFrame`.
- First frame completed successfully with zero submitted composition layers.
- Unity continued into the `SignIn` scene while the OpenXR loop was running.

The next milestone is swapchain image acquisition and release, rendering or
copying Unity camera output into each eye image, locating stereo views, and
submitting the first `XrCompositionLayerProjection`.

## First stereo projection layer

Implemented and verified in-process on July 30, 2026.

- Created a `LOCAL` reference space.
- Enumerated 3 runtime-owned D3D11 images for each eye swapchain.
- Created explicit `DXGI_FORMAT_R8G8B8A8_UNORM_SRGB` render-target views; the
  runtime resources require an explicit typed view rather than the default RTV.
- Enabled D3D11 multithread protection for access from the OpenXR worker.
- Each frame now locates both views, acquires and waits for each eye image,
  clears it, releases it, and submits an `XrCompositionLayerProjection`.
- Diagnostic output is dark red for the left eye and dark blue for the right.
- The first projection completed with `firstProjection=success` while Unity
  continued from `SignIn` to `Main Menu`.

The next milestone is replacing the diagnostic clears with Unity camera
content. A safe first version should render or blit a Unity-owned stereo source
texture, copy it into the acquired OpenXR images on the render thread, and keep
the existing projection pose/FOV submission path.

## Unity camera output bridge

Implemented and verified in-process on July 30, 2026.

- A disabled offscreen Unity camera copies the current `Camera.main` settings
  and transform without replacing or redirecting the desktop camera.
- The offscreen camera renders in `LateUpdate` to a Unity-owned
  `3160x3360` SRGB `RenderTexture`.
- Unity exposes the source as `DXGI_FORMAT_R8G8B8A8_TYPELESS` (`27`), compatible
  with the OpenXR swapchain's typed SRGB views.
- The native worker copies the latest Unity texture into each acquired OpenXR
  eye image before releasing it and submitting the projection layer.
- Runtime markers confirmed both sides:
  - `[UnityCamera] firstRender=success`
  - `firstUnityCameraCopy=issued`
  - `projectionSource=unity-camera`

This first bridge is monoscopic: the same Unity camera image is copied to both
eyes while OpenXR still supplies tracked projection poses. The next milestone
is true stereo rendering with one Unity eye camera/render target per view,
asymmetric OpenXR FOV projection matrices, and HMD pose applied relative to the
local player's camera target.

## True stereo Unity rendering

Implemented and verified in-process on July 30, 2026.

- The native frame worker publishes the latest two OpenXR eye poses and FOVs
  through a synchronized snapshot.
- Unity owns separate `3160x3360` render textures and disabled offscreen
  cameras for the left and right eyes.
- OpenXR right-handed poses are converted to Unity coordinates.
- The first valid HMD center pose is captured as the tracking origin. Later eye
  poses are applied relative to that origin and then composed with the current
  desktop `Camera.main` transform.
- Each eye camera uses its own asymmetric frustum derived from OpenXR's
  `angleLeft`, `angleRight`, `angleUp`, and `angleDown`.
- Measured eye separation during the test: `0.0605 m`.
- Both eye cameras rendered successfully and continued through the D3D11 copy
  and OpenXR projection submission path while Unity entered `Main Menu`.

The stereo base currently follows whichever camera has the `MainCamera` tag.
The next integration milestone is binding it specifically to
`PlayerManager.LocalPlayer` and the gameplay camera pivot, then suppressing the
desktop `FirstPersonController.CameraRotation()` contribution so HMD rotation
owns the view without breaking locomotion or multiplayer identity.

## Authoritative local-player gameplay binding

Implemented and verified in-process on July 30, 2026.

- Gameplay binding is active only in `Main Scene` (build index 3).
- The binding resolves `PlayerManager.LocalPlayer`; it never selects the first
  arbitrary `PlayerInstance`, so remote multiplayer players are excluded.
- Resolved local player/controller: `PlayerManager/Player`
- Resolved stereo base: `PlayerManager/Player/Camera Pivot`
  (`FirstPersonController.CinemachineCameraTarget`)
- Entering gameplay increments the binding version and recaptures the HMD
  tracking origin relative to the local camera pivot.
- A Harmony prefix suppresses only the authoritative local controller's
  `FirstPersonController.CameraRotation()` call.
- The prefix was observed intercepting a real gameplay call.
- `CameraInteraction=True` and `MovementInteraction=True` remained unchanged;
  movement, collision, gravity, and remote controllers were not patched.
- The existing save was entered through the game's normal
  `MainMenuManager.Continue()` path for verification. Test-only menu automation
  was removed from the final build.

The next milestone is locomotion/input integration: preserve keyboard/gamepad
movement initially, add HMD-relative movement direction and snap turning, then
introduce OpenXR controller actions without bypassing `InputActions` or the
game's `CharacterController`.

## Headset menu, orientation, and performance fixes

Implemented and API/log-verified in-process on July 30, 2026. Physical headset
validation is still required.

- Active root screen-space overlay canvases are temporarily rendered through
  each stereo eye camera and restored immediately afterward, so the desktop UI
  configuration is not permanently changed. Inactive and nested canvases are
  excluded.
- The corrected probe found 4 active root overlays in `SignIn` and 8 in
  `Main Menu`.
- Vertical correction is applied directly to each eye projection matrix before
  rendering.
- Stereo render scale is now `0.70`, reducing each eye from `3160x3360` to
  `2212x2352` and cutting the stereo pixel workload by approximately 51%.
- OpenXR swapchains now match the scaled Unity source size and use one sample.
- The forced D3D11 context flush after every eye copy was removed.
- An initial post-render `Graphics.Blit` flip and overly broad canvas selection
  produced a solid white headset image. The extra full-resolution flip texture
  was removed, OpenXR now copies directly from the camera render targets, and
  overlay capture was narrowed to active root canvases.
- The game remained running with a focused OpenXR session and no stereo/OpenXR
  exceptions during the post-install stability check.

The next headset test should confirm that menus are visible, the saved-game
image is upright, and frame pacing is improved. If the view is rotated by a
full 180 degrees rather than only vertically inverted, the bridge will also
need a horizontal flip.

## Culling-safe orientation, fitted UI, and frame cadence

Implemented and API/log-verified on July 30, 2026. Worn-headset visual and
timing validation is pending.

- Removed the vertical projection-matrix inversion. Its negative projection
  determinant could reverse face winding/culling and was consistent with world
  geometry disappearing.
- Added a native D3D11 full-screen shader which vertically flips the completed
  eye textures while drawing them into the OpenXR swapchains.
- The shader is recorded in reusable deferred-context command lists and
  executed with immediate-context state restoration, avoiding corruption of
  Unity's active graphics state.
- Overlay canvases now render in a separate orthographic UI camera pass.
- The UI camera uses a centered viewport fitted to the desktop aspect ratio,
  preserving the complete menu instead of projecting/cropping it through the
  near-square HMD eye frustum.
- Managed stereo rendering is gated by the OpenXR view sequence. A Unity frame
  no longer renders both eyes again when the runtime has not published a new
  view.
- Native counters now report OpenXR submissions, Unity stereo renders, repeated
  Unity frames, and the runtime's predicted display period.
- An unattended test showed a `97.22 ms` predicted period while the headset was
  idle. SteamVR then paused further view publication, so this is an idle-HMD
  throttle and not a valid measurement of worn-headset cadence.
- The next worn-headset run will emit `[FrameTiming]` after roughly ten seconds.
  At a true 72 Hz runtime cadence, `runtimeHz` should be near `72` and repeated
  frames should remain low.

## Game-scoped SteamVR runtime selection

Implemented and verified on July 30, 2026.

- Virtual Desktop Streamer changed the system-wide OpenXR registration to its
  `virtualdesktop-openxr.json` manifest.
- With that registration, the mod logged `status=loader-unavailable` and never
  created an OpenXR session, so the game remained on the desktop.
- The available process elevation could not rewrite the machine-wide Khronos
  registry key.
- The native bridge now locates the installed SteamVR manifest and sets the
  standard `XR_RUNTIME_JSON` override inside the game process before loading
  OpenXR. Other applications and Virtual Desktop's global setting are untouched.
- Verification succeeded while Virtual Desktop remained globally registered:
  - requested runtime: SteamVR `steamxr_win64.json`
  - loader: SteamVR `bin\win64\openxr_loader.dll`
  - `xrCreateInstance=0`
  - `xrGetSystem(HMD)=0`
  - `xrCreateSession=0`
  - session state `FOCUSED`
  - predicted display period `13,888,900 ns`, or approximately `72 Hz`

## UI camera world-layer regression

Fixed and log-verified on July 30, 2026. Physical headset validation is pending.

- The first fitted UI implementation built its camera culling mask from every
  layer found under the captured canvases.
- Some canvas descendants use Unity's Default and TransparentFX layers, so the
  UI cameras received masks `0x21` and `0x31`.
- In gameplay, those cameras rendered an orthographic second copy of world
  geometry over the stereo view. This explains the doubled image, flickering,
  and apparent head-locked or face-stuck image as one regression.
- Captured canvas hierarchies are now moved temporarily to reserved layer 31
  only while each UI pass renders, then every original layer is restored before
  `LateUpdate` returns.
- Both UI cameras now use the exclusive mask `0x80000000`; they cannot render
  Default, TransparentFX, or normal UI/world layers.
- The fitted menu viewport was reduced to `0.90` scale for a small additional
  border.
- The native SteamVR runtime selection, stereo view poses, image orientation
  shader, and fresh-view frame gating were unchanged in this focused fix.

## Recovery rollback checkpoint

Installed and API/log-verified on July 30, 2026.

The UI isolation attempt still produced a blue, flickering, face-locked box and
no visible menu in the headset. To stop compounding regressions, all unproven
visual-processing changes were removed from the active rendering path:

- no separate UI cameras
- no overlay-canvas conversion or temporary layer changes
- no native D3D11 shader draw
- no projection-matrix flip
- no OpenXR-sequence render gate

The checkpoint uses the original stable architecture: two Unity eye cameras
render directly to their textures and the native worker uses `CopyResource`
into the OpenXR swapchains. The proven game-scoped SteamVR runtime selection
remains.

Validation markers:

- `xrCreateSession=0`
- session `status=running`
- `verticalFlip=none`
- `uiPass=disabled-baseline`
- predicted display period `13,888,900 ns` (`72 Hz`)

Expected physical behavior is intentionally the earlier baseline: complete
world geometry with no extra box/double render, but the image is vertically
inverted and screen-space overlay menus are absent. No further orientation or
UI work should be layered onto this checkpoint without a separately testable
render-thread design.

## Isolated orientation test: projection plus culling inversion

Built, installed, and API/log-verified on July 30, 2026. Physical headset
validation is pending.

- Archived the confirmed recovery binaries under
  `Builds/Checkpoints/stable-direct-copy-2026-07-30`.
- Changed only the managed eye-camera render.
- Vertically inverted the second row of each asymmetric eye projection.
- Temporarily toggled `GL.invertCulling` only around the synchronous
  `Camera.Render()` call, then restored its previous value in `finally`.
- This compensates triangle winding for the negative projection determinant,
  which the earlier projection-only attempt did not do.
- The native worker remains the stable direct `CopyResource` implementation.
- UI capture remains disabled.
- OpenXR validation remained focused at a `13,888,900 ns` predicted period
  (`72 Hz`) with no errors.

The focused headset test is limited to two questions: is the image upright, and
does the complete world geometry remain visible?

Physical validation confirmed both on July 30, 2026: the image is upright and
the complete world appears to render.

## Isolated frame-pose timing correction

Built, installed, and API/log-verified on July 30, 2026. Worn-headset
smoothness validation is pending.

- The worn-headset log showed 2,678 OpenXR submissions but only 700 completed
  Unity stereo renders.
- 1,994 submissions (approximately 74.5%) reused a prior Unity image even
  though SteamVR and Virtual Desktop reported a steady 72 Hz.
- The native worker previously paired every reused image with the newest
  located OpenXR pose. That falsely described a stale image as newly rendered
  and prevented correct compositor reprojection.
- The native worker now retains a bounded history of exact OpenXR eye
  pose/FOV snapshots by sequence.
- After Unity completes both eye renders, its existing notification associates
  the finished textures with that exact snapshot.
- Projection layers keep using the completed image's render pose until a newer
  Unity image is ready, allowing SteamVR to timewarp repeated frames from the
  correct source pose.
- Orientation, render resolution, Unity cameras, UI state, direct
  `CopyResource`, and SteamVR runtime selection were not changed.
- Validation linked Unity render sequence 217 to
  `contentPoseSequence=217` while the predicted display period remained
  `13,888,900 ns` (72 Hz).

Physical validation rejected this experiment: head motion became highly
unstable and resembled incorrect reprojection. The exact native DLL from the
confirmed upright checkpoint was restored, and all content-pose-history code
was removed from source.

## Isolated eye-resolution throughput test

Built, installed, and API/log-verified on July 30, 2026. Worn-headset
smoothness and clarity validation is pending.

- The rejected timing run reached 6,449 OpenXR submissions but only 1,215
  completed Unity stereo renders: approximately 13.6 unique stereo frames/sec.
- About 81% of the 72 Hz compositor submissions reused an older Unity image.
- In-game graphics settings do not resize the mod-owned eye render textures, so
  lowering those settings did not test the largest fixed VR pixel cost.
- Changed only the managed eye texture dimensions and scale:
  - `2212x2352` at scale `0.70`
  - to `1106x1176` at scale `0.35`
- This reduces the two-eye pixel count by 75%.
- The aggressive scale is a throughput diagnostic, not a final quality target.
  If unique stereo rate and perceived smoothness rise substantially, later
  testing can find the highest sustainable scale. If not, the bottleneck is in
  camera/render scheduling rather than pixel fill.
- The restored native direct-copy DLL, upright projection/culling correction,
  SteamVR selection, camera count, and disabled UI path are unchanged.
- SteamVR created matching `1106x1176` swapchains and remained at a
  `13,888,900 ns` display period (72 Hz).

Physical validation found stable head movement but no frame-rate improvement.
The fixed eye resolution is therefore not the dominant gameplay bottleneck.
The confirmed `2212x2352` (`0.70`) eye resolution was restored.

## Isolated background-throttling fix

Built and installed on July 30, 2026. Worn-headset gameplay validation is
pending.

Physical validation confirmed all five computer apps render, but the reticle
can still disappear intermittently and recent performance regressed. The
regression has two concrete causes in the candidate:

- separate 1024x1024 captures for Desktop plus the active app and other nearby
  equipment, each at 30 Hz; and
- the transition diagnostic still performed a global Canvas/LOD inventory five
  times per second (now removed from the frame path).

The optimized candidate:

- captures the entire computer `Screen` hierarchy (Desktop plus active sibling
  app canvases) into one persistent physical panel and one 1024x1024 texture;
- uses the full Desktop panel as the stable laser/reticle hit surface and the
  entire Screen transform as the allowed interaction root;
- prioritizes the computer panel before nearby equipment panels;
- captures the consolidated computer at 20 Hz;
- reduces equipment textures to 512x512 and their refresh to 15 Hz; and
- caches each panel's local bounds instead of re-scanning every CanvasRenderer
  mesh on every frame.

Managed SHA-256:
`0340A6527FB6CDBC5C268C091351776F02746F4E766604EACBC5FE16A27C9F64`.
It built without warnings; physical performance and reticle persistence
validation are pending.

Physical testing confirmed the consumed-flag release restores subsequent box
pickup and general interaction. Two remaining defects were isolated:

- one controller press still emptied the box because
  `BoxInteraction.m_holdingUse` remained true after release;
- the highlighted stocking slot followed the desktop/head camera because
  `BoxInteraction` maintains its own `m_Ray` independently of
  `PlayerInteraction`.

The follow-up keeps the validated consumed reset and additionally clears only
the local active box's `m_holdingUse` flag on trigger release. For targeting,
lightweight prefixes assign the existing right-controller ray to
`BoxInteraction.m_Ray` immediately before its interaction/place/take checks.
There is no scene search, camera render, camera transform, or full-Update
postfix, so this is materially narrower than the rejected per-frame camera
candidate. Event diagnostics remain enabled for validation.

Managed SHA-256:
`7B8BD4D29E6025BCE3F68FEF0AE98DCEBCC73D49D927DC967E6BEC11822C37FE`.
The build completed without warnings and was installed with a matching hash.
One-product release behavior, right-controller slot targeting, subsequent
interaction, and performance validation are pending.

Physical testing improved performance only partially (approximately 40 FPS
versus the validated 72 FPS) and showed the white reticle is visible only from
certain angles at some monitor positions. The latter is depth occlusion of the
reticle's `UI/Default` quad by the physical computer panel.

The more aggressive optimization candidate:

- changes the reticle to URP Unlit with `_ZTest=Always`, depth writes disabled,
  culling disabled and queue 5000, making it angle-independent;
- when `Desktop Canvas` is present, captures only the consolidated computer
  Screen panel and suppresses all nearby equipment captures;
- limits non-computer capture to the three nearest equipment panels;
- reduces computer refresh from 20 Hz to 8 Hz and equipment refresh from 15 Hz
  to 5 Hz; and
- phase-staggers newly created panel capture deadlines to avoid several
  synchronous URP camera renders landing on the same frame.

Managed SHA-256:
`52D2E2F6C35AFFB5898B7C37C86A702540065068A46521D5E9BDBECB323A1900`.
It built without warnings; physical FPS, interaction responsiveness and
reticle visibility validation are pending.

- The low-resolution log produced close to the compositor rate in the menus,
  then fell to roughly 7–8 completed stereo renders/sec after entering
  `Main Scene`, despite having 75% fewer eye pixels.
- This pattern is consistent with Unity throttling an unfocused desktop player
  while SteamVR or Virtual Desktop owns foreground focus.
- Set `Application.runInBackground=true` in the persistent bridge.
- The bridge reasserts the value if the game later reloads a preference that
  disables it.
- Focus transitions and any preference override are logged under
  `[FramePacing]`.
- Startup validation showed:
  - `runInBackground=True`
  - `targetFrameRate=-1` (unlimited)
  - `vSyncCount=0`
- The mod does not override the user's existing unlimited frame-rate or VSync
  choices.
- Full `2212x2352` eye targets, the confirmed upright projection/culling
  correction, stable current-pose submission, and direct native copy remain.

Physical validation found no frame-rate change. The background-execution
override was removed; no user focus action is required.

## Measurement-only eye render timing

Installed on July 30, 2026. A representative worn-headset `Main Scene` sample
is pending.

- Rendering behavior is unchanged from the confirmed upright/full-resolution
  checkpoint.
- Added five-second timing windows around the existing synchronous left and
  right `Camera.Render()` calls.
- `[EyeRenderTiming]` reports:
  - completed stereo pairs per second
  - average left-eye render milliseconds
  - average right-eye render milliseconds
  - combined eye-render milliseconds
  - scene, main-camera enabled state, and desktop focus state
- The startup sample is intentionally ignored because it spans the blocking
  native session startup.
- A gameplay sample will determine whether synchronous manual camera rendering
  consumes the missing frame time and whether the next isolated optimization
  should replace it with render-pipeline-scheduled eye cameras.

Physical validation isolated the stall:

- Main-menu stereo rendering was approximately 99 Hz (`6.65 ms` left,
  `0.20 ms` right).
- Gameplay stereo rendering fell to approximately 6.5–6.8 Hz.
- In gameplay, the first synchronous eye render consumed approximately
  `138–144 ms`; the second consumed only `1.6–1.8 ms`.
- Lowering eye resolution and changing focus did not materially affect the
  result. The bottleneck is the first external `Camera.Render()` call in the
  gameplay scene.

## URP in-frame stereo scheduling experiment

Built and installed on July 30, 2026. Worn-headset gameplay validation is
pending.

- Removed the two external `Camera.Render()` calls from `LateUpdate`.
- Two initial attempts to schedule enabled cameras through
  `RenderPipelineManager` events produced no eye renders in this IL2CPP build
  and were not handed off.
- The current build patches URP's own frame render entry.
- Both disabled eye cameras are rendered explicitly with
  `UniversalRenderPipeline.RenderSingleCamera` inside URP's active
  `ScriptableRenderContext`, before the normal camera pass.
- Per-eye inverted-culling scopes are preserved, so the confirmed upright
  projection correction is unchanged.
- OpenXR notification occurs only after the normal URP render call returns.
- Startup validation confirmed that the new hook rendered and submitted fresh
  stereo pairs (`unityStereoRenders` advanced from 1 to 10). No startup
  exception was logged.
- SteamVR was inactive/headset-idle during automated validation, so the
  observed startup timing is not a useful performance result. Gameplay must be
  tested with the headset worn.

Physical validation showed that URP scheduling removed the eye-render stall
but did not fix pacing:

- Gameplay eye rendering fell to approximately `2.4–2.9 ms` per stereo pair.
- The complete URP call, including the normal camera, took only
  approximately `2.8–3.3 ms`.
- Despite those low render costs, Unity entered URP only approximately
  `5.5–6.9` times per second during sustained gameplay.
- `OnDemandRendering.renderFrameInterval` was already `1`,
  `Application.targetFrameRate` was `240`, and VSync was disabled.
- GPU utilization was approximately 6%, confirming that the missing time was
  outside URP/GPU rendering.

The native bridge's process-wide
`ID3D11Multithread::SetMultithreadProtected(TRUE)` is now the leading source of
the non-render wait. It serializes all Unity driver calls so that the OpenXR
worker can access Unity's immediate context from another thread.

An attempted render-thread copy prototype removed that global lock and used a
Unity plugin render event. It was rejected:

- The first copy executed, but OpenXR did not complete a projection frame
  without an explicit context flush.
- Adding the flush caused an NVIDIA driver access violation
  (`nvwgf2umx.dll`, exception `0xc0000005`) during the SignIn-to-Main Menu
  transition.
- The prototype was removed from source.
- The exact upright/stable checkpoint DLLs were restored to the installed
  game:
  - managed
    `430522489B5115CBBB657144A48AF13750E0240CDDEB1048C49DF0D40F5C80C6`
- native
    `1DABBF4C01E3B072AFB72AA89C0EB47F72425502156550028B970F269EA10666`

## Smooth render-thread OpenXR checkpoint

Physically validated on July 31, 2026.

- Replaced the asynchronous OpenXR worker with a render-thread frame pump.
  `xrWaitFrame`, `xrBeginFrame`, view location, swapchain acquisition,
  `CopyResource`, swapchain release, and `xrEndFrame` now execute sequentially
  from one Unity render event.
- Removed process-wide D3D11 multithread protection. No Unity or OpenXR texture
  is passed between rendering threads.
- URP invokes its render entry twice per gameplay frame. The OpenXR event is
  therefore guarded by `Time.frameCount` so only one blocking `xrWaitFrame`
  occurs per Unity frame.
- Without that guard, gameplay ran at exactly half rate (approximately 36 FPS
  against a 72 Hz runtime).
- The render-thread pipeline introduces a deterministic pose pipeline: Unity
  renders from the view published by the preceding OpenXR event.
- Native code retains a bounded history of view poses/FOVs and labels each
  submitted texture with the exact sequence reported by Unity after rendering.
  SteamVR can therefore timewarp from the correct content pose to the current
  display pose.
- Sustained worn-headset gameplay validation reported:
  - approximately `71–72` completed stereo renders/sec
  - approximately `71–72` OpenXR submissions/sec
  - `13,888,900 ns` display period (72 Hz)
  - approximately `2.4–2.6 ms` for both eye renders
  - approximately `2.8–3.0 ms` for the full URP call
  - matching historical `contentPoseSequence` values
- Physical result: frame pacing and head motion were reported as perfectly
  smooth. Image orientation and geometry remained correct.

Archived checkpoint:

`Builds/Checkpoints/smooth-72hz-exact-pose-2026-07-31`

- managed:
  `9D5AC1E816BBECF5856353742AA7A81A28B4FFB57B94140C980237039FF5C231`
- native:
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Fitted non-gameplay menu candidate

Built and installed on July 31, 2026. Physical headset validation is pending.

- The native smooth 72 Hz/exact-pose DLL is unchanged.
- The UI pass is deliberately restricted to non-gameplay scenes for the first
  test. `Main Scene` uses the exact physically validated smooth rendering path.
- Root `ScreenSpaceOverlay` canvases are temporarily assigned to a dedicated
  camera for each eye and restored immediately after rendering.
- Canvas hierarchies move temporarily to reserved layer 31. UI cameras use the
  exclusive mask `0x80000000`, so they cannot render world geometry.
- UI cameras use `CameraClearFlags.Nothing`; they cannot replace the eye image
  with a solid-color rectangle.
- The UI viewport preserves the desktop aspect ratio within each near-square
  eye target and applies a centered `0.85` scale safety border. This prevents
  menu cropping/zoom while leaving the stereo world outside the fitted area.
- The UI projection uses the same vertical correction and culling inversion as
  the proven upright world cameras.
- Non-gameplay canvas inventories refresh once per second to include
  dynamically created save slots, text, and buttons.
- An unattended launch reached Main Menu without a game exception, but the HMD
  was unavailable (`xrGetSystem(HMD)=-35`), so the actual stereo UI pass could
  not execute or be visually verified.

Archived candidate:

`Builds/Checkpoints/fitted-main-menu-candidate-2026-07-31`

- managed:
  `4FF0F8842A06C2477004BAEDEBC9DDABB3CE3B7B7FD2CCD2E64FE5FC70CE48DD`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Gameplay controller pose visualization candidate

Built, installed, startup smoke-tested, and physically validated on
July 31, 2026.

- Adds a small depth-tested blue left-hand grip marker, orange right-hand grip
  marker, and a three-meter tapered aim ray for each hand.
- Visuals are enabled only in the gameplay scene after the local player's
  camera target has been resolved. They remain hidden in SignIn/Main Menu and
  whenever the corresponding OpenXR grip or aim pose is invalid.
- Controller poses use the same OpenXR-local tracking origin and gameplay view
  base transform as the validated eye cameras.
- The marker meshes are renderer-only and contain no colliders, rigid bodies,
  raycasts, or interaction logic.
- The aim ray points along the converted OpenXR aim pose's Unity-forward axis.
- No native code, OpenXR action bindings, camera scheduling, gameplay input,
  or UI capture behavior changed.
- The first startup attempt safely exposed an IL2CPP-incompatible
  name-based `GetComponent` call. It was removed in favor of a small custom
  mesh with no collider. The corrected smoke test logged
  `ControllerVisuals created=true`, live controller tracking, and no startup
  exception.
- Physical headset testing confirmed the markers and rays look correct. Left
  and right handedness, controller position, rotation, aim direction, and
  motion timing showed no visible problem.

Archived checkpoint:

`Builds/Checkpoints/controller-pose-visuals-2026-07-31`

- managed:
  `2F74670B5F9F70C1E7D7B0DE4129EF4DB717E8C22D943A74974C1D3EDF864405`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

## Right-hand UI pointer

Built, installed, startup smoke-tested, and physically validated for Main Menu,
pause-menu, and gameplay tutorial-popup interaction on July 31, 2026.

- Extends the validated right-hand aim pose to Unity menu interaction only.
  Movement, world interaction, object grabbing, and gameplay input remain
  unchanged.
- Main Menu targeting intersects the actual two-meter VR UI panel and converts
  its local UV position back to the original screen-space canvas coordinates.
- The in-game pause menu uses the current stereo FOV and center-head pose to
  project the controller ray to the original screen-space canvas coordinates.
- The original active `EventSystem` performs the UI raycast, so the mod does
  not search for buttons by name or invoke game-specific menu methods.
- Right trigger uses hysteresis (`0.75` press, `0.25` release) and dispatches
  standard pointer down, pointer up, and pointer click events. Hover enter/exit
  is also dispatched for normal button highlighting.
- The validated menu checkpoint enables interaction only in Main Menu and an
  open in-game pause menu. The current candidate extends the identical pointer
  to normal gameplay UI so modal tutorial buttons can receive clicks. Dispatch
  still requires an actual Unity `IPointerClickHandler`; world interaction
  remains disabled.
- Added the game's generated `UnityEngine.UI.dll` as a compile-time-only
  reference. The assembly is already provided by BepInEx at runtime and is not
  copied into the game plugin folder.
- Startup smoke testing confirmed the EventSystem types load successfully,
  controller/menu poses update, SteamVR remains running at 72 Hz, and no
  IL2CPP or render-loop exception occurs while idle in Main Menu.
- The first physical hover test did not highlight buttons. Once the controller
  entered the panel, the log exposed a repeated IL2CPP null-wrapper exception
  from assigning an empty `RaycastResult` to `pointerCurrentRaycast` before a
  target was selected. The pointer now skips that assignment when no target
  exists, accepts the EventSystem's first valid result without an interop type
  filter, and disables itself after one unexpected exception instead of
  flooding the frame log. Corrected physical validation is pending.
- The corrected run confirmed the right trigger eventually invoked
  `Settings Button`, proving both ray-to-screen conversion and standard click
  dispatch. Interaction remained finicky because hierarchy enter events were
  accumulated while only the leaf object received exit, leaving several
  parent buttons highlighted. Press and click handlers could also resolve at
  different hierarchy levels.
- The current candidate maintains the complete hovered transform path and
  sends enter/exit only across the path difference when changing targets.
  Trigger-down resolves the nearest `IPointerClickHandler` directly, and
  release clicks only that same handler. Physical validation confirmed stable,
  single-button hover and right-trigger clicking in both Main Menu and the
  in-game pause menu.
- Physical tutorial testing confirmed the OK button can be highlighted and
  clicked, but acquisition was finicky because the depth-tested laser endpoint
  disappeared behind the always-on-top tutorial panel. The interaction mapping
  itself was left unchanged. The current candidate stops the right ray just
  before the UI surface and renders a small bright-green reticle at the exact
  mapped hit point with a later UI render queue and always-pass UI depth mode.
  Physical validation confirmed the reticle remains visible over the tutorial
  and makes its OK button substantially easier to target.

Archived validated menu checkpoint:

`Builds/Checkpoints/validated-menu-pointer-2026-07-31`

- managed:
  `0E8A38F223F994CF628FABEDD70373EBBB28C1829829C473FF1DE553BF4493F0`
- native:
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Installed candidate hashes:

- managed:
  `C1C2EA275ED89801FA180B44B9AD54592F708F95CEF49F5786998B43BD3176F6`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived validated UI-pointer checkpoint:

`Builds/Checkpoints/validated-ui-pointer-2026-07-31`

- managed:
  `C1C2EA275ED89801FA180B44B9AD54592F708F95CEF49F5786998B43BD3176F6`
- native:
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

## Validated left-thumbstick HMD-relative locomotion

Built, installed, startup smoke-tested, and physically validated on July 31,
2026.

- Reads only the left OpenXR thumbstick. Right-stick turning, sprint, jump,
  crouch, and world interactions remain disabled.
- Applies a radial `0.20` deadzone and remaps the remaining magnitude to the
  full analog range.
- Converts the two-dimensional stick direction through horizontal HMD yaw,
  then back into the local player's body axes expected by the existing
  `FirstPersonController.Move()` implementation.
- A Harmony prefix applies the VR vector through the controller's own
  `InputActions.MoveInput(Vector2)` immediately before the authoritative local
  player's existing `Move()` call. The postfix restores the previous move
  vector and analog-movement flag immediately afterward, preserving keyboard
  and gamepad input and leaving remote player controllers untouched.
- Locomotion is unavailable outside gameplay, while the pause menu is open,
  or whenever the game disables `MovementInteraction`.
- CharacterController collision, gravity, movement speed, multiplayer state,
  camera pose, rendering, and the validated UI pointer are unchanged.
- Startup testing confirmed the private movement Harmony target resolves and
  Main Menu/OpenXR startup remains error-free. The physical test confirmed
  proportional slow/fast movement, no stick drift, and HMD-relative direction.
  The first live movement logged the expected left-thumbstick/HMD-yaw route and
  confirmed the original game input was restored after injection.

Installed candidate hashes:

- managed:
  `B13C7E941CC95D390210D2F8138BC81A66F092C51987D5FBE74B76967CC4F806`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived validated checkpoint:

`Builds/Checkpoints/validated-left-stick-locomotion-2026-07-31`

## Yaw-only tracking-origin candidate

Built, installed, and startup smoke-tested on July 31, 2026. Physical headset
validation is pending.

- The previous tracking-origin capture stored the headset's complete startup
  orientation. Any small roll present during that one frame was therefore
  applied inversely to every eye and controller pose, making the world appear
  permanently tilted.
- Startup calibration now retains only horizontal yaw. OpenXR pitch and roll
  remain live physical headset motion relative to a level `Vector3.up` horizon.
- Tracking-origin position, stereo projection, frame scheduling, UI rendering,
  controller pointer, and locomotion are unchanged.
- The managed build completed with zero warnings and zero errors. A no-HMD
  startup smoke test reached Main Menu cleanly; SteamVR correctly reported the
  HMD unavailable because Virtual Desktop/headset was not connected for the
  automated launch. The game was closed afterward.

Installed candidate hashes:

- managed:
  `ECBBE2908B7E976A5AB49402A32E846B4BC6F77E9E91583695BCEAF541E6CC21`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/yaw-only-tracking-origin-2026-07-31`

## Controller pause-menu candidate

Built, installed, and startup smoke-tested on July 31, 2026. Physical button
validation is pending.

- The right controller's secondary face button (B on Oculus-style layouts) is
  sampled on its rising edge. The left OpenXR menu button is intentionally not
  used because SteamVR consumes it as its system-menu action.
- A press routes through the game's existing `EscapeMenuManager.Pause()` path;
  a press while the pause menu is open calls the existing `Continue()` path.
- Holding the button does not retrigger, and the mapping is limited to gameplay
  scene build index 3. Locomotion, rendering, UI pointer behavior, and all
  other controller inputs are unchanged.
- The managed build completed with zero warnings and zero errors. Startup
  smoke testing loaded the plugin and VR components cleanly, with no pause
  invocation errors. The game was closed afterward.

Installed candidate hashes:

- managed:
  `499F14E53D405DF1ECD385C1EA76A26C33CCC41DE3335C2F88A6EA9E59C348C4`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/controller-pause-menu-2026-07-31`

## Right-stick smooth-turn candidate

Built, installed, and startup smoke-tested on July 31, 2026. Physical headset
validation is pending.

- The right thumbstick horizontal axis applies continuous world yaw with a
  `0.20` deadzone and proportional analog response.
- Full deflection turns at 90 degrees per second; partial deflection turns more
  slowly, with no movement inside the deadzone.
- The turn is applied to the local player's root, preserving the existing HMD
  look path, HMD-relative locomotion, pause button, rendering, and UI pointer.
- The managed build completed with zero warnings and zero errors. Startup
  smoke testing loaded the plugin cleanly, and the game was closed afterward.

Installed candidate hashes:

- managed:
  `952875350301C810FC255BEB285853B787B679A8059DD1B43257DDC4552AA6F2`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/right-stick-smooth-turn-2026-07-31`

## Controller world-interaction candidate

Built, installed, and startup smoke-tested on July 31, 2026. Physical object
interaction validation is pending.

- The local player's `PlayerInteraction.Update()` temporarily uses the live
  right-controller aim pose as its ray source, then restores the game's camera
  immediately after the interaction update.
- A rising-edge right-trigger press routes through the game's existing public
  `PlayerInteraction.ClickSimulate()` method, preserving its native raycast,
  interactable checks, and interaction dispatch.
- The validated UI pointer remains separate and unchanged; pause, locomotion,
  smooth turning, rendering, and menu interaction are unchanged.
- The managed build completed with zero warnings and zero errors. Startup
  smoke testing loaded the plugin without Harmony or interaction errors, and
  the game was closed afterward.

Installed candidate hashes:

- managed:
  `6B8FA672EDC99D4FC8033719866D752C3E9CD69A705ECC5757C6A161972D9E73`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/controller-world-interaction-2026-07-31`

## URP renderer-matching candidate

Built, installed, and startup smoke-tested on July 31, 2026. Physical headset
validation is pending.

- The desktop camera's URP renderer index is now copied to both stereo eye
  cameras before each eye render. Previously, the eye cameras used their newly
  created default renderer, which could omit renderer-feature-driven product
  and box meshes while still drawing shelf geometry.
- The controller world-interaction, pause, locomotion, smooth turning, UI
  pointer, and native OpenXR paths are unchanged.
- The managed build completed with zero warnings and zero errors. Startup
  smoke testing loaded the plugin cleanly, and the game was closed afterward.

Installed candidate hashes:

- managed:
  `96C2E5FC0C463673A764212846C480F11B817B7441045E99687582DF4C191FEA`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/urp-renderer-matching-2026-07-31`

## Eye-camera occlusion-culling candidate

Built, installed, and startup smoke-tested on July 31, 2026. Physical headset
validation is pending.

- Stereo eye cameras now disable Unity occlusion culling while retaining the
  desktop camera's culling mask and matched URP renderer. The eye cameras move
  independently of the desktop camera, so baked desktop occlusion data could
  incorrectly remove dynamic product and box renderers.
- The controller world-interaction, pause, locomotion, smooth turning, UI
  pointer, and native OpenXR paths are unchanged.
- The managed build completed with zero warnings and zero errors. Startup
  smoke testing loaded the plugin cleanly, and the game was closed afterward.

Installed candidate hashes:

- managed:
  `7C418B2A7F91585A69ACF85B25A1EF19DD86368E5D0C5C36F37937450D72E95D`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/eye-camera-no-occlusion-culling-2026-07-31`

## Explicit instanced-renderer eye-pass candidate

Built, installed, startup smoke-tested, and physically rejected on August 1,
2026.

- Product meshes and most stockroom boxes are supplied through the game's
  custom `InstancedRenderer`/`SubRenderer` batching path rather than ordinary
  scene renderers. Nested eye renders do not reliably receive that game's
  custom camera callback.
- Each stereo eye now explicitly invokes `InstancedRenderer.Render` with the
  eye's `ScriptableRenderContext` and camera after the normal URP eye render.
- The eye cameras continue to match the desktop URP renderer and have occlusion
  culling disabled. All controller and UI paths are unchanged.
- The managed build completed with zero warnings and zero errors. Startup
  smoke testing loaded the plugin cleanly, and the game was closed afterward.

Installed candidate hashes:

- managed:
  `13B6FA3056C8BEAEBD5016C302BBB8335459B838163D8FEDF4F2E43B936BD9EB`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/explicit-instanced-renderer-eye-pass-2026-08-01`

## Pre-camera instanced-renderer eye-pass candidate

Built, installed, startup smoke-tested, and physically validated on August 1,
2026.

- A RenderDoc desktop capture conclusively shows the missing products and most
  stockroom boxes are submitted by `DrawIndexedInstancedIndirect` calls into
  the main camera G-buffer. They are the game's custom
  `InstancedRenderer`/`SubRenderer` batches rather than ordinary renderers.
- The previous candidate called `InstancedRenderer.Render` only after
  `UniversalRenderPipeline.RenderSingleCamera` had completed, when the eye
  camera's render pass and targets were no longer active.
- This candidate moves the same explicit batch submission immediately before
  each eye's `RenderSingleCamera` call, matching the game's normal
  begin-camera ordering. No camera, UI, pose, movement, turning, input, pacing,
  or native OpenXR behavior was otherwise changed.
- The managed build completed with zero warnings and zero errors. Startup
  smoke testing loaded the plugin, initialized the SteamVR OpenXR session and
  both eye swapchains, and reached Main Menu. The game was closed afterward.
- Physical result: products and the missing stockroom boxes remained absent.
  Moving the explicit batch call from after to before the eye render therefore
  did not affect the eye output. Further batch timing changes are paused until
  a RenderDoc capture of an actual VR frame establishes whether the indirect
  draw calls are absent or are submitted with incorrect eye shader/culling
  state.

Installed candidate hashes:

- managed:
  `306E962BC027779EBA930B0D6F622B83F7DC6AEA77ACFCB69D0D5F6D368FDBF2`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/pre-camera-instanced-renderer-eye-pass-2026-08-01`

## Instanced-renderer camera marker candidate

Built, installed, startup smoke-tested, and physically rejected on August 1,
2026.

- Attaching RenderDoc after the game had started successfully loaded
  `renderdoc.dll`, but F12 produced no capture because Unity's existing D3D11
  device had been created before RenderDoc was injected. That late-injection
  route was abandoned without modifying the game process or installed mod.
- The live component scan exposed the actual architectural difference: the
  desktop `Main Camera` carries the game's empty marker component
  `InstancedRendererCamera`, while both generated stereo eye cameras did not.
  The game's global `InstancedRenderer.Render(context, camera)` callback uses
  that marker to select cameras that should receive product and box batches.
- Both eye camera objects now receive `InstancedRendererCamera` at creation.
  The unsuccessful manual `InstancedRenderer.Render` call was removed; batch
  drawing is again handled once by the game's normal begin-camera callback.
- No UI, projection, pose, movement, turning, interaction, frame pacing, or
  native OpenXR behavior was changed.
- The managed build completed with zero warnings and zero errors. Startup
  smoke testing loaded the plugin, initialized the OpenXR session and both eye
  swapchains, and reached Main Menu. The test process was closed afterward.

Installed candidate hashes:

- managed:
  `7E6BD3BD05481231629DEDDB5B4F38A4AF3F971741258B89B26608CFD6279E59`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/instanced-renderer-camera-marker-2026-08-01`

## Marked explicit instanced-renderer candidate

Built, installed, startup smoke-tested, and partially physically validated on
August 1, 2026.

- Marker-only physical validation still showed no batched products or missing
  boxes. The diagnostic scan confirmed both eye objects really did carry active
  `InstancedRendererCamera` components, so component creation was successful.
- This establishes that nested `UniversalRenderPipeline.RenderSingleCamera`
  calls do not invoke the game's subscribed begin-camera batch callback.
- This candidate combines both required conditions for the first time: each eye
  carries the `InstancedRendererCamera` marker, and
  `InstancedRenderer.Render(context, eyeCamera)` is explicitly called at the
  normal pre-camera point immediately before the eye's URP render.
- The prior explicit tests lacked the marker and were therefore filtered by the
  game's camera gate; the marker-only test lacked the callback invocation.
- No other rendering, UI, pose, controls, pacing, or native OpenXR behavior was
  changed. The build completed with zero warnings/errors and reached Main Menu
  during startup smoke testing. The test process was closed afterward.
- Physical result: all store products and previously missing stockroom boxes
  render correctly in VR. The few boxes that had always remained visible use
  ordinary scene renderers; the restored objects use the custom indirect batch
  path. This candidate is the new validated world-rendering baseline.

Installed candidate hashes:

- managed:
  `BB6FA271AFB5CCBFB1F8C0A16E93515B075A83C6BF80A8D8B2D63ABFE4BE81AF`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/marked-explicit-instanced-renderer-2026-08-01`

## Management-computer desktop canvas candidate

Built, installed, startup smoke-tested, and physically rejected on August 1,
2026.

- The validated product/box batch fix remains unchanged.
- Runtime diagnostics identify the missing management interface as the active
  root canvas `---GAME---/Computer &&/Screen/Desktop Canvas`. Unlike the HUD,
  tutorial, Main Menu, and pause menu canvases, it is not a Screen Space
  Overlay canvas, so the proven gameplay world-panel capture excluded it.
- The UI inventory now includes the exact root canvas named `Desktop Canvas`
  in addition to normal overlay canvases. During the existing capture it is
  temporarily assigned to the dedicated UI camera, then its original render
  mode, camera, plane distance, and descendant layers are restored.
- No broad Screen Space Camera or World Space canvas inclusion was added, so
  tool screens and unrelated in-world canvases cannot be duplicated.
- The managed build completed with zero warnings/errors and reached Main Menu
  during startup smoke testing. The test process was closed afterward.
- Physical result: registers and scale displays remained absent. Assigning each
  World Space canvas's `worldCamera` before the nested eye render does not by
  itself cause Unity to submit its canvas geometry.
- Physical result: the desktop appears only after opening the computer and
  disappears after leaving it. Controller hover/click behavior on the computer
  desktop is not yet validated.
- Physical result: the computer desktop rendered, proving the selected canvas
  and capture path were correct, but it remained visible as a head-locked panel
  at all times. The root `Desktop Canvas` stays active even when the player is
  not using the computer, so active-object state cannot gate this UI.

Installed candidate hashes:

- managed:
  `112417E8FD5529A20D8492E317EB4F7DBA3A9796A9475CF90BDD02ADC7D5EBF6`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/management-computer-desktop-canvas-2026-08-01`

## Interaction-gated management computer candidate

Built, installed, startup smoke-tested, and physically rejected on August 1,
2026.

- Keeps the physically validated product/box rendering baseline unchanged.
- Includes `Desktop Canvas` only while at least one game `Computer` reports its
  authoritative `OpenPC` property as true. It is excluded during ordinary
  gameplay even though its root object remains active.
- A computer open/closed state transition bypasses the normal one-second UI
  inventory cache, so the desktop panel is added or removed on the next frame.
- The existing HUD, tutorial, menus, controller pointer, and original canvas
  restoration behavior are unchanged.
- The managed build completed with zero warnings/errors and reached Main Menu
  during startup smoke testing. The test process was closed afterward.
- Physical result: registers, terminals, and scale displays remained absent.
  Temporarily setting the nested eye camera's enabled flag does not make Unity
  submit World Space canvas geometry through `RenderSingleCamera`.

Installed candidate hashes:

- managed:
  `232C3F5478DC28F4E91F0D9AE673E874BE756EE339E4EA3E5A59BF8D2FDC989B`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/interaction-gated-management-computer-2026-08-01`

## General world-space equipment display candidate

Built, installed, and startup smoke-tested on August 1, 2026. Physical headset
validation is pending.

- A read-only loaded-save canvas inventory established one common cause for the
  cash registers, payment terminals, self-checkout displays, and produce scale:
  every live display is an active root `WorldSpace` canvas with
  `worldCamera=<none>`. The desktop renderer implicitly supplies Main Camera,
  but the mod's nested eye renders do not inherit that canvas registration.
- The inventory also found other canvases using the same mechanism (sorting
  area and table/showcase panels), allowing a category-level fix rather than
  appliance names or unlock-specific exceptions.
- Immediately before each eye render, every active root World Space canvas is
  temporarily assigned to that eye camera and Unity's canvas batches are
  refreshed. Original camera references are restored immediately after the eye
  completes. The computer `Desktop Canvas` remains on its separately gated,
  head-locked interaction view to avoid rendering it twice.
- Overlay HUD/menu/tutorial capture, the validated product/box indirect batch
  path, pose, controls, and native OpenXR behavior are unchanged.
- The managed build completed with zero warnings/errors and reached Main Menu
  during startup smoke testing. The test process was closed afterward.

Installed candidate hashes:

- managed:
  `FA3AE725A327670F8052767614CF1ECD37BAFD8257D3804EA967FEC47EE83B56`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/general-world-space-equipment-displays-2026-08-01`

## Temporarily enabled eye-camera canvas candidate

Built, installed, and startup smoke-tested on August 1, 2026. Physical headset
validation is pending.

- Keeps the general World Space canvas inventory/eye assignment and all
  validated product, box, HUD, menu, pose, and controller behavior unchanged.
- Each otherwise-disabled eye camera is marked enabled only for the duration of
  its already-scheduled manual URP render, then restored in `finally`.
- Unity's world-space canvas system filters disabled cameras even when a render
  pipeline is manually asked to render them. The outer URP camera list is
  already fixed before this nested render, so the temporary state cannot add a
  second scheduled eye render.
- The managed build completed with zero warnings/errors and reached Main Menu
  during startup smoke testing. The test process was closed afterward.

Installed candidate hashes:

- managed:
  `5089954F7C1BA470792C73709A8573606C044B286BBB19D97B292DA5CBE57FED`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/temporarily-enabled-eye-camera-canvases-2026-08-01`

## VR-only world-space canvas mesh mirrors

Built, installed, and startup smoke-tested on August 1, 2026. Physical headset
validation is pending.

- Removes the rejected per-eye world-camera assignment and temporary enabled
  state; eye scheduling returns to the validated smooth baseline.
- For every active root World Space canvas except the separately handled
  computer desktop, the mod now reads Unity's already-generated
  `CanvasRenderer` meshes and materials and creates ordinary `MeshRenderer`
  mirrors as children of the source UI transforms.
- Mirrors live only on VR layer 30, use the original UI texture/material and
  transform, disable material culling, and are refreshed as UI text/images
  change. They do not alter, disable, or reconfigure the game's original
  canvases and are removed automatically when their source disappears.
- This is a category-level path covering register, payment, self-checkout,
  scale, sorting-area, and future World Space canvas displays without device
  names. It also bypasses the nested-URP canvas submission limitation by using
  the ordinary mesh path already proven in the eyes.
- The gameplay view base now discards pitch and roll supplied by game
  interaction cameras while preserving their position and yaw. Headset pitch
  remains fully tracked, preventing register/scale interaction cameras from
  forcing a permanent downward view that recenter cannot correct.
- Product/box batches, overlay UI, computer gating, pose, controls, and native
  OpenXR behavior are otherwise unchanged.
- The managed build completed with zero warnings/errors and loaded the plugin
  cleanly in startup smoke testing. The test process was closed afterward.

Installed candidate hashes:

- managed:
  `437C82EDC3017340FDE00FE5E00AD6F5F609A4176BC2AE93F1B960C6B7C66A60`
- native (unchanged controller-probe checkpoint):
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

Archived candidate:

`Builds/Checkpoints/vr-world-space-canvas-mesh-mirrors-2026-08-01`

## Native OpenXR controller action probe

Built, installed, API/log-verified, and physically controller-tested on
July 31, 2026.

- Added one read-only OpenXR gameplay action set without changing the game's
  input system or the validated stereo/UI rendering behavior.
- The native layer samples both hands at the same predicted display time used
  for each OpenXR frame and exports a 48-float snapshot containing:
  - grip and aim poses plus OpenXR location flags
  - thumbsticks, triggers, and squeeze values
  - primary, secondary, and menu buttons
  - per-input active flags
- The managed bridge polls the snapshot and logs first controller tracking plus
  button/trigger state changes. It does not yet move hands, point at UI, or
  inject gameplay controls.
- The first smoke test found and corrected the manually declared
  `XrActionCreateInfo` field order after SteamVR returned
  `XR_ERROR_PATH_FORMAT_INVALID` (`-21`). Rendering remained operational while
  the controller setup failed, confirming the probe's non-fatal isolation.
- The corrected SteamVR smoke test confirmed:
  - all eight actions created successfully
  - Oculus Touch suggested bindings accepted
  - action set attached successfully
  - left/right aim and grip spaces created successfully
  - live left/right grip positions exported to managed code
  - existing OpenXR projection loop remained focused at 72 Hz
- SteamVR rejected the optional Valve Index suggested-binding set with
  `XR_ERROR_PATH_UNSUPPORTED` (`-22`). This is non-fatal and does not affect the
  accepted Oculus Touch profile currently used through Virtual Desktop.
- The game was closed after the smoke test.
- Physical validation produced a continuous native controller sequence and
  distinct press/release transitions for:
  - left and right triggers
  - left and right squeeze/grip inputs
  - X, Y, A, and B
- Both controller grip poses were valid and active. The OpenXR frame loop
  remained running at its normal `13,888,900 ns` predicted display period
  (72 Hz), with no frame or event errors during the input test.
- Thumbstick axes are included in every exported snapshot, but this initial
  managed logger reports only pose activation and digital/trigger threshold
  changes. The physical run therefore did not independently print thumbstick
  axis values; those can be validated when the first gameplay mapping consumes
  them.

Archived checkpoint:

`Builds/Checkpoints/controller-probe-2026-07-31`

- managed:
  `0ED4AA35AF9DE5946FDA51CABB3909B15950800373396F4B69BA4B09124EE039`
- native:
  `BCC5B47D25A95C2AC20F3488B49090523FAD7A448F62DE314557CF8F57A603A6`

## URP overlay-stack gameplay UI candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- Starts from the confirmed pause-menu-aware rollback.
- Each stereo eye remains a URP Base camera using the smooth scheduled render
  path. A dedicated UI-only camera is registered in that eye's official URP
  camera stack as `CameraRenderType.Overlay`.
- Overlay depth clearing is disabled (`m_ClearDepth=false`), so URP loads and
  preserves the Base camera's completed world color instead of creating the
  white rectangle produced by a second Base camera.
- During normal gameplay only, active root overlay canvases are temporarily
  mapped to supported UI layer 5, assigned to the corresponding eye overlay
  camera, and rendered by `RenderCameraStack` in the same render context.
- UI cameras are disabled and every canvas/layer is restored immediately after
  each eye. Main Menu and escape-menu synchronous rendering remain unchanged.
- The native smooth 72 Hz/exact-pose DLL is unchanged.
- The log confirmed that URP accepted and prepared a 22-canvas overlay stack,
  but neither HUD nor tutorial UI produced visible HMD pixels. Screen-space
  canvas generation inside the scheduled render path is the common failure;
  camera-based gameplay UI attempts are discontinued.
- The installed game was restored to the confirmed pause-menu-aware checkpoint
  before the next candidate was installed.

Archived candidate:

`Builds/Checkpoints/urp-overlay-stack-gameplay-ui-2026-07-31`

- managed:
  `87C461B19536682DF5FABFBFC7BA482B4FC83B9AF52B88743F13E825292C44C5`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## World-panel gameplay UI candidate

Built and installed on July 31, 2026. Physically validated in the headset.

- Active gameplay overlays are synchronously captured into a normal transparent
  1920x1080 texture using the same canvas path that works for menus.
- The texture is displayed on one unlit transparent quad positioned two meters
  ahead of the current stereo view. The quad is ordinary world geometry, so the
  existing smooth eye cameras render it without any UI camera touching or
  clearing the eye textures.
- The quad uses reserved layer 30. That layer is added only to the two VR eye
  camera masks, so the desktop camera continues to show the game's original UI
  without a duplicate panel.
- The panel follows the exact eye-camera pose configured for the current frame,
  is hidden outside normal gameplay and while the separately validated escape
  menu is open, and uses a 16:9 aspect ratio matching the desktop HUD.
- Original canvas modes, cameras, plane distances, and layers are restored after
  capture. Smooth world rendering and native OpenXR submission are unchanged.
- Physical result: gameplay HUD and tutorial popup are visible in the HMD with
  the world image intact.

Archived candidate:

`Builds/Checkpoints/world-panel-gameplay-ui-2026-07-31`

- managed:
  `D831FAB6F20C2BDB187DDEB7ACAF01B8CD5CE49BF1B35863D7A8937276404F1E`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Smaller Main Menu panel candidate

Built and installed on July 31, 2026. Physically validated in the headset.

- Reuses the physically validated transparent world-panel presentation for the
  Main Menu instead of rendering its overlay through the cropped asymmetric
  eye frusta.
- The Main Menu uses a 1.45-meter-wide 16:9 panel at two meters, providing more
  margin than the 1.8-meter gameplay HUD panel.
- The original Main Menu remains unchanged on the monitor for mouse input.
- Gameplay HUD/tutorial, escape menu, smooth stereo rendering, and native
  OpenXR submission are otherwise unchanged.
- Physical result: the mod is close to the intended presentation. The remaining
  issue is that ordinary world depth can occlude the transparent UI panel.

Archived candidate:

`Builds/Checkpoints/smaller-main-menu-panel-2026-07-31`

- managed:
  `2175416CAA2317DDC539CC3D31C126E7DC238325CA717E1104746AD2772D52B6`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Always-on-top UI panel candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- Keeps both validated panel sizes and their comfortable two-meter distance.
- Removes reserved panel layer 30 from the Base eye-camera masks.
- Adds one official URP Overlay camera to each eye's camera stack. These cameras
  see only panel layer 30 and clear depth while preserving the Base camera color.
- The panel is therefore drawn after the world against a fresh depth buffer;
  shelves, held items, walls, and other scene geometry cannot cover it.
- Overlay cameras inherit each eye's exact transform and asymmetric projection.
  Main Menu, gameplay HUD/tutorial capture, escape menu behavior, and native
  OpenXR submission are otherwise unchanged.
- Physical result: Main Menu, tutorial, and HUD disappeared; only the separately
  rendered pause menu remained. The URP overlay-stack approach was removed and
  the fully visible smaller-panel checkpoint was restored.

Archived candidate:

`Builds/Checkpoints/always-on-top-ui-panel-2026-07-31`

- managed:
  `943DBEB9DF8FAB6CD2CC9B94B3528833D1439DD9859C4D0EB12576A250E3ED32`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Depth-always UI panel candidate

Built, installed, and physically validated in the headset on July 31, 2026.

- Starts from the physically validated smaller Main Menu/world-panel build;
  there are no overlay cameras or camera-stack changes.
- Changes the panel material from `Unlit/Transparent` to Unity's `UI/Default`
  shader and forces `unity_GUIZTestMode` to `CompareFunction.Always` before
  every stereo render.
- The existing panel therefore follows the exact display path that already
  renders Main Menu, tutorial, and HUD, but its pixels should ignore world
  depth and remain on top.
- Panel sizes, two-meter distance, monitor UI, pause menu, smooth eye cameras,
  and native OpenXR submission are unchanged.
- Physical result: Main Menu, pause menu, tutorial popups, and gameplay HUD are
  all visible; the panel remains above world objects; image orientation,
  geometry completeness, frame pacing, and head motion remain correct.

Archived candidate:

`Builds/Checkpoints/depth-always-ui-panel-2026-07-31`

- managed:
  `5358A8A8CDAA1390C42BD965D88D1D24574263991B18B4AB785E1963BA43F66A`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Validated VR rendering checkpoint

Rendering milestone completed and frozen on July 31, 2026.

`Builds/Checkpoints/validated-vr-rendering-2026-07-31`

- managed:
  `5358A8A8CDAA1390C42BD965D88D1D24574263991B18B4AB785E1963BA43F66A`
- native:
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

This is the mandatory rollback base for subsequent controller, interaction,
locomotion, and gameplay work. Rendering changes should remain isolated unless
a new physical headset test explicitly requires them.

The next milestone is native OpenXR controller/action support: enumerate and
bind left/right hand poses and common controls, expose them to managed code,
then redirect the existing `PlayerInteraction` ray through a VR controller
without bypassing the game's interaction logic.

## Persistent menu-camera candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- The preceding fitted-menu candidate ran successfully and found all four
  SignIn overlays and all eleven Main Menu overlays, but none appeared in the
  submitted eye images.
- The successful-but-empty pass isolated the failure to the temporary canvas
  conversion: each canvas was restored immediately after
  `RenderSingleCamera`, before Unity's render thread consumed its UI geometry.
- In this candidate, non-gameplay overlay canvases remain bound to one shared
  dedicated UI camera for the lifetime of the menu scene. Both eye textures
  are rendered sequentially through that stable camera binding.
- Canvas render modes, cameras, plane distances, and hierarchy layers are all
  restored on a scene transition, shutdown, and before the gameplay path.
- Gameplay remains excluded from the UI pass. The native smooth 72 Hz/exact-
  pose DLL is unchanged.
- Physical result: menus disappeared from both the monitor and HMD. This
  disproved the render-thread restoration-race hypothesis. The candidate was
  removed from the installed game.

Archived candidate:

`Builds/Checkpoints/persistent-menu-camera-candidate-2026-07-31`

- managed:
  `A42F4F9BC23EBE36CE3CB3A4505566FAA54ED6571A7FDE10D3836E017666BC60`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Unity-default UI projection candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- Restores the temporary per-eye conversion used by the preceding fitted-menu
  candidate, so the original Screen Space Overlay canvases return immediately
  and remain visible on the monitor.
- Changes one rendering variable: the dedicated UI cameras now use Unity's
  default projection and default culling orientation. The prior two invisible
  UI candidates had incorrectly reused the vertical-flip projection and
  inverted-culling treatment required by the stereo world cameras.
- Uses a full viewport for this visibility test. Aspect fitting and menu scale
  will be reintroduced only after the UI is confirmed visible.
- Gameplay remains excluded from the UI pass, and the native smooth 72 Hz/
  exact-pose DLL remains unchanged.
- Physical result: the monitor menu remained correct, but the HMD menu was
  still absent. This rules out the projection/culling inversion as the primary
  visibility failure. The common failure across the invisible candidates is
  moving UI to reserved layer 31.

Archived candidate:

`Builds/Checkpoints/default-ui-projection-candidate-2026-07-31`

- managed:
  `A7A01B5FE75E4D438CA5FBF8423146EF78CD2854849163D8932C75F266CB77C9`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Original UI-layer-only candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- The earlier headset-visible fitted menu camera rendered canvases on their
  original layers. Its generated masks (`0x21` and `0x31`) also included
  Default and TransparentFX, which rendered world geometry and caused the
  doubled, flickering, face-locked regression.
- Every later invisible-menu candidate moved the canvases to reserved layer
  31. The game/URP renderer does not produce the UI geometry through that
  layer in this path.
- This candidate preserves every original canvas layer and restricts the
  dedicated UI cameras to Unity's UI layer 5 (`0x00000020`) only. It cannot
  render layer-0 or TransparentFX world geometry.
- Only active root Screen Space Overlay canvases are captured, matching the
  known-visible implementation. The original overlays are restored immediately
  so monitor menus remain present.
- The test uses Unity's default UI projection and a full viewport. Fitting is
  deferred until visibility is physically confirmed.
- Gameplay and the native smooth 72 Hz/exact-pose renderer are unchanged.
- Physical result: monitor menus remained visible, but no menus appeared in
  the HMD. This shows that some rendered menu graphics depend on descendants
  which retain Default/TransparentFX layers; selecting only existing layer-5
  objects is insufficient.

Archived candidate:

`Builds/Checkpoints/original-ui-layer-candidate-2026-07-31`

- managed:
  `AFC149E444366BF92ACCC61FF3B6FE72CAD31FE4DFAACCB6E1F2A8F3C52779AB`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Temporary supported-UI-layer candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- Temporarily maps only descendants of captured active root overlay canvases
  to Unity's supported UI layer 5 for the dedicated UI render.
- Restores every original layer and canvas setting immediately afterward, so
  monitor menus remain unchanged.
- The UI camera mask remains `0x00000020`; no world object is moved to that
  layer and the camera cannot render Default or TransparentFX world geometry.
- Uses the default UI projection and full viewport until visibility is
  confirmed. Gameplay and native rendering remain unchanged.
- Physical result: monitor menus remained visible, but no menus appeared in
  the HMD. The separate dedicated-UI-camera architecture is therefore removed
  from further menu tests.

Archived candidate:

`Builds/Checkpoints/temporary-supported-ui-layer-candidate-2026-07-31`

- managed:
  `2C0F3F61942CE0ACFA3A273E28ACB568E169465EC3E41757486A50B78F24CABF`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Inline stereo-eye-camera menu candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- Recreates the earliest physically headset-visible menu architecture: active
  root Screen Space Overlay canvases are temporarily assigned directly to the
  stereo eye camera before that eye's normal world render.
- World and menu are rendered together in the existing single eye pass. All
  dedicated UI cameras and second camera renders have been removed, so this
  path cannot create an orthographic duplicate of world geometry.
- Canvas layers remain unchanged. Canvas render modes, cameras, and plane
  distances are restored immediately after each eye render, preserving the
  monitor menu.
- The inline conversion is restricted to non-gameplay scenes. `Main Scene`
  remains on the physically validated smooth render path.
- This test intentionally restores visibility before attempting menu fitting.
- Physical result: monitor menus remained present but the HMD menu was still
  absent. Although the canvas/camera relationship matched the early visible
  build, it still used the later URP in-frame render timing. That timing is the
  remaining architectural difference.

Archived candidate:

`Builds/Checkpoints/inline-eye-camera-menu-candidate-2026-07-31`

- managed:
  `67AD9FE40157B40D98E3DB0E1A28268ECC51787E4F0AAF065A2DC63B0EB5F91B`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Hybrid legacy-menu / smooth-gameplay candidate

Built and installed on July 31, 2026. Partially validated in the headset.

- The earlier headset-visible menu builds used external synchronous
  `Camera.Render()` calls. All invisible menu attempts after the frame-rate fix
  used `UniversalRenderPipeline.RenderSingleCamera` from inside URP's active
  render callback, where Unity does not process the converted screen-space UI
  through the same path.
- SignIn and Main Menu now use the old synchronous eye-camera render timing and
  inline overlay conversion together.
- A nested-render guard suppresses the Harmony URP completion/submission hooks
  invoked internally by each synchronous menu camera. Only the complete stereo
  pair is submitted by the outer frame, preventing a half-rendered OpenXR frame.
- `Main Scene` still uses the exact scheduled URP eye rendering and render-
  thread OpenXR pipeline from the physically validated smooth checkpoint.
- No dedicated UI cameras or second world render are present.
- Physical result: the Main Menu is visible in the HMD. The in-game escape
  menu remains absent because this candidate intentionally excluded every
  `Main Scene` canvas.

Archived candidate:

`Builds/Checkpoints/hybrid-legacy-menu-smooth-gameplay-2026-07-31`

- managed:
  `ED8E3E0226C5019C6816EA29A7EE80CFA1E4525A940F4B00FCFE2F1CDDD4A120`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Pause-menu-aware hybrid candidate

Built and installed on July 31, 2026. Partially validated in the headset.

- Uses `EscapeMenuManager.IsPauseMenuOpened` (with its active menu object as a
  fallback) to detect the in-game escape/settings menu precisely.
- Normal `Main Scene` gameplay remains on the smooth scheduled URP renderer.
- Opening the escape menu switches only that interval to the proven synchronous
  menu-eye path and refreshes the active overlay inventory immediately.
- Closing the menu switches back to the smooth path on the next frame.
- The native renderer is unchanged.
- Physical result: both Main Menu and in-game escape menu render in the HMD.
  Always-on gameplay HUD elements and tutorial/information popups remain absent
  because normal gameplay intentionally stays on the scheduled URP path.

Archived candidate:

`Builds/Checkpoints/pause-menu-aware-hybrid-2026-07-31`

- managed:
  `6A0204A08264431C9B7ADD3D2E96BCD953E8B84E7C700F6B799F9DE409ADBD29`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Gameplay HUD and popup composite candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- Normal gameplay retains scheduled URP stereo world rendering and the smooth
  render-thread OpenXR submission path.
- Active root Screen Space Overlay canvases are rendered once per frame by a
  synchronous UI-only camera into a transparent eye-sized texture. Only the
  captured canvas hierarchy is temporarily moved to supported UI layer 5; no
  world renderer enters the UI camera mask.
- The UI texture uses the fitted `0.85` desktop-aspect viewport so edge HUD,
  minimap, objectives, prompts, and centered tutorial panels remain visible.
- After each scheduled eye world render, a render-context command alpha-blends
  the transparent UI texture onto that eye. This does not add another world
  render and keeps the stereo gameplay camera/pacing path intact.
- Pause/settings menus retain their separately validated synchronous full-eye
  path. Original monitor canvases and layers are restored after UI capture.
- Native OpenXR code is unchanged.
- The log confirmed successful discovery/capture of 20–22 active gameplay
  overlays with approximately 2,140–2,180 transforms, but no UI pixels were
  visible in the HMD. Detection is correct; the intermediate transparent-
  texture alpha composite is the failed stage and has been removed.

Archived candidate:

`Builds/Checkpoints/gameplay-hud-popup-composite-2026-07-31`

- managed:
  `DA9DD3DFD8A7A39F55647488408CB29FD6D440BEC4410A45AE96EFEA9D5C239A`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Direct post-world gameplay UI candidate

Built and installed on July 31, 2026. Rejected by physical headset validation.

- Keeps the smooth scheduled world-eye renders unchanged.
- In the outer URP postfix, after both eye world textures are complete but
  before their OpenXR render event is queued, a synchronous UI-only camera
  renders directly into each eye texture.
- The UI camera uses `CameraClearFlags.Nothing`, so it preserves the completed
  world image. It sees only supported UI layer 5; only captured overlay
  descendants are temporarily mapped to that layer and then restored.
- The render uses the same synchronous screen-space-camera mechanism already
  validated for the Main Menu and escape menu.
- Nested URP hooks remain suppressed during both UI renders, preventing early
  or partial OpenXR submission.
- Removes the transparent intermediate texture, UI/Default blit material, and
  alpha-composite command buffer from the rejected candidate.
- Native OpenXR code remains unchanged.
- Physical result: a solid white box covered the gameplay view. URP treated
  the synchronous UI camera as another base camera and did not preserve the
  previously rendered eye color despite `CameraClearFlags.Nothing`.
- The installed game was immediately rolled back to the confirmed pause-menu-
  aware hybrid checkpoint (`6A0204...`). Main Menu, pause menu, smooth
  gameplay, and the monitor UI are restored; HUD/tutorial capture is disabled.

Archived candidate:

`Builds/Checkpoints/direct-post-world-gameplay-ui-2026-07-31`

- managed:
  `06CE94F53B304B93EA3A172E17E22E536406EDAE08DF878EC6D65E4396240ABA`
- native (unchanged smooth checkpoint):
  `4421B27FE9744DBD078F672A28A644BDE37357B668B10C4285D3111750E0FB28`

## Equipment-display geometry and visibility probe

Built, installed, and startup smoke-tested on August 1, 2026. Physical headset
validation is pending.

- Live diagnostics prove that the produce scale, cash-register screen, payment
  screen, POS terminal, and self-checkout canvases all expose non-empty
  `CanvasRenderer` meshes and materials at plausible physical world bounds.
- The previously attempted VR-only mesh mirrors therefore are not failing from
  absent UI geometry. The remaining split is eye-camera layer/culling versus
  UI material depth/stencil rejection or physical-screen occlusion.
- This diagnostic build adds a small magenta unlit cube on VR-only layer 30 at
  the first visible mesh bound of every nearby equipment display. The probe
  requests `ZTest Always`, disables depth writes/culling, and uses render queue
  5000. It does not alter world rendering, locomotion, or the validated
  instanced-product render path.
- If the probes appear in the headset, VR layer/placement is valid and the next
  fix should sanitize the cloned UI materials' stencil/depth state and offset
  the mirrored surface slightly outward. If they do not, investigate the eye
  cameras' layer-30 culling path before changing UI materials.
- Installed managed SHA-256:
  `73D65D664FC7EAA06652E6CA55643AE1530D571D66FCA430ABC79B3F1D18E00A`
- The SteamVR smoke test initialized OpenXR at 72 Hz, rendered and submitted
  both eyes, logged no startup exceptions, and was closed afterward.

Physical validation showed the magenta probe on every tested equipment screen,
confirming the eye-camera layer and placement path. The follow-up candidate:

- removes every diagnostic cube;
- forces the cloned UI material stencil comparison to Always and resets its
  stencil masks/operation;
- disables inherited UI clip-rect and alpha-clip keywords that depend on
  CanvasRenderer per-draw state unavailable to a MeshRenderer;
- restores full color writes, disables depth writes/back-face culling, retains
  `LessEqual` depth testing, and uses transparent overlay queue 4000; and
- offsets each mirrored mesh 3 mm toward the front of its source UI transform
  to avoid coplanar/physical-screen occlusion.

Follow-up managed SHA-256:
`F24488AF59C0FF54A39D1F9BF9C451E44196297FE92CE3E29D4C9471230C62B1`.
It built with no warnings, initialized OpenXR and both projections without an
exception, and the smoke-test process was closed. Physical equipment-display
validation is pending.

Physical testing then supplied the decisive distance behavior: equipment
screens render while distant and disappear only after the player approaches.
The mirror visibility predicate was incorrectly copying `CanvasRenderer.cull`,
which is calculated for the game's desktop camera rather than either VR eye.
The VR mirror was therefore disabled as soon as the desktop renderer culled the
nearby surface. The follow-up build removes only that dependency; active,
nontransparent renderers with a valid mesh/material remain enabled for the VR
eyes regardless of desktop-camera culling. Managed SHA-256:
`E6415D16680C269C8959B3E7D251B75EFB54629FCF36C35542295C35785A5654`.
It built with no warnings; physical close-range validation is pending.

The focused transition trace conclusively identified the two display paths:

- At roughly 2.0 m and farther, the live equipment Canvas is disabled and the
  visible screen is the game's baked LOD texture.
- Inside roughly 2.0 m, the live Canvas becomes enabled and the baked LOD is
  removed. Its 37 scale UI meshes (and equivalent checkout meshes) remain
  non-empty, uncullled and opaque; all VR mirrors become enabled.
- Despite those valid states, the cloned `UI/Default` material produces no
  close-range pixels through a `MeshRenderer`. The hard cutoff is therefore the
  normal LOD handoff exposing an incompatible live-Canvas mirror material, not
  an incorrect LOD threshold, missing mesh, camera near plane, or occlusion.

The next candidate uses `Sprites/Default` for the VR-only close-range mirrors,
preserving each Graphic's texture, UVs, transparency and mesh vertex colors
with a shader designed for ordinary mesh rendering. It falls back to the
source shader only if the sprite shader is unavailable. Managed SHA-256:
`97E0AB7A83B911476BF1E63ABA8F0AC00B33D7B170E3E30365D4C41288786EE6`.
It built with no warnings; physical handoff validation is pending.

The `Sprites/Default` candidate still rendered no pixels at close range. A
decisive follow-up applied the same magenta URP unlit material that worked on
the marker cubes to the *actual Canvas meshes*. Those meshes also remained
completely absent. This proves `CanvasRenderer.GetMesh()` output from these
equipment canvases cannot be reused through an ordinary `MeshRenderer` in this
player, independent of source texture, UI shader, stencil, depth, culling, or
LOD state. The mesh-mirror approach is rejected.

The replacement candidate captures each nearby enabled equipment Canvas using
its native `CanvasRenderer` path into a dedicated 1024x1024 transparent texture
and displays that texture on an ordinary VR-only physical quad. It:

- captures at 30 Hz and limits work to the four nearest screens within 4 m;
- preserves/restores every source layer, camera assignment and Canvas state;
- derives each quad's physical center and dimensions from the live UI bounds;
- places the quad 6 mm toward the viewer on layer 30; and
- leaves the source Canvas active for controller raycasting while changing only
  the visual path.

Managed SHA-256:
`5D69858FCDAA814911E17CF902BC12F23A202B4D1463AB14EBC0F69CF8D8E9C0`.
The build completed without warnings, initialized SteamVR/OpenXR and both eye
projections without errors, and the startup process was closed. Physical
close-range validation is pending.

Physical validation confirmed that the canvas-to-texture panels render at the
close LOD, but they were viewed from the back and therefore mirrored. The
controller laser also continued targeting the head-locked gameplay panel and
passed visibly through equipment screens.

The corrected candidate:

- chooses the Canvas normal facing the HMD and uses that same orientation for
  both the capture camera and physical panel, so the displayed texture is not
  mirrored;
- intersects the right-controller ray against nearby equipment panels before
  considering the head-locked gameplay panel;
- shortens the visible laser and places its reticle at the equipment hit;
- projects the physical hit point through the game's main camera for the
  original world-space `GraphicRaycaster`; and
- restricts hover/click candidates to descendants of the hit equipment Canvas,
  preserving the existing trigger click pipeline for register/scale buttons.

Managed SHA-256:
`3B892C5B98E3B67945E16D4A2F43727B69001C74DFBAB01263903592B5D3F474`.
It built without warnings; physical orientation and number-button interaction
validation are pending.

Physical testing showed Bank and Music Player render, while Market, Management,
and Pricing open only on the monitor. Logs confirm all five app canvases are
discovered, their equipment panels are created, and no capture exceptions
occur. The failing apps contain substantially larger scrollable/off-screen
child hierarchies; sizing their panel from combined child mesh bounds can zoom
or offset the visible root window, while the simpler Bank/Music layouts happen
to fit.

The follow-up candidate uses each computer Canvas root `RectTransform.rect` as
the authoritative capture framing and physical hit surface, falling back to
combined renderer bounds only outside the computer hierarchy. It also expands
the panel-edge ray tolerance from 0.500 to 0.505 so the white reticle remains
stable along the monitor/app-icon boundary. Managed SHA-256:
`6B20739182E932577F41F17436AA8865ADD67D1BF9908CE8C482B361BCDA84DD`.
It built without warnings; all-app rendering and edge-reticle validation are
pending.

Physical validation confirmed the corrected equipment panels are oriented
properly and controller hover/click works. Follow-up usability changes:

- reduced the universal UI laser reticle from 32 mm to 10 mm so it no longer
  obscures small credit-card and keypad controls;
- removed the open management-computer `Desktop Canvas` from the head-locked
  gameplay-panel capture;
- routes that Canvas through the same physical nearby-screen capture used by
  registers/scales while the computer is open; and
- reuses the validated physical ray intersection, shortened laser, original
  Canvas projection and descendant-only hover/click filtering for computer
  controls.

Managed SHA-256:
`8E8F45F29D2E86CF8A69372B7274024F61C5799AD787CD8F8E32F6804AE265FB`.
It built without warnings; physical reticle-size and management-computer
interaction validation are pending.

Physical validation confirmed the management desktop renders and its app icons
click, but the green reticle has poor contrast, and opened applications update
only the monitor view. Runtime inventory proves `Pricing App`, `Music Player
App`, `Bank App`, and `Management App` are independent root world-space
canvases under `---GAME---/Computer &&/Screen`, not descendants of `Desktop
Canvas`.

The follow-up candidate:

- changes the universal 10 mm reticle from green to white;
- treats every active world-space Canvas below the computer screen hierarchy as
  part of the physical monitor capture path;
- preserves each app Canvas as its own transparent physical panel; and
- offsets panels according to Canvas sorting order, so an open app (order 5)
  renders and receives the nearest controller hit above the desktop (order 0).

Managed SHA-256:
`5F5435EA0863C112315A31BF46B20DC2FD0EBDA4A117AB3ACA61914A9E2803BA`.
It built without warnings; physical contrast, app rendering and app interaction
validation are pending.

Removing desktop `CanvasRenderer.cull` inheritance did not change the exact
close-range cutoff. A headset screenshot showed a hard transition at the
equipment's close-detail boundary rather than gradual near-plane clipping.
Because the earlier magenta probes used `ZTest Always` and were visible on all
screens, while the UI mirrors retained `LessEqual`, the next candidate applies
the probe's proven depth behavior to the VR-only UI mirrors: `_ZTest=Always`
and render queue 5000. This prevents the close-detail glass/screen mesh from
covering the UI when its LOD becomes active. Managed SHA-256:
`C81EBAF58C4D830158B61DE815F938A96F0E795DA92C7867D399F512F1128ACF`.
It built with no warnings; physical close-range validation is pending.

Subsequent physical testing confirmed that consolidating the entire computer
`Screen` hierarchy into the Desktop capture makes all five apps render and
interact. However, the Canvas-to-texture path reduced normal gameplay from the
previous steady 72 FPS to roughly 40 FPS, and the white reticle could become
edge-on and disappear at some viewing angles.

The interaction-gated performance candidate:

- creates/captures the computer panel only while `Computer.OpenPC` is true;
- creates/captures scale panels only while `ScaleInteraction.enabled` is true;
- creates/captures register, payment and POS panels only while
  `CheckoutInteraction.enabled` is true;
- destroys all extra equipment panels when none of those interactions is
  active, leaving the game's normal distance-screen rendering untouched; and
- billboards the 10 mm white reticle toward the current HMD pose while keeping
  it slightly in front of the laser hit surface.

Managed SHA-256:
`F83BE969DFC0B4878387034CE89E8D647B291F6E111CBB9F9E0A55CCBFB6252F`.
It built without warnings and was installed with a matching hash. Physical FPS,
active-device rendering, and reticle stability validation are pending.

Physical testing of that candidate showed correct activation-gated screens but
an additional regression to roughly 30 FPS. Code inspection found a concrete
CPU-side cause: `IsComputerDesktopOpen()` performed a full
`FindObjectsOfType<Computer>()` scene traversal every time it was queried, and
the new panel gate caused it to be queried twice per rendered frame. The scale
and checkout resolver could likewise perform a full search every frame whenever
either component was absent.

The corrected candidate caches the discovered computer objects and refreshes
the cache at most once per second (or immediately after a scene change). It also
rate-limits the scale/checkout lookup unconditionally, including while a device
type is absent. The per-frame path now reads only cached component state.
Managed SHA-256:
`6FEBD87F5268297BF18D388561272E4655E80A7569B1EC945FF36328C3BCF58D`.
It built without warnings and was installed with a matching hash. Physical FPS
validation is pending.

Physical testing confirmed performance improved substantially after removing
the per-frame scene traversals. The white computer cursor still disappeared at
some positions but became visible again when the HMD viewing angle changed.
The equipment panel and cursor materials both used render queue 5000, allowing
transparent-render sorting to draw the opaque panel after the cursor depending
on view position.

The cursor-order candidate moves equipment panels to queue 4990, leaves the
cursor at queue 5000, gives its renderer maximum sorting order, and positions
the billboard 12 mm from the hit point toward the HMD rather than 8 mm backward
along the controller ray. Managed SHA-256:
`024C0BA05485FF0340D7C133EC9A2D3663C4B9E50F32E44BFF86940842D21E11`.
It built without warnings and was installed with a matching hash. Physical
cursor stability validation is pending.

Physical testing confirmed the cursor-order candidate completely fixes the
angle-dependent white reticle disappearance, and the cached device lookup
restores substantially better performance. Controller mapping work resumed
from the validated world-interaction checkpoint.

## Controller tool-wheel candidate

- Holding the left controller's secondary face button (Y on Oculus-style
  layouts) opens the game's existing `SgWeaponWheel`.
- While held, the left thumbstick is routed to the wheel's existing
  `PrioritizeClosest` selection method.
- Releasing Y invokes the wheel's existing `SelectHighlighted` method and then
  closes it.
- HMD-relative locomotion and smooth turning are suspended while the VR-owned
  tool wheel is visible; pause, right-trigger interaction, UI pointer, and all
  rendering paths are unchanged.

Managed SHA-256:
`CADB77EFCA2924B1DC715DDE58D7988130613B778F1878C51BBA68EB2B0A6FE7`.
It built without warnings and was installed with a matching hash. Physical
open/highlight/select validation is pending.

Physical testing showed the first tool-wheel candidate appeared only briefly,
even while Y was held, and its associated tutorial popup was also immediately
dismissed. The OpenXR log correctly distinguished left Y (`mask=0x002`) from
right B (`mask=0x040`). The actual conflict was the wheel asset's original
`SgWeaponWheelInput`: because its keyboard/gamepad Show Weapon Wheel action was
not held, its own `Update()` closed the wheel immediately after the VR code
opened it.

The corrected candidate temporarily disables only that original wheel input
component while the VR Y hold owns the wheel, reasserts visibility if another
game transition closes it, and restores the component's exact previous enabled
state on release. It also calls `SelectHighlighted` only if the left stick
actually crossed the selection deadzone, preventing a simple Y press/release
from selecting a default slice or inadvertently advancing a newly displayed
tutorial. Managed SHA-256:
`28E1571AF79C249D3855F0078E28AF0D47D8B4312D10CFD0B29872036C5D92F0`.
It built without warnings and was installed with a matching hash. Physical
hold/highlight/release and tutorial persistence validation are pending.

Physical testing found left-Y plus left-stick selection ergonomically awkward
and inconsistent. The full log also showed right-trigger transitions while Y
was held (`mask=0x102`). Because the normal controller UI pointer remained
active during the wheel, a trigger used while experimenting with laser
selection could carry through wheel closure and click the newly displayed
tutorial OK button, making the tutorial appear to dismiss automatically.

The follow-up candidate routes wheel direction through the right thumbstick;
smooth turning remains suspended while the wheel is visible. It suppresses the
normal controller UI pointer throughout the wheel interaction and keeps it
suppressed after closure until the right trigger has returned below its release
threshold. This prevents a trigger held or released during tool selection from
clicking a tutorial or other popup that appears immediately afterward.
Managed SHA-256:
`A60D7EBCB86D19085666FA655D30EB9EAF24466AE376F639D0A531EC3BFC5AEE`.
It built without warnings and was installed with a matching hash. Physical
right-stick selection and tutorial persistence validation are pending.

Physical testing clarified that the tutorial regression is independent of
tool-wheel input: the information popup appears immediately on level load and
vanishes from the HMD without user input. The log ended with
`gameplayMenuOpen=True` even though the user had not described opening the
pause menu. `IsGameplayMenuOpen()` used the reliable
`EscapeMenuManager.IsPauseMenuOpened` flag plus a broad fallback that treated
the manager's parent `m_Menu.activeInHierarchy` as an open pause menu. That
parent can become active during level-start UI initialization, incorrectly
switching VR away from the normal gameplay UI panel that contains the tutorial.

The corrected candidate removes the parent-object fallback and switches render
paths only for the explicit pause flag. Separately, right-stick tool selection
now converts the stick direction to a 0-360 degree angle and calls the wheel's
direct `HighlightClosest(angle)` method; the previous `PrioritizeClosest`
method expects pointer/screen positioning and did not respond to a raw stick
vector. Managed SHA-256:
`2DE8FBD52AF3D34DBDF202115310AB67D527B98163A4AA3CA6B9FCA4952D3501`.
It built without warnings and was installed with a matching hash. Physical
tutorial persistence, pause-menu rendering, and wheel highlighting validation
are pending.

Physical testing confirmed right-stick highlighting now responds, but its
reference axes were rotated: stick up selected right, right selected up, down
selected left, and left selected down. The correct wheel convention is zero
degrees at up, so the angle calculation changes from `atan2(y, x)` to
`atan2(x, y)`.

The tutorial still vanished without any level-start controller input. The log
showed the normal gameplay panel successfully captured 22 canvases at scene
entry, then refreshed with only 20 canvases; therefore two UI canvases were
actually deactivated rather than merely lost during a VR render-path switch.
The exact tutorial shown in the supplied screenshot is
`GridSystemInfoCanvas`, whose public `Show` setter and `Close()` method control
its canvas group and OK button.

The new narrow guard records when that canvas is shown and rejects an automatic
`Show=false` or `Close()` until the existing VR pointer dispatches a real click
to a descendant of the same canvas. The click is then permitted through the
game's original OK handler. Pause menus, other popups, normal UI clicks, and
rendering are unchanged. Managed SHA-256:
`4BA3DB1FFC45C97F34A1A931F89148B8413EFAC10A3E5DB51FABEA15F7948445`.
It built without warnings and was installed with a matching hash. Physical
tutorial persistence/dismissal and corrected wheel-direction validation are
pending.

Physical testing confirmed the corrected right-stick tool-wheel directions are
now visually correct. The `GridSystemInfoCanvas` close guard did not prevent
the level-start tutorial from disappearing, so the tutorial regression remains
open and is no longer being treated as a blocker for controller mapping.

## Left-thumbstick sprint candidate

- Extends the native OpenXR action set with a boolean `thumbstick_click` action
  bound to `/user/hand/{left,right}/input/thumbstick/click` for the existing
  Touch and Index profiles.
- Expands the exported controller snapshot from 48 floats (24 per hand) to 50
  floats (25 per hand), preserving indices 0-23 and placing each hand's stick
  click at index 24.
- Holding the left stick click during gameplay routes through the local
  controller's existing `InputActions.SprintInput(bool)` while movement is
  injected, then restores the original sprint and gamepad-sprint fields after
  the authoritative `FirstPersonController.Move()` call.
- Sprint is unavailable in menus or while the VR tool wheel owns the sticks;
  locomotion, turning, UI, interaction, and rendering behavior are unchanged.

Installed hashes:

- managed:
  `8BC2C5C91083B8EF7DF89DD76D75442A1B5DE141C210C2FA22BE3881DC5636D3`
- native:
  `43074E37428E18E047513F9A216BDEFBC931726A5338AC5B96D48B8A19D44674`

Both builds completed without warnings and were installed with matching hashes.
Physical thumbstick-click detection and sprint-speed validation are pending.

Physical testing found sprint became functional only after clicking the game
window once with the mouse, including after a clean restart. The log proves
this is not OS/OpenXR focus: `Application.isFocused=True` and the OpenXR session
was `FOCUSED` before the click. The first sprint route also executed, indicating
the dependency is inside `InputActions.SprintInput`, whose behavior can vary
with Unity's last active input-device mode; a mouse click changes that mode.

The follow-up candidate mirrors the already validated movement override: it
sets `InputActions.m_Sprint` directly for the authoritative local player's
`FirstPersonController.Move()` call and restores the original sprint fields in
the postfix. This bypasses only last-device interpretation while retaining the
game's native movement/sprint consumption. Controller diagnostics now include
left/right stick-click values and dedicate mask bits 10/11 to their transitions.

Managed SHA-256:
`223B1501A4811293D2FCEC02D5F9ADB2EC28DD6B3289AC8512199168C7166532`.
It built without warnings and was installed with a matching hash. The native
thumbstick-click build remains unchanged. Clean-start sprint validation without
a mouse click is pending.

Physical retesting showed that the direct `m_Sprint` override still required a
one-time mouse click. A fresh diagnostic log nevertheless recorded the native
left-stick-click action and the managed sprint route before that click, while
both Unity application focus and the OpenXR session were focused. This rules
out window focus, OpenXR focus, and controller-action delivery; the remaining
gate is internal to `FirstPersonController.Move()`'s sprint-path selection.

The next candidate bypasses that selection without replacing movement. While
the OpenXR left stick click is held, it temporarily promotes the local
controller's `MoveSpeed` to its `SprintSpeed` for the original
`FirstPersonController.Move()` call, then restores `MoveSpeed` in the postfix.
The game's original acceleration, collision, gravity, and animation update
remain authoritative. The direct sprint-field override is retained as well.

Managed SHA-256:
`004CB4A0F751E1E88CFF5B33210855FCDAF2BB72CC2A6770ED1B073462930006`.
The build completed without warnings and was installed with a matching hash.
The native thumbstick-click build remains unchanged. Clean-start validation is
pending.

Physical clean-start testing confirmed that the temporary `MoveSpeed`
promotion fixes sprint without any mouse click. Left-stick-click sprint is now
validated.

## Right-primary jump candidate

- Maps the right controller's primary face button (A on Oculus-style layouts)
  to the local player's existing `InputActions.onJump` event on its rising
  edge.
- The mapping is active only during normal gameplay while movement interaction
  is enabled. It is disabled in menus and while the VR tool wheel owns input.
- Holding A does not retrigger. Locomotion, sprint, turning, interaction,
  rendering, and all existing controller mappings are unchanged.

Managed SHA-256:
`87043395128D69593EA1D3F4006C9079E3AE7B063F7CBB36705FE88198F6C14E`.
The build completed without warnings and was installed with a matching hash.
Physical jump validation is pending.

Physical testing confirmed that right-A jump works. The mapping is validated.

## Left-primary drop candidate

- Maps the left controller's primary face button (X on Oculus-style layouts)
  to `PlayerInteraction.onDrop`, mirroring both its press and release states.
- Drop is active only during normal gameplay and is released automatically if
  gameplay input becomes unavailable, preventing a stuck held state.
- Both grip controls remain unused for later held-object behavior. Existing
  locomotion, sprint, jump, tool-wheel, pause, interaction, and rendering paths
  are unchanged.

Managed SHA-256:
`05A0F76EDEAF8B19078273260A8C5D5CD13F66643461AE580869AB546FBE2EDA`.
The build completed without warnings and was installed with a matching hash.
Physical drop validation is pending.

Physical testing confirmed that X reaches the correct box-drop flow: it enters
placement mode, and right trigger can complete a basic drop. Precise placement
does not yet follow the controller because `PlayerObjectHolder` calculates its
preview through a separate `m_Camera`/`PlacingRaycast()` path rather than the
already redirected `PlayerInteraction` ray.

The placement follow-up temporarily gives the local player's
`PlayerObjectHolder.PlacingRaycast()` the right-controller aim pose and restores
the camera immediately afterward. The original placement-mode raycast,
collision checks, snapping, hologram, and final trigger confirmation remain
authoritative. Remote players and ordinary interaction are untouched.

Managed SHA-256:
`A47A2DFA916DF38A0E0D70533FE8257E6B15A0649342002787DE759E973CC904`.
The build completed without warnings and was installed with a matching hash.
Physical controller-directed placement validation is pending.

Physical testing confirmed that the placement hologram follows the right
controller and precise placement works correctly. X drop and controller-aimed
placement are validated.

## Right-grip throw candidate

- Maps right-controller squeeze to `PlayerInteraction.onThrow`, preserving the
  game's native press/release throw flow.
- Uses 0.75 press and 0.25 release thresholds to prevent noisy grip values from
  repeatedly toggling the action.
- The grip is automatically released whenever normal gameplay input becomes
  unavailable. Existing drop/placement, trigger interaction, locomotion,
  rendering, and other mappings are unchanged.

Managed SHA-256:
`605B65B9CECAE82AB0A272FEFF83C608F4ADB6A4E44444D54AA8187E48540062`.
The build completed without warnings and was installed with a matching hash.
Physical throw validation is pending.

Physical testing confirmed that squeezing and releasing the right grip invokes
the native throw flow. Right-grip throw is validated.

## Left-trigger open/close candidate

- Maps a left-trigger pull to the existing `PlayerInteraction.onOpenClose`
  action, primarily for opening and closing held boxes.
- Uses 0.75 press and 0.25 release thresholds and fires only once per pull.
- The independently validated right-trigger interaction/UI pointer is
  unchanged. The mapping is restricted to normal gameplay input.

Managed SHA-256:
`E51F1CFF96521EBEF62D6F29320C59B5C1742F2BF95E1E952192247929A1B785`.
The build completed without warnings and was installed with a matching hash.
Physical box open/close validation is pending.

Physical testing rejected the `onOpenClose` route: left trigger did nothing.
Keyboard verification established that the game uses two distinct actions for
held boxes—left click/Use opens a closed box, while C/Close closes an open box.

The corrected candidate checks the local `BoxInteraction`'s active box and
open state on each left-trigger press. A closed box receives the native
`PlayerInteraction.onUse(true/false)` press/release pair; an open box receives
the native `PlayerInteraction.onClose` action. No action is sent when the local
player is not holding a box.

Managed SHA-256:
`3C70D00AA4F9EF782666B3547EB135ADC5C68885DA22E593DCCCA98611ECC13F`.
The corrected build completed without warnings and was installed with a
matching hash. Physical open/close toggle validation is pending.

Physical testing confirmed that separate left-trigger pulls now open and close
the held box correctly. The mapping is validated.

## Open-box stocking candidate

- While the local player holds an open box, right trigger now mirrors the
  native Use press/release action used by held left-click, allowing continuous
  product placement. In every other state it retains the validated
  `ClickSimulate()` interaction route.
- `BoxInteraction.Update()` temporarily receives the right-controller aim pose
  so its independent product placement/taking ray follows the laser, then its
  camera is restored immediately.
- UI clicking, ordinary world interaction, box placement, throwing, rendering,
  and remote players are unchanged.

Managed SHA-256:
`FE6D35A916E483B2446B54072E23C381C1A12B91530473DFBE192AB3EF646D27`.
The build completed without warnings and was installed with a matching hash.
Physical stocking and controller-ray validation are pending.

Physical testing confirmed stocking works, but after stocking and dropping the
box, subsequent boxes could not be picked up. `BoxInteraction.m_Box` can retain
the last box after it is dropped, so that field alone falsely kept the
right-trigger route in stocking mode. The correction additionally requires
`PlayerObjectHolder.CurrentObject` to be non-null for stocking, box-ray, and
open/close routing. Once the box is dropped, right trigger immediately returns
to the validated normal `ClickSimulate()` pickup path.

Managed SHA-256:
`3D13ADA36BC762C8F72E8ED0A4570F3078EBFB519B8743BD62396AE6B7A760D2`.
The correction built without warnings and was installed with a matching hash.
Repeated stock/drop/pickup validation is pending.

Retesting showed the regression affected every world interaction after stocking,
not only box pickup. The log confirmed all right-trigger press and release
transitions continued arriving. The fault was therefore the broad
`PlayerInteraction.onUse` broadcast: it invokes every currently subscribed
interaction handler, allowing an unrelated handler to consume or retain the
Use state.

The corrected stocking candidate calls only the local active
`BoxInteraction.OnUse(true/false)` handler and stores that exact component for
the release transition, even if the active-box fields change meanwhile. The
validated left-trigger open/close toggle is narrowed similarly to
`BoxInteraction.OnUse`/`OnClose`. Normal right-trigger pickup continues through
`PlayerInteraction.ClickSimulate()`.

Managed SHA-256:
`8B9693EFAE4F66D01280CED0CBE08ABCA248802435598C3ADEECAB97D95374A7`.
The isolated-handler build completed without warnings and was installed with a
matching hash. Full stock/drop/general-interaction validation is pending.

Physical retesting still left all world interaction unavailable after stocking,
and one run also experienced a major frame-rate drop. Both stocking candidates
were rejected. The entire experiment was removed: right trigger is again the
previous rising-edge `ClickSimulate()` mapping, and the per-frame
`BoxInteraction.Update()` camera patch is gone. Source was rebuilt and produced
the exact SHA-256 of the previously validated open/close checkpoint:
`3C70D00AA4F9EF782666B3547EB135ADC5C68885DA22E593DCCCA98611ECC13F`.
That matching rollback was installed. Baseline interaction and performance
revalidation are pending before stocking is approached again.

Physical testing confirmed the rollback restores pickup, drop, open/close,
placement, and general interactions with no observed frame-rate drop.

The next isolated stocking candidate adds no per-frame patch and never invokes
or retains `onUse` state manually. On a right-trigger rising edge while an open
box is actually present in `PlayerObjectHolder`, it calls the game's public
`PlayerInteraction.HoldClickSimulate()` helper once. All other trigger presses
continue through the validated `ClickSimulate()` route. This test is intended
to establish whether the game's own hold simulator can both stock and clean up
interaction state safely before controller-directed box aiming is reconsidered.

Managed SHA-256:
`7D09D2FAC5E830ACF2392E4E1E7D9A90F07EF42672E21C5E962D2F0EC85ECBB2`.
The isolated candidate built without warnings and was installed with a matching
hash. Stocking behavior, post-drop interaction, and performance are pending.

Physical testing rejected `HoldClickSimulate()`: one trigger press emptied the
entire box into the shelf rather than placing one product, subsequent box
pickup remained unavailable, and repeated attempts could pick up a whole shelf.
The candidate was removed immediately. The rebuilt managed DLL again exactly
matches the validated baseline SHA-256
`3C70D00AA4F9EF782666B3547EB135ADC5C68885DA22E593DCCCA98611ECC13F`
and was reinstalled. Stocking will not be modified again until its normal
press/release lifecycle can be reproduced without either direct event broadcast
or forced hold simulation.

## Stocking lifecycle diagnostic build

- Starts from the exact validated `3C70...` behavior; no input mapping,
  interaction ray, rendering, or per-frame logic is changed.
- Adds event-only Harmony logging around local-player
  `PlayerInteraction.OnUse`, `ClickSimulate`, `SetFreeInInteraction`, and
  `BoxInteraction.OnUse`/`OnDrop`.
- Each log records before/after state including Use, holding, input-consumed,
  interaction-active/stopped, current target, held object, active box, box-open,
  placement, and box holding-use flags.
- The diagnostics run only when one of those actions occurs, so they should not
  affect normal frame time.

Managed SHA-256:
`0C9475E3B058A4F34D2774F4200E6BF0D170B0AF75DE7AAF859E076592E40F52`.
The build completed without warnings and was installed with a matching hash.
Normal mouse-versus-controller stocking lifecycle capture is pending.

The diagnostic capture identified the missing controller lifecycle transition:

- `ClickSimulate()` changes `m_IsInteractionInputConsumed` from false to true
  on controller press.
- A physical mouse release reaches `PlayerInteraction.OnUse` and changes only
  `m_IsInteractionInputConsumed` back to false. It does not broadcast
  `BoxInteraction.OnUse(false)` and does not clear `m_Use`.
- Because controller input was rising-edge-only, its consumed flag never
  received that release cleanup. An open box therefore continued stocking until
  empty, and later clicks remained consumed or targeted stale interactions.

The corrected candidate retains `ClickSimulate()` on right-trigger press and,
on trigger release (or gameplay-input loss), performs only the observed native
cleanup: `m_IsInteractionInputConsumed = false`. It adds no box handler, hold
simulator, ray patch, or per-frame work. Lifecycle diagnostics remain enabled
for physical validation.

Managed SHA-256:
`B22C5A45A91302BDC101725FD59FB5AA38DAF45A53234147F3E340634A6C9248`.
The build completed without warnings and was installed with a matching hash.
One-product stocking, trigger release, post-drop interaction, and performance
validation are pending.

Physical testing confirmed that clearing both the consumed input flag and the
active local `BoxInteraction.m_holdingUse` flag on right-trigger release limits
a quick trigger pull to one product. General interaction and subsequent box
pickup also remain available. However, setting `BoxInteraction.m_Ray` in
prefixes for its three check methods did not redirect the selected shelf slot;
the game continued highlighting the camera-selected shelf above the controller
target.

Inspection of the generated `BoxInteraction` surface shows that it owns both
`m_Ray` and `m_MainCamera`. The native check code can rebuild `m_Ray` from
`m_MainCamera`, which explains why assigning the stored field at method entry
was ineffective. The next candidate temporarily redirects only that camera
during `CheckForInteraction`, `CheckForPlacingItem`, and
`CheckForTakingItem`, while also seeding `m_Ray`. Each postfix immediately
restores the original camera transform. This avoids the rejected full
`BoxInteraction.Update()` patch and leaves the now-validated trigger lifecycle
unchanged.

Managed SHA-256:
`7774C012918C2D1F962393962A410F61C00B41852035BFA3C5412F104D0BBD9E`.

Runtime tool calibration is disabled during normal play to prevent accidental
thumbstick-click calibration. The calibration code remains available for a
future session. The latest combined controller build/install (LT+RT cash
handling, two-thumbstick end-day chord) is
`AAAF61DE7D8ADB58735D9A2DEE050C76931E89972B9E129E8CEB4FCBF7DD53F9`.

Right-primary approval now also handles `PAYMENT_CREDIT_CARD`, so card-reader
transactions can be approved even when the in-world checkmark is not visible.
Build/install checkpoint:
`73D5F00C02BBD25AB27A293383391550F5931250B35A085DABCD4AC3AD3E7A75`.

Card approval was corrected to call `PosTerminal.Approve()` directly in the
`PAYMENT_CREDIT_CARD` state, with a right-aim raycast fallback when the active
terminal reference is missing. Build/install checkpoint:
`6534202089F68EAC4FA61ABD76E8B3545E0933D4B974A5ACCBDAD5AA22852493`.

The transaction approval check now runs before the movement-controller gate,
because card-terminal focus may make that controller reference unavailable.
An A-button rising-edge diagnostic records checkout state and relevant gates.
Build/install checkpoint:
`C88F61E3E6D59E2CA51ACAC890F2720BD0A18C035262A55EE19B40775B79ED18`.

The card-payment state is now admitted by the approval helper's outer guard,
making the `PosTerminal.Approve()` branch reachable. LT+RT change removal now
calls `Checkout.AddOrRemoveChange(money, false)` directly and logs collected
change before/after. Combined build/install checkpoint:
`82997E812089B52D3EE4497FF926A97F817D0B2AF01C17DD5C7A933B9FD91E99`.

Left-secondary Y is now context-sensitive: while the local player is actively
at a checkout it invokes `CheckoutInteraction.OnOpenClose()` and suppresses the
tool wheel for that press; elsewhere Y retains the existing tool-wheel hold.
Build/install checkpoint:
`C33C9BAC531279AC919E5B356E5C587EC7D7375F2E7FD33FB7E170F55F9D33AE`.

Checkout Y context detection now accepts the checkout hit by the right-controller
aim ray, not only an already-active checkout interaction. The aimed checkout is
bound with `SetCheckout()` before `OnOpenClose()` is invoked. Build/install
checkpoint: `F3F2C69CD92B8453B0FA6D5EDF202D906F95C87C95D7E88609150294D4588605`.

While the in-game computer desktop is open, right-thumbstick vertical input now
dispatches Unity `IScrollHandler` events to the UI element under the VR cursor.
Scroll rate scales with stick deflection, and smooth turning is suppressed for
the duration of computer use. Build/install checkpoint:
`60487AA47B8FA470FD449F93068153226065222C3397A6C0A44351B829CF26EB`.

Computer scrolling now adjusts an active `ScrollRect` incrementally at 0.35
normalized units per second, scaled by right-stick deflection. Nonstandard
scroll handlers retain a throttled fallback with much smaller deltas. This
replaces the overly aggressive repeated wheel events that jumped to the end.
Build/install checkpoint:
`62BE259442C229FBF8B2C20909AEAFBEF2A1D8AE48AA7CBAE44AB051ECD3CAD4`.

Expanded Unity Dropdown/TMP_Dropdown lists and their click-outside blockers are
now admitted by the VR UI raycaster while the computer desktop is open, even
though Unity reparents those temporary objects outside the equipment canvas.
This allows filter choices and filter collapse to receive laser clicks.
Build/install checkpoint:
`3763C1B890AEF8CA6C1436AA12249BEEEC057997B7D001A0C40E8A7120EA5974`.

The game did not use the expected dropdown/blocker object names. While the
computer is open, the VR pointer now trusts EventSystem ordering and admits its
top result outside the equipment root. After clicking an external computer
popup object, cached pointer wrappers are reset without dispatch to avoid a
destroyed/invisible dropdown object blocking later clicks. Build/install:
`30FD43EE750E0807A098094378DE73F7F785176491CABC807CE6F5BD812949EC`.

Live diagnostics showed `TMP_Dropdown.IsExpanded=true` while EventSystem
returned only the desktop wallpaper; the generated option list never entered
the raycast stack. Expanded computer dropdowns now use direct screen-rectangle
hit testing against active dropdown/item toggles, set the hit toggle on, and
always call `TMP_Dropdown.Hide()` for cleanup. Build/install checkpoint:
`D584219C0912F126E7638A2D34F75914EEF2134319085E3C4A6DEF4CC21856FD`.

The temporary controller calibration position bound was widened from +/-2 m to
 +/-5 m.  The previous lower Y bound was visibly preventing the mop from being
moved farther down during manual positioning.  The once-per-frame calibration
guard remains in place to prevent runaway accumulated offsets.  Build/install
checkpoint: `05130FE40B5345783A7AC255A0ACBB2EBA90DC4427B8BBF51EF7BDCC8902D7E4`.

Controller-held tool attachment was corrected in the next build. Mop, sponge,
and tablet now follow their native interaction state (`MopInteraction.Enable`,
`Sponge.IsEnabled`, and `TabletDevice.m_IsOpen`) instead of the shared
ToolCamera hierarchy, preventing the tablet from appearing with other tools.
Held crates are resolved from `CrateInteraction.m_CurrentCrate` for the local
player and follow the left controller. The build completed successfully and
was installed with matching SHA-256 hash
`F727C7C1CA55D758E717A2235F6AA579FB1C76C099DE58A3B3BCE29C2150D003`.

Physical validation showed that the state-gated attachment build still hid the
mop and sponge and did not move the crate. Inspection of the generated game
interop API identified the authoritative visual targets as
`MopInteraction.m_Mop` and `Sponge.SqueegeeModel`; these are now followed when
their exact model is active. Held boxes/crates are no longer moved directly,
because the game's carrying update can overwrite their world transform.
Instead, `PlayerObjectHolder.m_ObjectHolder` follows the left controller while
`CurrentObject` or the local `CrateInteraction.m_CurrentCrate` is populated.
The corrected build installed with matching SHA-256 hash
`313F851BAB0D787CA65AAA574AA6CA440E1DB29B65F4816CBD6B0D7CE3A586A9`.

The preceding correction still had no visible effect. Existing runtime
hierarchy diagnostics clarified that the tool-wheel crate is the local
`Camera Pivot/Crate` object, not `CrateInteraction.m_CurrentCrate`, and that the
visible meshes are separate child objects exposed by `Mop.MobModel`,
`Sponge.SqueegeeModel`, and `Crate.CrateModel`. A new candidate resolves each
component directly beneath the local player's `Camera Pivot`, follows the
corresponding visual child, and gates it with that tool's `IsEnabled` state.
Attach/restore transitions now emit `[ControllerAttachment]` log entries for
physical validation. Installed candidate hash:
`912E7D1C1CAF2C1D09B99239EF92B03A8E1D2A35862D009B61BAB829CD34667E`.

Physical validation confirmed that the tool-wheel crate attached correctly,
while mop and sponge remained invisible. The new `[ControllerAttachment]`
diagnostics proved both exact models were activating, attaching, and restoring
normally (`Camera Pivot/Mop/SM_Mop` and `Camera Pivot/Sponge/SM_Sponge`). The
remaining discrepancy was eye-camera culling: these local-player models had
not been registered on the dedicated VR tool layer. `RefreshEquipmentInteractions`
now registers the local mop, sponge, and crate visual roots with
`RegisterToolRenderers`. Candidate build installed with matching hash
`2A6D3F28706300BA5691D3E9A50787DE90D00F2C1E187B34B39815F39AC322D0`.

The mop and sponge renderer-layer fix was validated. Tablet mode now also
resolves `ScannerDevice.m_Scanner`, registers its renderers on the VR tool
layer, and follows it from the right controller while `TabletDevice.m_IsOpen`
and the scanner's native open state are active. Installed candidate hash:
`BC3CE9D76975D3235FD9FD98BB4E11D986E0B53B82EF904434AAAF5E69005CA1`.

Initial tablet/scanner ergonomic calibration was applied from the supplied
reference screenshots: the tablet uses a 90-degree yaw correction so its
display faces the player, and the scanner uses a 90-degree roll so its head is
horizontal with the handle vertical. Positions remain at their validated
controller offsets for this first calibration pass. Candidate hash:
`52053E7B487BBCFBB0A89DBFA9D2520F9EEE701C4D28596B8645C2B59A82571A`.

The first screenshot-based orientation pass showed the tablet's back and the
scanner rotated around the wrong axis. The tablet correction was reversed to
270 degrees yaw (front-facing), and the scanner was changed to a 90-degree
pitch. Candidate hash:
`481C8155F3C30AC05B68970B3C06F6F8149C8041C0BA4377C94B175625C65E16`.

A temporary controller calibration mode was added for ergonomic tool tuning.
Holding either thumbstick-click for one second toggles that hand's rotation
mode; thumbstick X/Y applies live yaw/pitch rotation to all attached tools on
that hand. Holding the click for one second again locks the current runtime
rotation. Each transition is logged as `[ControllerCalibration]`; the values
can be baked into the attachment constants after the user confirms the pose.
Installed build hash:
`74573BB164877002672815A10561D1BB55A52CCFB5BDA83079F3918448C32305`.

Runtime logs showed the one-second calibration holds were detected, but the
first implementation stopped processing rotation as soon as the thumbstick
click was released. Calibration now remains active after release until the
next one-second hold. Locomotion is suppressed during left-hand calibration,
smooth turn is suppressed during right-hand calibration, and live rotations
are logged every half second while an attached tool changes. Installed fix:
`34E9DC675309EABF52ACE55BDD56FA573C1A3A29A2A3CB82328200454EA53514`.

The user locked the tablet and scanner poses. Final runtime offsets from the
live calibration log were baked into `GetBakedToolRotation`: scanner
`(10.01, 175.35, 0.68)` and tablet `(31.93, 315.61, 209.20)` relative to the
validated base orientations. The game was closed and the baked build was
installed with matching hash
`FDE6EACA774FD3109171D9A01966D58F8625793818361E5A054F2346BC51CB2F`.

The bat was calibrated and locked at rotation `(75.37, 0.00, 0.00)`. Before
installation, its controller-local Y offset was lowered slightly from `-0.05`
to `-0.10` while preserving the locked rotation. The game was closed and the
build installed with matching hash
`4E966BA7076C1B0435B84F54C049985AD999033B9453A71D848AB4C518399D1B`.

Final tool calibration moved to the mop. Its rotation remains identity; the
controller-local offset is now `(0.00, 0.00, 0.55)`, placing the mop on the
laser/controller forward axis and extending it toward the laser endpoint. The
build installed with matching hash
`21D2F64518A392E7D16EC6C51A4E507EDF8F276C1D832C1900FE188128CFBF49`.

The mop offset was present in logs but native tool animation was overwriting
the mesh after the normal LateUpdate attachment pass. The eye-render callback
now reapplies attachments immediately before rendering. The bat was lowered a
second small step to Y `-0.15`. Installed build hash:
`CCBFD02AAF656F184B331101ABDB89DA74E7A082D8C7507928B4D3D2C7600EA8`.

The mop still returned to its native pose during the open transition, so its
attachment gate now follows the visible model's active state rather than the
transient `Mop.IsEnabled` flag. The bat was lowered by another `0.10` controller
local Y, to `-0.25`. Installed build hash:
`691AA06C0856D92A6521683A9F97CDDD33012080A3049B07838D06C5A647316A`.

The mop mesh child continued to be overwritten by native animation. The
attachment target is now the stable `MopInteraction` parent transform, carrying
the whole animated mop assembly while preserving the registered model layer.
The bat was lowered another `0.10`, to controller-local Y `-0.35`. Installed
build hash:
`88511DF0C31C44182B603E171B5406328B70EA0A0D357A2AFD47EC488BE7E83A`.

The bat/mop position experiment was reverted to the earlier attachment
offsets: bat `(0.00, -0.05, 0.22)` and mop `(0.00, -0.05, 0.22)` using the mop
mesh target. Calibration controls were remapped so the right thumbstick
controls position of right-hand tools (X/Y movement; hold right trigger for
depth), while the left thumbstick controls rotation of right-hand tools. Both
calibration modes suppress gameplay actions while active. Installed build:
`42CD97CB5D0725B0C273D7F5A7C6013CCCAF656600664B78679B10F96A0E3EFA`.

The first remapped bat/mop calibration run exposed duplicate processing: the
attachment routine runs during both LateUpdate and the eye-render callback.
Calibration is now limited to once per Unity frame and position offsets are
clamped to +/-2 meters per axis. The game was closed and the corrected build
installed with matching hash
`96AC196793F2393840075A1C9216439893B1F0487448793A0282785E5E7A4C0D`.

Paper Bag rendering follow-up: the visible bag is the spawned
`OnlineOrderInteraction.m_CurrentOrderPaperBag` (`OrderPaperBag`), not only
the static PaperBagContainer. Equipment refresh now registers that live bag
instance's renderers on the dedicated VR tool layer whenever it exists. Build
and install checkpoint:
`E34EBE3FE2B8EE71742BF02B996CDC971624EE23C42E60EF2358AC30DF00E9A7`.

Controller attachment pass: active held models are now parented to the tracked
controller grip transforms and restored to their original parents when no
longer active. Right hand: baseball bat, sponge, and mop. Left hand: tablet,
online-order tools/paper bag, and the current held crate/product box. Initial
hand offsets are defined in `UpdateHeldToolAttachments` for physical
validation. Build/install checkpoint:
`3A2F1880DBFDDDA434BB7C1F5179656B5FCDE8346AF5BBC43122523D0EB82FF0`.

Attachment correction: log inspection showed direct parenting moved the
OnlineOrderToolsContainer under the controller grip, breaking its canvas and
native tool assumptions. Attachments now preserve the original hierarchy and
follow controller grip poses in world space each frame; deactivation restores
the original local transform. Build/install checkpoint:
`F4BD69F4BE6CA1B9D676A2A6BE2B9A495AB80AB69AB997C2EFAB3544AD807679`.

Trash interaction follow-up: `TrashbagInteraction.CheckForInteraction` now
temporarily redirects all camera fields on the local trash interaction through
the right-controller aim ray, covering both additional garbage pickup and the
outside trash can while restoring the original camera state afterward. Build
and install completed without warnings or errors at checkpoint
`7CE9E094FE4A12DA5D51A48C8E1036FB2C9047F474D65F26FED298465AD3DA43`.
Physical validation of repeated pickup and disposal is pending.

Follow-up correction: PlayerInteraction now receives the controller ray in its
native `m_Ray` cache, and each right-trigger press refreshes the active
TrashbagInteraction target before ClickSimulate. This addresses the stale
desktop target that prevented consecutive pickup and trash-bin disposal. Build
and install checkpoint: `F43E0D870D7453478A78DD1B1D0BC6450B396DE742AB68E0777323ACDA00DBB8`.

Physical testing showed cached-ray synchronization still did not allow repeated
garbage pickup or trash-bin disposal. The trigger route was the remaining
lifecycle mismatch: while the trash bag is equipped, native gameplay expects
`TrashbagInteraction.OnUse`, not `PlayerInteraction.ClickSimulate`. The VR
binding now raycasts the bag interaction layer from the right controller,
identifies `Garbage` versus `TrashBin`, sets the corresponding native fields,
and invokes `TrashbagInteraction.OnUse(true)`. Per-press diagnostics record the
resolved target, hierarchy path, distance, layer mask, and first non-target hit.
Build/install checkpoint:
`04581FFE9FF20C4C22F5A67DEAF8C08C0F571C7B7EEB36C32647B211BC524F6B`.

Tool-wheel follow-up: eye-camera culling now includes renderer layers from the
active ToolCamera hierarchy, covering the Tablet, Mop, and Sponge models. While
the local MopInteraction is equipped, right-trigger presses now raycast its mop
interaction layer for Dirt, set the native current dirt target, and invoke
`MopInteraction.OnUse(true)`; trigger release invokes `OnUse(false)`. Build and
install checkpoint:
`BAE2BF3DF0AC039E14D2EB5B9CAA824CEB06D520D3861CA82A983857C524A918`.

Tool follow-up: the PaperBagContainer hierarchy is now included when
collecting tool renderer layers for the VR eye cameras. Mop use now retains the
selected Dirt target and calls the native `MopInteraction.CleanDirt` on trigger
release after the sweep, followed by `OnUse(false)`. Build/install checkpoint:
`15DB84868400E7014A91E31A3AB9F55E9AE138CFA2352C058CEE6B6200605CB5`.

Performance/render follow-up: the previous tool mask reused the tools' original
scene layers, which could add a broad UI/scene layer to both eye cameras and
cause hitching. Tool renderers are now moved to dedicated layer 29 and only
that layer is added to the eye cameras. Paper Bag renderers are included from
the active `PaperBagContainer` hierarchy. Build/install completed with zero
warnings at checkpoint
`BCA596E4BDA2370E26CC0CC2154072014984C58F4861A6B9657F7CC1CBCDA8CB`.

Paper Bag follow-up: `GameObject.Find` could miss the container while the tool
was inactive between selections. The renderer registration now resolves the
entire inactive-capable `Camera Pivot/OnlineOrderToolsContainer` hierarchy
directly from the local PlayerInstance transform, so Paper Bag descendants are
assigned the dedicated VR tool layer before activation. Build/install
checkpoint: `4EFAFE7E37DF535BE7E5A0EF764A97478EEA86BB8AEA62C9711631D9C7B8137D`.

Physical testing subsequently validated the complete player-operated checkout
flow in VR: product scanning, customer cash/card pickup, cash change, approval,
POS digits/decimal/delete/approve, and card-reader onboarding completion. The
onboarding fix uses the game's dedicated
`OnboardingManager.FinishStep(OnboardingManager.InteractWithCardReader)`
signal, allowing the tutorial and indicator to advance without enabling the
desktop POS zoom camera.

The next tutorial exposed two trash-bag-specific gaps. The monitor renders the
held bag through viewmodel/tool layers not present in the stereo eye camera
mask, and generic trigger release did not call the dedicated
`TrashbagInteraction.OnUse(false)` lifecycle. The VR eyes now include only the
active trash-bag model's renderer layers; trigger release calls the native
trashbag release; and the right-secondary back action can explicitly disable
an active bag and clear consumed interaction state as a recovery/cancel path.
Build and installation completed with no warnings or errors and matching
SHA-256:
`EF7969D66CFB2B66D2072EAB16737E60089DA7976FF1DDAAFF1C684444C26E4E`.
Bag visibility, repeated trash pickup/trash-can interaction, general-control
recovery, and B cancellation are pending physical validation.

Checkout approval and change pickup were added for the next physical test. In
the completed-cash checkout state, the right primary button (A) invokes the
native approval action that was previously bound to Space. While the register
is waiting for change, the right trigger raycasts the money layer, selects the
hit `MoneyPack`, and invokes the native remove-money action. The controller
reticle now also follows money-layer hits during the change state, so change
objects should be visibly targetable. The existing customer-cash handoff and
product scanning paths are unchanged.

Build completed with no warnings or errors and was installed with matching
SHA-256:
`81EE9734585EA1E254E831A2321607CA8B37B3F6C46472E90D825D03B3398A08`.
Physical validation is pending: press A only after the register requests
approval, then aim at each bill/coin and press the right trigger. Compare
frame pacing outside and during checkout to confirm the interaction changes do
not reintroduce the earlier performance regression.

Physical testing later confirmed the cash checkout workflow after two native
action corrections: drawer money must call `InteractWithMoney(true)` to add it
to the customer's change, and checkout approval must run before the ordinary
movement-enabled guard because checkout disables player movement. Giving bills
and coins with the right trigger and approving with A are now validated.

Credit-card handoff was then extended to resolve the controller-aimed
`MoneyPack` for both `CUSTOMER_HANDING_CASH` and `CUSTOMER_HANDING_CARD`.
Resolution searches all ray hits and falls back to active money packs close to
the laser, then assigns `m_CurrentMoney` before invoking the native customer
payment action. Build and installation completed without warnings or errors
with matching SHA-256:
`EC5B73D1D8769F7724CFFD8C067A27432C1DF9813AF38F7208049CBE52B3FD8B`.
Credit-card handoff is pending physical validation.

## Context-sensitive B / station exit (2026-08-02)

The right B button now mirrors Escape according to gameplay context. While the
player owns an active interaction, B exits through the game's registered native
Back action; the computer is handled through its separate native `OnCancel`
route. Outside an active interaction, the already-validated pause-menu toggle
is unchanged. An active station consumes B even if no exit delegate is
registered, preventing the pause menu from being opened over station UI.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`7FE515F7754B27143E35AE8A9AA33725AC2EEFC7F35D79836BFF2D0AB6DEB00E`.
Computer, checkout/register, scale, and normal-world pause behavior are pending
physical validation.

## VR shelf-pricing workflow (2026-08-02)

The shelf pricing workflow now has three VR-specific adaptations:

- A right-trigger press checks the controller-targeted current interactable for
  a `PriceTag` and opens the native `SettingPriceCanvas` directly when found.
- `SettingPriceCanvas.OpenMenu` enables the game's existing connected
  `NumpadSystem`, which is normally restricted to conventional gamepad mode.
  Price entry, decimal handling, confirmation, and validation therefore remain
  on the game's native path.
- Head-locked captured UI panels now use a 12-pixel white overlay cursor that is
  rendered inside the captured UI layer. Equipment screens retain the existing
  depth-independent world reticle. This prevents the pricing cursor from being
  hidden behind the panel geometry.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`E7CB76D0F79A63583A5468B671A1EBB88D906EF11E9D4AC43873E2E38DD857F8`.
Price-tag selection, keypad visibility, cursor visibility, value entry, Okay,
and B-to-exit are pending physical validation.

Pricing/checkout follow-up diagnostics showed two distinct gaps. The gamepad
numpad was present as an additional overlay canvas, but controller UI raycasts
were performed after the overlays had returned to the desktop layout. The VR
pointer now temporarily restores the exact 1920x1080 capture-camera layout for
`EventSystem.RaycastAll`, then restores the desktop canvases before dispatch.
Pointer coordinates and the captured white cursor use that same texture-space
coordinate system.

Checkout trigger events were reaching `ClickSimulate`, but product scanning was
still constructing its ray from `CheckoutInteraction.m_MainCamera`.
`CheckoutInteraction.InteractWithProduct` now temporarily receives the
right-controller pose and matching `m_Ray`; its camera is restored immediately
after the native scan attempt. Equipment-screen pointer handling is unchanged.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`7A69CBC3ED13AB09BA5FC82BE19B64374E000D1638121BC5ACDEDF7C95C5B214`.
Accurate pricing hover/click/value entry and controller-directed product
scanning are pending physical validation.

The captured overlay cursor was found to drift from the laser endpoint because
its image necessarily arrived one capture behind controller/head movement.
That path is now disabled. All UI surfaces use the same proven world-space
reticle at the current laser-plane intersection, with a 20 mm viewer-side depth
offset and depth-independent material.

Pricing keypad clicks no longer depend on the game's inactive conventional-
gamepad UI dispatcher. When the selected UI target belongs to a `NumpadKey` or
`NumpadKeyButton`, the controller invokes that key's own native configured event
directly; all non-key UI continues through the existing pointer dispatcher.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`14D04059FB2775338A4288BA0ED69EE426AE700708AB7DEBB7D648A90D6C2E56`.
Laser/reticle alignment and native keypad value changes are pending physical
validation.

Follow-up logs showed that successful keypad changes corresponded only to
presses whose target survived the controller's full down/up cycle. Pricing
controls now act on trigger-down. `NumpadKey` controls invoke the concrete
`NumpadSystem.PressNumber`, `PressPoint`, or `Backspace` method; the dialog's
non-key button explicitly calls `SettingPriceCanvas.SetPriceGamepad` and closes
the menu only if the native commit leaves it open.

Checkout diagnostics confirmed that the ray-scoped native scan method could be
reached, but access still depended on `ClickSimulate`'s conditional route.
During `Checkout.State.SCANNING`, right trigger now calls
`CheckoutInteraction.InteractWithProduct` directly. The existing Harmony scope
still supplies the right-controller camera pose and `m_Ray` for only that native
call, then restores the camera.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`59E9B10A05EB20C402A189DF5B730BAB1EE1DB00611B341DF2610C4CD7793D7B`.
Deterministic price input/commit and direct checkout scanning are pending
physical validation.

The project now references the game's generated `UnityEngine.PhysicsModule`
interop assembly so VR feedback and actions can share actual collider results.
While a checkout is in `SCANNING`, the reticle snaps to a raycast hit on
`CheckoutInteraction.m_ProductLayer`; trigger resolves the same collider's
parent `Product`, verifies it belongs to the active checkout, and invokes its
native `Scan`. This replaces the prior camera-ray inference.

The pricing dialog uses a black physical reticle for contrast against its light
keypad; other contexts remain white. Checkout only presents the reticle on a
real product collider hit, so its visibility is now also a direct scanability
indicator.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`E12A255DDA254FAE3F73737E9E8CD67DE868BDB9AEE0840CF06A2311781E3367`.
Pricing cursor visibility and collider-backed checkout scanning are pending
physical validation.

Physical testing validated collider-backed checkout scanning. The checkout
reticle snaps to products and right trigger scans them successfully.

The single-color reticle remained difficult to see over the pricing keypad.
It is now a two-layer physical reticle: a 10 mm white center over a 16 mm black
border, with a 1 mm depth separation and depth-independent materials. It remains
at the current laser intersection and should contrast against both light and
dark keypad regions. No checkout or input behavior changed in this follow-up.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`525FCED2393AC5A14B374126B2614D279B13457020C9FC3678198E16F2AF6298`.
Outlined keypad-reticle visibility is pending physical validation.

The outlined physical reticle still did not appear over the pricing keypad,
confirming that the keypad is not represented by the physical panel hit surface
rather than merely lacking contrast. Pricing now exclusively uses the captured
overlay cursor path that previously appeared on this keypad. Its controller
position is computed and applied before `CaptureGameplayUiToPanel` instead of
afterward, eliminating the prior one-frame head/controller lag. The captured
cursor also has a black UI outline around its white center. Non-pricing UI keeps
the physical reticle, and validated checkout scanning is unchanged.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`51E8B3C5181C9D0CA7377BF5C4BF5211275FCDA87F14AF11EB35901F1DC5C585`.
Current-frame pricing keypad cursor visibility/alignment is pending physical
validation.

The supplied pricing screenshot exposed the remaining cursor offset: the cursor
was assigned fixed 1920x1080 pixel coordinates while its overlay canvas was
still sized to the desktop, then the canvas was resized for the UI capture.
The cursor now uses the laser/quad intersection's normalized UV as identical
`RectTransform.anchorMin` and `anchorMax` values with zero anchored offset.
Those coordinates survive both canvas layouts unchanged and are also the basis
of the pricing `EventSystem` pointer coordinates.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`9213DBAE9F2E517C346CE4FACD1EB109F6A96345E2A64B238D58BA00ED95BB88`.
Pricing keypad cursor visibility and UV alignment are pending physical
validation; checkout scanning remains validated.

Physical testing confirmed that the pricing workflow can now set a price and
that checkout product scanning works. The next checkout gap was customer cash
handoff. Right trigger now recognizes both
`Checkout.State.CUSTOMER_HANDING_CASH` and
`Checkout.State.CUSTOMER_HANDING_CARD`, invokes the native
`CheckoutInteraction.InteractWithCustomerPayment` action, and temporarily
redirects that action's camera/ray to the right controller. During these states
the reticle also tests `CheckoutInteraction.m_MoneyLayer` so a valid payment hit
can be shown at the laser endpoint.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`8E0BB47FB9851A95F5E71F86BC77A28E8A932D0541D18CBF004083BF5B593F95`.
Customer cash/card handoff is pending physical validation.

The payment reticle was confirmed visible on the money, but the native handoff
still did not complete. The game requires its current payment object to be
populated before `InteractWithCustomerPayment`; right-trigger cash handling now
raycasts `m_MoneyLayer`, resolves the hit's parent `MoneyPack`, assigns
`CheckoutInteraction.m_CurrentMoney`, and then invokes the native handoff.

The performance regression was traced to `FindObjectOfType<SettingPriceCanvas>`
being executed every frame by the pre-capture pricing cursor and visual update.
The pre-capture path now caches that reference and refreshes it once per second;
the one-shot keypad click path remains uncached.

The managed build completed with no warnings or errors and was installed with a
matching SHA-256:
`24744CDA15891B3500E0FA9C95E65A9562E0006CFB6BD82C7E8544FDA092AE16`.
Cash handoff and restored frame rate are pending physical validation.

## New-game scene-transition crash

Two consecutive new-game/continue attempts crashed at the identical native
location: `GameAssembly.dll+0x9D3D84`, exception `0x80000003`. WinDbg resolved
both managed stacks to
`D3D11OpenXRBridgeProbe.ProcessControllerUiPointer` calling
`UnityEngine.EventSystems.ExecuteEvents.Execute`. The persistent VR bridge had
retained a main-menu hover/press target after its scene objects were destroyed,
then attempted to dispatch a pointer event through the stale IL2CPP wrapper in
the gameplay scene.

The fix records the scene handle associated with controller pointer state. On
any scene-handle or EventSystem change it now discards hover, press, path,
trigger, pointer-data, and EventSystem references without sending pointer-up or
pointer-exit events to destroyed objects. Normal pointer event cleanup within a
stable scene is unchanged. Shutdown uses the same non-dispatch reset.

Managed SHA-256:
`4F0100AD729C0C0E38C63A475B709B897E06FBE1018362160CFBDB560C7E0AAF`.
The build completed without warnings or errors and was installed with a
matching hash. New-game and menu-to-game transition validation are pending.

The scene reset allowed the new game to reach and display its first tutorial,
but clicking OK produced another `GameAssembly.dll+0x9D3D84` assertion. The new
dump again passed through `ProcessControllerUiPointer`, but resolved the active
callback as the Harmony-detoured `GridSystemInfoCanvas.Close`. The guard called
Unity `GetInstanceID()` from inside that IL2CPP callback; this was the direct
managed-to-native invocation at the fault.

The tutorial guard now identifies shown/permitted canvases by their existing
IL2CPP `Pointer` values. Comparing those values performs no Unity runtime call
inside the `Close` detour while retaining the same automatic-close block and
explicit controller-click permission behavior.

Managed SHA-256:
`195325BE4BAC30828AEE652AF807DF795D9417DEC6ADE5A7035E4B68A35EB52E`.
The build completed without warnings or errors and was installed with a
matching hash. First-tutorial OK and continued new-game validation are pending.

Physical retesting still crashed on tutorial OK. A third dump retained the
same native assertion and `ProcessControllerUiPointer -> ExecuteEvents` stack.
Resolving the JIT return address placed the failure specifically in the
pointer-click dispatch: pointer-down and pointer-up had already completed. The
remaining Harmony detour on `GridSystemInfoCanvas.Close` was therefore removed
entirely. The `set_Show(false)` guard remains, so attempted automatic dismissal
is still blocked at the state-changing setter while explicit controller clicks
can run the game's unpatched native `Close` method.

Managed SHA-256:
`30D752ED2FE0A2A5FFAF660E565831F736CE6548EE4CFC64A51ECDF04ADE9536`.
The build completed without warnings or errors and was installed with a
matching hash. Tutorial OK and automatic-dismiss behavior are pending physical
validation.

The revised build no longer crashed, confirming removal of the `Close` detour
fixed the native assertion. However, clicking OK did not dismiss the popup. The
log showed the remaining `set_Show(false)` guard had blocked an automatic close
but recorded no successful explicit transition.

The controller release path now recognizes only the actual
`GridSystemInfoCanvas.m_OkayButton`. For that button it completes pointer-up,
permits the guarded canvas pointer, and directly applies
`GridSystemInfoCanvas.Show = false`; it does not enter Unity's generic
pointer-click dispatcher that caused the native assertion. All non-tutorial UI
continues using the validated pointer-down/up/click path.

Managed SHA-256:
`D2C228C1E12A64C609B0BE0038120103DF7C2485FB2DFE5C27072495C0BF6628`.
The build completed without warnings or errors and was installed with a
matching hash. Tutorial dismissal and continued new-game stability are pending
physical validation.

## Left-grip take candidate

- Maps the unused left-controller squeeze to the game's native
  `PlayerInteraction.onTake` press/release action.
- Uses the established 0.75 press and 0.25 release thresholds so noisy analog
  grip values cannot chatter.
- Automatically releases when gameplay input becomes unavailable.
- Intended first test: hold an open box, aim at stocked product, and squeeze
  the left grip to take product back from the shelf.
- All validated stocking, aiming, trigger, movement, menu, and rendering paths
  are unchanged.

Managed SHA-256:
`BFEEB5C60DDD78C5DBB9EC4C4EE06E3BF6AB1924B6A934051F9D4F2BB266111A`.
The build completed without warnings or errors and was installed with a
matching hash. Physical take-action validation is pending.

Physical testing confirmed that left grip invokes the native take action and
removes product from a shelf while holding an open box. Left-grip take is
validated.

## Right-thumbstick-click rotate candidate

- Maps the previously unused right thumbstick click to
  `PlayerInteraction.onRotate`, including both press and release transitions.
- Intended for the game's held-object/placement rotation behavior.
- Smooth turning remains on the right stick axis; clicking it does not alter
  axis processing.
- All validated take, stocking, aiming, trigger, movement, menu, and rendering
  behavior is unchanged.

Managed SHA-256:
`3D1F1014D8CA6A8C9627461B338D34931BD61E4452D36F404F348AE06FD8E9A1`.
The build completed without warnings or errors and was installed with a
matching hash. Physical rotate-action validation is pending.

Physical testing showed that a single right-thumbstick click appeared to begin
a rotation action but did not provide usable rotation. The one-shot mapping was
replaced at the user's request with a placement-only rotation mode:

- Click the right thumbstick while placement mode is active to toggle rotation
  mode on or off.
- While enabled, right-stick horizontal movement sends discrete native
  `onRotate` steps in either direction, with a center deadzone, an initial
  repeat delay, and controlled repeats while held.
- Smooth turning is suppressed only while rotation mode is active.
- Rotation mode automatically clears when placement mode ends or gameplay input
  becomes unavailable.
- Placement confirmation and all previously validated controller mappings are
  unchanged.

Managed SHA-256:
`F15823B9CC520F2A685D5E1CDD9CADD1A1CE8DDDDE9551154F9B95FB274A2ACE`.
The build completed without warnings or errors and was installed with a
matching hash. Toggle, rotation direction, repeat rate, and smooth-turn restore
are pending physical validation.

Physical testing confirmed the toggleable placement rotation mode works well:
right-stick click enters/exits the mode, horizontal stick input rotates the
placed object, and ordinary smooth turning returns afterward. Placement
rotation is validated at managed checkpoint
`F15823B9CC520F2A685D5E1CDD9CADD1A1CE8DDDDE9551154F9B95FB274A2ACE`.

The core controller set is now covered: locomotion, smooth turn, sprint, jump,
pause, tool wheel, pointer/world interaction, open/close, stocking, taking,
drop/placement, placement rotation, and throw. The next validation target is a
complete checkout/customer transaction so any remaining context-specific
actions can be mapped from observed gaps rather than consuming controls
speculatively.
The build completed with no warnings or errors and was installed with a
matching hash. Controller-directed shelf targeting is pending physical
validation.

Physical testing confirmed the final stocking behavior:

- A quick right-trigger pull places exactly one product.
- The selected/highlighted shelf slot follows the right-controller aim.
- General interaction and subsequent box pickup remain available.

The stocking lifecycle and controller-directed shelf targeting are validated at
managed checkpoint
`7774C012918C2D1F962393962A410F61C00B41852035BFA3C5412F104D0BBD9E`.

### Computer dropdown source-canvas selection correction (2026-08-08)

Physical testing of checkpoint `D584219C0912F126E7638A2D34F75914EEF2134319085E3C4A6DEF4CC21856FD`
showed that a trigger press over a visible filter option collapsed the dropdown
without selecting anything. Runtime evidence reported 9-11 active option
toggles but no option rectangle containing the panel-projected pointer. The
direct fallback had also called `TMP_Dropdown.Hide()` on every miss, explaining
both the immediate collapse and the subsequent unusable computer pointer.

Equipment screens are render-texture copies: the visible panel hit has a
GameView-projected pointer, while TMP_Dropdown generates its option list in the
source desktop canvas. Direct option hit testing now tries the source-canvas
coordinate derived from the laser's normalized equipment-panel position as
well as the projected coordinate. The dropdown is left open on a miss. It is
hidden only after a real toggle selection, followed on trigger release by a
clean pointer-state rebuild so no destroyed list/blocker wrappers remain.

Build/install checkpoint:
`67B409FD8486D8A2CAF1DB7115E7E0FEB5E51A0C4CCAE354AD28291A1F9DA13D`.
Build completed with no warnings or errors; installed and source DLL hashes
match. Filter selection and post-collapse computer interaction await physical
validation.

Physical testing showed that both panel-projected and normalized source-canvas
coordinates still failed `RectangleContainsScreenPoint` for all nine active
generated option toggles. The list stayed expanded and could not be collapsed,
confirming its rectangles/raycaster are unusable through the render-texture
computer view. The direct dropdown path now falls back to the nearest live
generated option center, invokes that toggle's native callback, then uses the
already-guarded dropdown cleanup and pointer reset. Build/install checkpoint:
`C340815AF295F438C04CE737319B1A5D08CA5FE6D0CA53AC16B0314A816CE171`.
Build completed without warnings or errors and installed/source hashes match.

Placement controls now use the controller grips for rotation: right grip steps
clockwise and left grip steps counter-clockwise while placement mode is active.
The same grip transitions no longer invoke the normal throw/take callbacks in
that mode. Existing placement-ray patches already redirect both
`PlayerObjectHolder.PlacingRaycast` and `BoxInteraction.CheckForPlacingItem`
through the right-controller laser, so laser-directed item movement is retained.
The former right-thumbstick rotation toggle is no longer used. Build/install
checkpoint:
`C990733E461FCF6D305BCE267E1371E5610D78E989B35201F765C47B37250EBB`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing remained unchanged. The decisive log detail was
`activeToggles=9` together with no nearest option selection: the managed
`toggle.transform as RectTransform` cast returned null for every IL2CPP option
wrapper, so all spatial logic was skipped. The option transform lookup now uses
Unity's IL2CPP-safe `toggle.GetComponent<RectTransform>()`. Build/install
checkpoint:
`EAA656DE7C50742D31875F22A694F0290980C35FA9E0B0C26B007F9D1B16CC55`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing confirmed option callbacks now execute, but the nearest source
center selected the wrong visible row and normal computer clicks stopped after
selection. Logs showed a stable global displacement between the visible laser
and generated option centers (for example panel X about 498 versus option X
about 348). The mod now records the laser position and source `RectTransform`
center when the dropdown is opened, then maps every generated row relative to
that anchor. It also avoids a duplicate `Hide()` after the toggle callback and,
after selection, clears EventSystem selection before rebuilding pointer state.
Build/install checkpoint:
`C76EAFB64CA169A83D8433CA12540B7750FD2AC90F076A720C587488529F7114`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing remained unchanged. The anchored mapping log exposed an
impossible mapped option center near X=-7906, proving that source-canvas screen
coordinates are invalid after the equipment capture restores the canvas's
original camera. Dropdown rows are now transformed into the captured equipment
panel's normalized local plane, the same coordinate system as the laser hit.
Selection writes `TMP_Dropdown.value` directly (invoking the game's native
filter callback), refreshes the shown value, and calls `Hide()` exactly once;
it no longer toggles a generated option object during self-destruction.
Build/install checkpoint:
`E99E569F61BD0C2F1EF884F46AC0D1DAAE5EC98B49678F23A0B4BD8FD9BC3EC8`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing remained unchanged. Panel-local option centers were also
invalid (`nearestCenter=(-5.15,-0.02)` for a laser at `(0.32,0.73)`), proving
the generated TMP list shares neither EventSystem screen coordinates nor the
captured panel transform. Spatial clicking of that transient hierarchy is no
longer used. While one of the three computer dropdowns is expanded, right-stick
up/down now cycles its real native value one step per deflection and right
trigger confirms/closes it. Ordinary right-stick computer scrolling resumes
when no dropdown is expanded. The prior whole-pointer/EventSystem reset after
confirmation was removed so closing a filter cannot disable normal computer
controls. Build/install checkpoint:
`123F52FD7E152BA3E6F43B12B0C54EE8850CD3A887B9B2EFAB83A99B1ACC8CB4`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing confirmed right-stick dropdown navigation works, but ordinary
computer clicks still appeared unavailable after trigger confirmation. The
post-close log showed `IsExpanded=false` and no blocker in later raycasts, with
normal targets eventually reappearing, so the new build performs a narrow
four-frame cleanup of active `Market App/Blocker` and generated `Dropdown List`
objects after confirmation and clears EventSystem selection only when it still
references a dropdown/blocker. It does not reset the controller pointer. A
15-second post-dropdown trace now records subsequent trigger press handler,
direct-dispatch state, and release completion if the symptom remains.
Build/install checkpoint:
`8FA282CBA9982BFC4AC15ED0514D1CE671E00F1597F18E489FB05BFBBE9CF4C0`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing still reported unavailable computer clicks. The post-dropdown
trace showed confirmation and trigger release completing, but no
`post-close cleanup` entry existed. Root cause: `TMP_Dropdown.Hide()` retains
`IsExpanded=true` throughout its close animation, and the four-frame cleanup
counter was decremented before that check, exhausting the entire budget before
the dropdown actually closed. Cleanup frames are now preserved while any
dropdown remains expanded and begin only after `IsExpanded=false`.
Build/install checkpoint:
`BF3851BB806D4AA9F6D4F3E893F383968290050BA7BC982B05C1B3A180D7954E`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing still reported the same lock plus a post-collapse hitch. The
corrected cleanup did run and disabled one artifact, proving cleanup cannot
repair the state after TMP popup creation; the broad transform scan also
explains the hitch. Post-close traces showed every attempted press resolving to
noninteractive `Viewport` or `Wallpaper` targets. The interaction is now moved
ahead of popup creation: pressing a collapsed Market App dropdown enters a
mod-owned selector and suppresses its native pointer click, so TMP never creates
`Dropdown List` or `Blocker`. Right-stick navigation updates the real native
value and the next trigger confirms/exits without any Hide/cleanup path. Normal
computer pointer state is untouched throughout. Build/install checkpoint:
`934490FB2152DCDD0482A8BAD035A0975EBBC5B459414A16DEE76B86BB5335BB`.
Build completed without warnings or errors and installed/source hashes match.

Testing reported that filters no longer appeared to open. Logs confirmed the
popup-suppressed selector was entered and then confirmed at the unchanged value
without any right-stick navigation, so the mode worked but had insufficient
visual feedback. While selector mode is active, the dropdown's own caption now
turns yellow and displays the current choice between `<` and `>` markers. Each
right-stick step updates this visible caption; trigger confirmation restores the
normal caption/color. Build/install checkpoint:
`75B2331CBE9CBFC3B11FF61927C6A6F7DE605A4E7A90F8D5178D25BDB52AACEC`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing confirmed the popup-free filter selector works. The active
caption color was difficult to read in yellow, so selector-mode `< choice >`
text now uses black while retaining the original caption color after trigger
confirmation. Build/install checkpoint:
`6F7E9973143B2B2B252D517F05FE4D98CF2C516465BDB0184BC37B6D0A5AF3D9`.
Build completed without warnings or errors and installed/source hashes match.

The popup-free selector was validated as correct for the Market App. Its path
allowlist now also covers TMP dropdowns beneath `Management App` and
`Pricing App`, applying the same black `< choice >` caption, right-stick
one-step navigation, and trigger confirmation while suppressing their generated
popup/blocker hierarchies. Build/install checkpoint:
`109A1B987CA1D20F3323392D710DCDB5AC4E484C366111767C05A3ECC0FFB271`.
Build completed without warnings or errors and installed/source hashes match.

Longer physical sessions exposed progressive hitching and intermittent loss of
lighting/material passes after roughly eight minutes. The runtime log contained
thousands of rolling `[D3D11Frame]` lines plus interaction and computer UI
diagnostics, while equipment UI panels were repeatedly creating and releasing
RenderTextures as checkout/computer state changed. The first performance and
render-stability pass now retains inactive equipment panels, destroys them only
when their source disappears or the scene changes, reuses panel candidate
collections, resolves cached equipment interactions less often, and captures a
checkout display only while `CheckoutInteraction.Enable` is true. Auxiliary
camera captures now restore the previous active RenderTexture and pipeline-hook
guard and release their target reference in `finally`. Screen capture rates are
reduced from 8/5 Hz to 6/4 Hz. High-volume interaction/computer diagnostics are
disabled and rolling native status is logged only initially or on an error.
Build/install checkpoint:
`C4869BC71622882A08E0E37C1BC4C7741351C41094808D22FCA558E5AF892C2C`.
Build completed without warnings or errors and installed/source hashes match.

Physical testing confirmed the first performance pass eliminated hitching, but
progressive graphics flicker remained. The captured bad frames show front-face
culling failures (notably missing NPC faces) together with incorrect lighting,
while the log shows stable eye timing and no render exceptions. Eye rendering
previously toggled `GL.invertCulling` relative to ambient state. Auxiliary URP
camera renders can transiently alter that state, causing an eye to occasionally
use the opposite winding. Both smooth gameplay and legacy menu eye paths now
set inverted winding explicitly for each eye and restore standard winding in
`finally`. Per-input controller transition logging was also removed now that
bindings are established. Build/install checkpoint:
`AB8972001BBF59652C0C66F67163C618EF5F5C4EFD27B680643A32B928EE3B67`.
Build completed without warnings or errors and installed/source hashes match.
## Right-trigger furniture hold candidate (2026-09-14)

- Right-trigger presses aimed at the local `FurnitureInteraction` are now
  deferred briefly so a short press still follows `PlayerInteraction.ClickSimulate`.
- Holding the right trigger for 0.35 seconds invokes the native
  `FurnitureInteraction.OnUse(true)` path, which is the game's furniture
  placement/held-left-click behavior; release invokes `OnUse(false)`.
- Non-furniture targets retain the existing immediate right-trigger routes.

Managed build SHA-256:
`9EC808128925B98DCCDC274287F1A190AD4C3512EEB4B807C99514A8D6EC0BA6`.
Build completed with zero warnings and zero errors. The managed DLL was
installed to the game's `BepInEx/plugins/SupermarketSimulatorVR` directory;
physical furniture-placement validation is pending.

Follow-up correction: releasing the initiating hold no longer calls
`FurnitureInteraction.OnUse(false)`, so it leaves furniture in placement mode.
The next right-trigger press invokes the existing `ClickSimulate` confirmation
route used by other placement interactions. Updated managed SHA-256:
`3D3FA07E98C9D706BB0B9B1D3AB96E78D798961A7ACCDDF1C0846FAB66E1D8B6`.

Furniture-target detection correction: the native coordinator can replace its
`CurrentInteractable` wrapper during the same frame, so pointer equality was
causing valid furniture targets to fall through to station use. Detection now
uses the authoritative local `FurnitureInteraction.Enable` and
`CurrentFurniture` state. Updated managed SHA-256:
`1A165112620B4517047B9FBEF8C302E6CB033F35F2B3ECBB1F946112349FC6F7`.

Physical testing rejected both `FurnitureInteraction` candidates. Targeted
runtime diagnostics proved why: the fridge ray target is a `Display` and the
checkout ray target is a `Checkout`; neither has a `Furniture` component and
the local `FurnitureInteraction` remains disabled. Both objects implement
`IInteractable.HoldingInteract()` and advertise their native hold interaction.
The replacement candidate gates the trigger delay to the movable-equipment
`InteractactableType` values and invokes `PlayerInteraction.HoldClickSimulate()`
after 0.35 seconds. Short presses invoke the original click path on release;
all non-equipment targets retain immediate click behavior. Managed SHA-256:
`F69919CF37ABD0AB0D00999A97AD174CEEFCC69C49147D69027396C77C7C5E9A`.

Physical testing confirmed held right trigger enters equipment placement mode.
The shared equipment mover is `PlayerInstance.FurniturePlacer`, separate from
the already-patched `PlayerObjectHolder` and `BoxInteraction` placement paths.
`FurniturePlacer.PlacingRaycast()` now temporarily receives the right-controller
aim pose and live ray, then restores its camera immediately afterward. Shared
placement-state detection now includes `FurniturePlacer.PlacingMode`, so the
validated grip rotation callbacks apply to equipment as well as boxes and held
objects. Managed SHA-256:
`5A96C17FBED196E68F6A3216D6846D6F6ADD38D85C79C6006F8D0BD8FC43678F`.

Physical testing then confirmed the complete equipment-placement path: the
right-controller laser moves furniture/equipment, the left and right grips
rotate it in opposite directions, and right trigger confirms placement. The
user accepted this behavior as working.

## Git baseline and concise handoff (2026-09-14)

The previously uncommitted working project was placed under a clean Git
baseline. Generated builds, local binary checkpoints, copied game assemblies,
RenderDoc captures, and IDE output are ignored. Commit `918ebb8` on `master`
contains the physically accepted implementation, and active work moved to the
`development` branch. There is no configured remote.

`Notes/CurrentStatus.md` is now the authoritative concise handoff. It records
the verified installed hashes, current controls, working systems, deferred
issues, architecture, build/deployment steps, and safe branch workflow. This
file remains the full chronological diagnostic and regression history.

## Runtime-neutral OpenXR / VDXR handoff (2026-09-14)

Source review confirmed that the mod is OpenXR but the persistent native
session currently prefers SteamVR whenever its manifest is installed, setting
the process-local `XR_RUNTIME_JSON` before loading SteamVR's OpenXR loader. The
July 30 VDXR attempt failed at `status=loader-unavailable` before
`xrCreateInstance`, so it did not establish a VDXR incompatibility.

The installed VDXR directory contains its runtime manifest and implementation
DLL but no application-facing `openxr_loader.dll`. A runtime-neutral migration
must therefore provide or link a Khronos OpenXR loader as well as removing the
SteamVR preference. The detailed evidence, implementation constraints, staged
physical validation checklist, and rollback hashes are recorded in
`Notes/VDXRMigrationPlan.md`. No runtime code or installed binary was changed
during this documentation step.

## Runtime-neutral loader and VDXR instance candidate (2026-09-14)

The first migration candidate is isolated on `codex/vdxr-migration`; managed
rendering, input, UI, transforms, and gameplay code are unchanged.

Root-cause correction:

- Vendored the official Khronos x64 Windows desktop `openxr_loader.dll` from
  OpenXR SDK release 1.1.63 and made the native build copy it to `Builds`.
- The native bridge resolves that loader from its own DLL directory. It no
  longer searches the process path, active runtime directory, or SteamVR tree.
- Removed `FindSteamVrRuntime` and the automatic process-local SteamVR
  `XR_RUNTIME_JSON` assignment.
- Normal startup now leaves runtime selection to Windows `ActiveRuntime`.
  A pre-existing, explicit `XR_RUNTIME_JSON` remains supported and is logged.
- Added startup evidence for required extensions, actual runtime name/version,
  Unity/runtime adapter LUIDs and feature levels, available/selected swapchain
  formats, while retaining existing controller-binding and session-state logs.

The x64 Release build completed with zero warnings and zero errors. Hashes:

```text
SupermarketSimulatorVR.OpenXR.dll
E56FF645904B590B5B2A6D79E1A4B2B032C67AAC4DA5EE68C49CDFACBBA0794D

openxr_loader.dll
66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF
```

Two isolated loader probes were run without changing the system runtime. An
invalid explicit manifest produced the expected loader diagnostic and proved
the adjacent loader path was used. An explicit VDXR manifest then reported:

```text
requestedRuntime=C:\Program Files\Virtual Desktop Streamer\OpenXR\virtualdesktop-openxr.json
loader=C:\Projects\SupermarketSimulatorVR\Builds\openxr_loader.dll
requiredExtension[XR_KHR_D3D11_enable]=available
xrCreateInstance=0
runtimeName=VirtualDesktopXR
runtimeVersion=1.0.10
xrGetSystem(HMD)=-35
status=hmd-unavailable
```

This proves the former VDXR loader-discovery failure is fixed and that VDXR can
negotiate an instance for this application. The headset was not connected, so
the HMD system, D3D11 requirements, persistent session, swapchains, rendering,
controllers, gameplay regressions, and performance still require the staged
physical validation in `VDXRMigrationPlan.md`.

Before deployment, the last headset-verified managed and native DLLs were
copied to:

```text
C:\Projects\SupermarketSimulatorVR\Builds\Checkpoints\VDXRMigrationPreDeploy-20260914
```

Their hashes match the documented rollback baseline. With the game process
closed, the candidate native bridge and `openxr_loader.dll` were deployed to
the game plugin directory. The installed hashes match `Builds`; the verified
managed DLL was left unchanged. A post-deployment process-scoped VDXR probe
again created a `VirtualDesktopXR 1.0.10` instance and confirmed that the loader
path was the deployed plugin directory, not SteamVR or the VDXR runtime folder.

## Accepted physical VDXR migration (2026-09-14)

The user physically tested the deployed runtime-neutral candidate and reported
that it worked. The captured BepInEx log independently confirms:

```text
systemActiveRuntime=C:\Program Files\Virtual Desktop Streamer\OpenXR\virtualdesktop-openxr.json
runtimeOverride=<not set>
runtimeName=VirtualDesktopXR
runtimeVersion=1.0.10
xrGetSystem(HMD)=0
runtimeAdapterLuid=00000000:0000F55C
adapterLuidMatches=true
featureLevelSufficient=true
xrCreateSession=0
xrSuggestBindings(/interaction_profiles/oculus/touch_controller)=0
controllerActions=ready-read-only
xrCreateSwapchain[0]=0
xrCreateSwapchain[1]=0
sessionState=FOCUSED
firstFrame=success
firstProjection=success
predictedDisplayPeriodNs=11111111
```

The loader path was the adjacent deployed `openxr_loader.dll`. Controller
tracking became active, the game entered `Main Scene`, pause input was observed,
and sustained later stereo samples were approximately 84-90 Hz. The log had no
OpenXR loader, extension, adapter, session, event, or frame errors.

This evidence closes the original VDXR loader-discovery regression and accepts
the runtime-neutral migration milestone. SteamVR retains its earlier physical
baseline, while other OpenXR runtimes remain supported by selection design but
not individually physically validated.

## Desktop-resolution-independent VR UI candidate (2026-09-15)

Source tracing found that headset world resolution was already independent of
the game window: both Unity eye textures and native OpenXR swapchains are fixed
at `2212x2352` per eye. The main-menu/gameplay UI panel likewise uses a fixed
`1920x1080` capture texture. The remaining live dependency was controller UI
targeting for inline overlays such as the pause menu: normalized laser
coordinates were converted through `Screen.width` and `Screen.height`, then
raycast against canvases in their desktop coordinate space.

The first isolated candidate maps all non-equipment controller UI coordinates
to the existing fixed `1920x1080` VR surface. Before `EventSystem.RaycastAll`,
overlay canvases are temporarily bound to the fixed capture camera even when an
inline menu rather than the world panel is visible; their original render mode,
camera, and plane distance are restored immediately afterward. Stereo eye
textures, native submission, menu render timing, world-space equipment panels,
and desktop presentation are unchanged. Obsolete, unreferenced desktop-aspect
fitting helpers were removed so no live `Screen.width`/`Screen.height`
dependency remains in the mod source.

The Release managed build completed with zero warnings and zero errors.
Candidate SHA-256:
`B130BF0059C9668D4E61E1EC48B46A19B0B400504397AE202A31C86EE8BE6ABA`.
The previously verified managed DLL was preserved under
`Builds/Checkpoints/VrUiResolutionPreDeploy-20260915`, then only the managed
candidate was deployed. Its installed hash matches `Builds`; the native bridge
and OpenXR loader were not replaced.

Physical testing confirmed the candidate works: changing the game's desktop
resolution no longer changes the headset UI presentation or controller pointer
behavior. The user accepted the result. This closes the desktop-resolution
coupling without changing stereo rendering, native OpenXR submission, or
world-space equipment capture.

Later regression testing invalidated the controller-pointer portion of that
acceptance. The pause menu still opened and rendered normally, but its laser
could no longer click any controls. The runtime log showed normal menu render
transitions, stable approximately 89-90 Hz stereo timing, and no exceptions,
isolating the failure to the new pause-menu raycast path. Unlike the validated
implementation, it rebound inline pause overlays to the gameplay capture camera
and raycast them in that texture's coordinates. The installed managed DLL was
immediately restored to the last fully verified `5A96C...` baseline. A corrected
candidate must retain the original screen-overlay raycast path for inline menus;
desktop pixel coordinates in that path scale the EventSystem input but do not
control the headset render target or visual layout.

## Higher-resolution VR UI capture candidate (2026-09-15)

The user reported that the pause menu is already readable and identified the
HUD as the primary clarity issue. The first resolution experiment applies the
original complete recommendation: the shared Main Menu/gameplay overlay
capture increases from `1920x1080` to `2560x1440`, the computer panel from
`1024x1024` to `2048x2048`, and other captured equipment panels from
`512x512` to `1024x1024`. Physical panel sizes and layouts remain unchanged.
The pause-menu inline path, `2212x2352` eye textures and OpenXR swapchains,
capture rates, rendering paths, and native DLL are unchanged.

The Release managed build completed with zero warnings and zero errors.
Candidate SHA-256:
`130311A630C16D31A4B2AE20FB1040BAAA45B3A80880C0F15681317A66E9B271`.
The accepted resolution-independent managed DLL was preserved under
`Builds/Checkpoints/HigherResolutionUiPreDeploy-20260915`, then only this
managed candidate was deployed. The installed hash matches `Builds`; the
native bridge and OpenXR loader were not replaced. Physical clarity and
performance validation are pending.

Physical testing found that the computer and checkout displays looked perfect
and sustained gameplay timing remained approximately 89-90 Hz. The HUD showed
no noticeable clarity improvement. Pause-menu rendering remained correct, but
its controller laser could no longer click controls; this was traced to the
earlier virtual-raycast change described above rather than the resolution of the
inline pause renderer. The higher-resolution DLL was removed and the verified
managed baseline restored before preparing a corrected candidate.

The corrected candidate restores the HUD/Main Menu capture to its verified
`1920x1080` resolution because the 1440p capture produced no visible benefit.
It retains the well-presented `2048x2048` computer and `1024x1024` equipment
captures, and restores the exact previously validated desktop-overlay coordinate
and raycast path whenever the fixed HUD/Main Menu panel is not active. This
avoids carrying an unhelpful every-frame HUD cost and isolates the retained
resolution changes from pause-menu interaction.

The corrected Release managed build completed with zero warnings and zero
errors. Candidate SHA-256:
`4C2759B8752F4462FFCF1C1D02663D0FA043DC7A44E92BDF835D970B6B8DF83B`.
The restored verified DLL was preserved again under
`Builds/Checkpoints/CorrectedHigherResolutionUiPreDeploy-20260915`, then only
the corrected managed candidate was deployed. The installed hash matches
`Builds`; native binaries remain unchanged. Pause-menu laser interaction is the
required first physical validation before broader testing resumes.

Physical testing confirmed the corrected candidate restores pause-menu laser
clicks. This validates the separation: inline pause overlays retain their
original screen-coordinate EventSystem path, while fixed-resolution HUD/Main
Menu panels use capture-texture coordinates. The retained `2048x2048` computer
and `1024x1024` equipment captures remain visually correct. The user accepted
the pause interaction correction.

## Controller-driven VR settings menu candidate (2026-09-15)

The first VR menu scaffold is implemented as a fixed-dimension world-space
Canvas rendered directly by the existing stereo eye cameras on the VR-only UI
panel layer. It is therefore independent of the desktop window resolution and
does not modify the validated fixed HUD/Main Menu capture or inline pause-menu
raycast paths.

- The title is `SUPERMARKET SIMULATOR VR` with a blue-and-white visual theme.
- Picture, Controls, and UI categories appear across the top. Left and right
  grips cycle categories.
- The left stick moves the whole-row highlight through evenly spaced options.
- The right stick adjusts sliders, radio groups, anti-aliasing choices, and the
  five individually rendered resolution-preset buttons.
- A activates checkboxes and Reset actions. Checkbox support is present for
  later settings even though the initial requested categories contain none.
- Holding L3+R3 for 0.70 seconds opens or closes the menu. The existing end-day
  chord is preserved as a short L3+R3 press and now fires on release, preventing
  a menu-opening hold from ending the day first.
- All displayed setting values are intentionally presentation-only until each
  behavior is implemented and physically validated separately.

The previous verified managed DLL was preserved at
`Builds/Checkpoints/VrMenuPreDeploy-20260915`. The Release build completed with
zero warnings and zero errors. Candidate and installed managed SHA-256:
`6AECF403D836E15988C34EDA0DB9331A8626CA08ACE7F81C6A2ADBF9FFA50DF8`.
The installed native OpenXR bridge and Khronos loader remain unchanged at their
verified hashes. Headset layout, visibility, input, and regression validation
are pending.

Physical testing rejected the direct world-space Canvas presentation: the menu
appeared on the monitor but not in either headset eye. The log confirmed clean
menu open/close transitions and discovered the active `SSVR Settings Menu`
world-space Canvas on layer 30 with no exception. This matches the earlier
proven nested-URP limitation: live world-space Canvas geometry is not submitted
by the manually scheduled `RenderSingleCamera` eye path.

The corrected presentation reuses the validated gameplay-UI architecture. The
menu Canvas is captured only when its state changes into a dedicated fixed
`2880x1600` texture, independent of desktop resolution. An ordinary quad on
the existing eye-only layer 30 displays that texture 1.65 m in front of the
opening HMD pose, using the validated depth-always UI material behavior. The
source Canvas is bound only to its disabled capture camera on reserved layer
28, so it should no longer appear through the desktop camera. Stereo render
scheduling, the existing HUD/Main Menu capture, pause-menu rendering, native
OpenXR submission, and all setting behavior remain unchanged. Corrected
headset visibility and monitor exclusion require physical validation.

Physical testing confirmed the corrected fixed-texture/VR-quad menu appears in
the headset as intended. This accepts the menu presentation path as the base
for implementing individual settings.

### Restart-applied VR resolution candidate

The first functional menu setting controls the actual per-eye Unity render
textures and the matching native OpenXR swapchain dimensions together:

- Resolution Scale supports 50–150% in 5% increments relative to the verified
  `2212x2352` per-eye baseline.
- Low, Medium, High, Ultra, and Max buttons select 65%, 80%, 100%, 120%, and
  140%, corresponding to the resolutions already displayed by the menu.
- The selected scale is persisted in the BepInEx configuration under
  `Picture/ResolutionScalePercent`.
- The active resolution remains visible separately. A changed selection is
  marked `RESTART REQUIRED` until the next launch.
- On startup, the managed bridge creates both Unity eye textures at the saved
  dimensions. The unchanged native bridge reads those textures and creates its
  single-sample OpenXR swapchains at the same dimensions, preserving the
  validated one-to-one D3D11 copy path.

Live OpenXR session teardown/recreation is deliberately excluded from this
candidate. Resolution changes apply on the next game launch, isolating render
size from the verified session, frame, controller, and UI lifecycles. Physical
validation must confirm the active-resolution label, headset image, frame
rate, UI, and successful native swapchain creation after a changed scale.

Physical testing confirmed the resolution setting works. The follow-up runtime
log independently confirms a persisted 150% scale produced `3318x3528` Unity
eye textures and two matching `3318x3528` OpenXR swapchains, both created
successfully. First stereo rendering and sustained gameplay eye submission
continued without frame/session/swapchain errors. The user also confirmed the
higher-resolution image works in the headset. This accepts the restart-applied
resolution architecture.

### VR anti-aliasing candidate

The Anti-Aliasing menu choice is now persisted and applied on the next launch.
It defaults to `Off`, preserving the accepted rendering baseline until the user
selects a mode.

- FXAA and SMAA configure each custom stereo eye camera's
  `UniversalAdditionalCameraData`, enable its post-processing path, and select
  the corresponding URP anti-aliasing mode. SMAA uses High quality.
- MSAA 2x/4x create multisampled Unity eye render textures with the requested
  sample count (or the highest sample count Unity reports as supported).
- The native OpenXR bridge deliberately remains unchanged and continues to
  receive single-sample D3D11 textures. For MSAA, each completed eye is
  explicitly resolved into a matching single-sample submission texture before
  the existing Unity-frame notification and OpenXR plugin event.
- OpenXR submission is suppressed if an MSAA resolve fails, preventing stale or
  incompatible eye textures from being presented silently.
- The active mode and MSAA/resolve configuration are logged. The menu marks a
  changed mode `RESTART REQUIRED` until that exact mode is active.

Validation must proceed one mode at a time, beginning with FXAA at a known
resolution. Confirm image orientation, both eyes, UI, lighting/materials,
frame pacing, and actual edge treatment before testing SMAA. Test MSAA only
after both post-process modes, preferably at the verified 100% resolution
first because its render-target memory and fill cost are substantially higher.

The first FXAA physical check was visually inconclusive: the user could not
tell whether it changed the headset image. Configuration and runtime evidence
confirm `AntiAliasing=FXAA`, active mode `FXAA`, single-sample direct
submission, successful `3318x3528` swapchains, and no render error. Because the
test was performed at 150% resolution, compositor downsampling already reduces
visible edge aliasing and can mask FXAA's comparatively subtle effect.

The diagnostic follow-up makes Off, FXAA, and SMAA switch live whenever the
active eye targets are single-sample. It also logs the eye camera's actual URP
anti-aliasing enum, post-processing flag, `allowMSAA`, and render-texture sample
count after each mode transition. This permits a same-pose, same-scene A/B
comparison without a restart. MSAA remains restart-only because changing it
requires different render-target resources and the explicit resolve path.

### Accepted VR settings-menu milestone (2026-09-15)

The remainder of the Picture, Controls, and UI menu was implemented one setting
at a time, deployed behind a preserved binary checkpoint, and physically tested
in the headset after each change. The user accepted every behavior listed below.

#### Picture

- Per-eye resolution scale now supports 50-200% in 5% steps. Presets are Low
  65%, Medium 80%, High 100%, Ultra 150%, and Max 200%. Unity render textures
  and native OpenXR swapchains use the same saved dimensions on the next launch.
- FXAA was confirmed to change the image but did not remove the distant-edge
  shimmer by itself. The experimental MSAA path produced a black screen and
  then a white screen on restart, so MSAA was removed from the selectable menu
  instead of leaving a known unsafe option. The accepted choices are Off, FXAA,
  SMAA, and TAA.
- TAA is the strongest available temporal treatment for shimmer, but it blurred
  UI when the panel was rendered through the eye camera's post-processing. The
  accepted renderer excludes the captured game UI and settings-menu quads from
  the world TAA pass and composites them afterward. The world retains TAA while
  UI remains sharp. Inline menu frames use a narrowly scoped non-TAA render and
  reset temporal history when normal world rendering resumes.
- UI capture resolution is independently selectable from 50-200% and is
  recreated on the next launch. It does not follow the desktop game resolution.
- World Scale is live and persisted from 50-150%. It scales tracked head and
  controller translation around the same head center without changing
  orientations or projection fields of view.
- Brightness is live and persisted from 50-150%. The final implementation is a
  native D3D11 full-eye-image scale immediately before OpenXR submission, which
  leaves the desktop image unchanged. Earlier managed-camera exposure attempts
  did not affect the submitted headset image and were not retained.
- Stereo Separation is live and persisted from 0-200%. Native view positions
  are moved symmetrically around the runtime-provided head center; orientations
  and fields of view are unchanged.

#### Controls

- Turning switches live between Smooth and Snap. Snap turning is edge-triggered
  and rearms only after the stick returns toward center.
- Snap Angle supports 15, 30, 45, and 90 degrees, with 45 degrees as default.
- Movement switches live between Smooth and Teleport. In Teleport mode, holding
  the left stick forward enters aiming, the dominant-hand laser extends to the
  ground, and releasing the stick commits a valid target. The target evaluator
  uses the game's authoritative ground-layer mask, slope limit, and local
  CharacterController clearance. Invalid targets are shown in red and never
  move the player; valid targets are blue. Failed player moves restore the
  previous transform.
- Dominant Hand switches the only visible/selectable laser and gameplay
  interaction trigger between Left and Right. Right is the default. The old
  decorative blue left-hand laser was removed; UI pointing, world interaction,
  equipment placement, teleport aiming, and reticle ownership share the selected
  hand. The nondominant trigger retains the held-object open/close action.

#### UI

- UI Resolution Scale supports 50-200% and applies on the next launch.
- UI Size supports 50-150% in 5% steps and applies live. It uniformly scales the
  captured UI quad while preserving its aspect ratio, capture resolution,
  distance, and transform-based laser mapping.
- Horizontal and Vertical Position each support -100 to +100 cm in 5 cm steps.
  Offsets are live, persisted, and expressed in headset-relative axes.
- UI Distance supports 0.75-4.00 m in 0.05 m steps. The normal 3 m equipment and
  world-interaction reach remains unchanged; only the captured game-UI plane has
  a longer hit allowance so it remains selectable throughout its full range.
- Picture, Controls, and UI Reset actions explicitly reset only their respective
  persisted settings. Live settings update immediately. Eye resolution and UI
  capture resolution correctly retain `RESTART REQUIRED` until their active
  resources match the reset value.

The accepted menu retains its fixed `2880x1600` capture surface, blue-and-white
theme, evenly spaced whole-row selection highlight, grip category navigation,
left-stick row navigation, right-stick value adjustment, A activation, and
L3+R3 hold gesture. A short L3+R3 chord still requests end-day on release.

Final Release builds completed with zero warnings and zero errors. The deployed
binaries match `Builds`:

```text
SupermarketSimulatorVR.dll
558BD74E37AE0B34E10B7199192E2EC1C288D1F66C525F87AC3C46AAF43BA245

SupermarketSimulatorVR.OpenXR.dll
122E3543253A001924F6DC89B785A6285D97C7BA978BDF15BDE7C0E64AEDE84C

openxr_loader.dll
66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF
```

Validated rollback checkpoints for each incremental menu setting are retained
under `Builds/Checkpoints` and intentionally excluded from Git.

## Accepted miscellaneous fixes milestone (2026-09-18)

All changes below were implemented incrementally from preserved checkpoints and
physically accepted in the headset before this milestone was closed.

### Held stock, crates, racks, and tools

- Held stock boxes now use the authoritative local-player binding instead of
  waiting for an equipment interaction component to populate its player field.
  This fixes left-controller attachment on the first day, before a day-cycle
  lifecycle has run.
- Crate pickup temporarily presents the dominant-controller ray through the
  game's native interaction path. Left grip therefore selects the aimed product
  rather than an unrelated top-shelf product. The existing native stolen-item
  pickup path was confirmed to work and required no special-case replacement.
- Storage-rack placement now resolves the rack slot intersected by the
  controller ray before native placement consumes the cached slot. Closed boxes
  and open boxes consequently place on the same aimed shelf, and full middle
  shelves no longer block valid lower targets.
- The mop uses a baked, controller-local offset applied independently of the
  visual grip mesh scale. A renderer/ground-layer contact correction prevents
  the mop head from visibly entering valid floor geometry while retaining the
  full downward reach. Cleaning is routed through the native held-use lifecycle
  so dirt requires repeated scrubs instead of one instantaneous call.

### Tablet, scanner, ordering, and wholesale controls

- Tablet input uses dominant trigger for native cart add, nondominant trigger
  for native cart remove, and X for native purchase. Selection follows the
  dominant laser.
- The tablet's native cart UI is captured onto a VR-only panel attached to the
  moving tablet, so quantities, item names, totals, and order state remain
  visible in the headset.
- The scanner's native display is similarly captured onto a device-following
  panel. This is intentionally a VR copy: the original world-space Canvas is
  visible to the desktop camera but is not submitted by the manually rendered
  stereo cameras. The copy is active only while the scanner is present/open.
- Holding left grip while pressing dominant trigger invokes the scanner's
  native multiple-item mode for x5 add. Holding left grip with nondominant
  trigger performs five bounded native removals because the game exposes no
  equivalent x5 removal API. Both directions were headset-verified.
- Right-stick click mirrors the game's wholesale-offer action when an offer is
  pending. Chord ownership still reserves L3+R3 for the VR menu/end-day action.

### Menus, computer, and VR keyboard

- Computer right-stick scrolling was increased to the accepted rate.
- Main menu, end-of-day, and Settings now include the captured laser reticle.
  Settings opens directly from Pause in the headset rather than remaining
  behind it, retains normal scale, and its dropdowns use the working popup-free
  controller selector.
- The pause-menu offset was traced to two different layouts: event raycasts used
  the desktop 2560x1440 CanvasScaler result (1920x1080 reference, scale 1.3333),
  while each eye re-laid the Canvas into a portrait 3871x4116 target. The final
  renderer captures Pause at the same fixed 16:9 layout used for raycasting and
  the white reticle, eliminating the scale-dependent offset without changing
  native button transforms.
- A code-generated VR keyboard opens for the computer's native TMP text fields.
  It is compact, positioned low in view, draggable by the dominant laser, types
  into the live field immediately, and uses a single stable capture/pointer path
  to avoid the prior left-eye highlight blink. No keyboard image/font asset is
  loaded from disk.

### Settings additions

- Smooth Turn Sensitivity is a persisted live slider placed directly below the
  Smooth/Snap turn selector.
- Height Adjustment is a persisted live -75 to +75 cm slider placed directly
  below Dominant Hand. It offsets the tracked eyes and both tracked controllers
  together; the player's gameplay collider remains unchanged.

### Reverted foliage experiment

Tree leaves and hedges were proven to use `Shader Graphs/Quadmesh-to-Billboards`,
which reads the camera position and causes a limited apparent shift with head
movement. Replacing it with fixed URP/Lit geometry removed the movement but also
removed the shader's billboard expansion and made vegetation very sparse. The
experiment was immediately reverted to the last verified foliage baseline at
the user's request. The original dense foliage and its minor movement remain.

### Release cleanup and packaging

- Removed the scene/camera scanner, graphics inventory component, unused native
  report wrapper, interaction lifecycle diagnostic Harmony patches, disabled
  computer/dropdown trace path, rack-ray dumps, equipment-mirror experiments,
  and managed render-timing telemetry.
- Concise operational startup/state/error logging remains. No development-only
  diagnostic component or patch is compiled into the managed DLL.
- The tablet/scanner panels, settings additions, and keyboard are generated in
  managed code and are therefore contained in `SupermarketSimulatorVR.dll`.
  No new external asset needs to accompany it. The existing native OpenXR bridge
  and Khronos loader remain separate native DLLs by design and were unchanged.
- Final managed SHA-256:
  `29EA03672FE312CC6FD9E7E598D6ACBE4E061914B82C4E4E5801773F5C6E5FAC`.

## Prerelease safe performance pass (2026-09-23)

The starting installed managed baseline was the accepted diagnostics-cleanup
build, SHA-256
`F04601774DB70B38367901280DD86486A5E18E7C9209966EE03FD5A335B1798C`.
Eight controlled candidates were built, installed, and physically checked in
sequence. Each Release build completed with zero warnings and errors, and each
built/staged/installed hash matched:

1. Reused eye-pose arrays, controller UI raycast results, and the hover-path
   scratch list: `B7540BFB5D96E4B0FDE5A6EBB6359D4466CC1AEBFD88084B1C3EFAC8D931556E`.
2. Cached stable local-player tool roots per binding and the bat mesh filter per
   bat instance, with one-second retries for incomplete initialization:
   `E43F0BDAE03EEBD66CC7A118A4A66679E8AF7FB8782B44F866ABC6C50F05C48B`.
3. Cached the mod-created eye-camera URP components and the active main-camera
   URP component, refreshing the latter when `Camera.main` changes:
   `19B54DCA581E09C2172EB759D5B2DE27A1479B45001814CD5AEBE7B25C7244BD`.
4. Cached stable scanner/tablet/notebook panel metadata and physical screen
   rectangles, with one-second missing-child retries:
   `44E38A8BE03F73C046A5480841BB739EEAC8958213005DEC9A3178D67D300A28`.
5. Replaced per-frame panel-sort and desktop-search predicates with one cached
   comparison delegate and a direct loop:
   `CD05088B60C0D4E93295656F8CFC29D9F5BA0187AB13C1F1FC25550027A16C70`.
6. Classified world-space canvases during the existing one-second discovery
   instead of rebuilding hierarchy paths and walking notebook parents every
   frame: `463BED4DC3F9C216E6C5B26A703B3FBF1C2C8E74228533017DB82BF2B20042AF`.
7. Reused the overlay/world-space discovery scratch lists and reused result
   arrays whenever their counts remained stable:
   `3601717108467FBD4F6B11BB9AAE44EF80EC3234AF3226244AF941ACFA786AE9`.
8. Reused only the per-panel layer, camera, and plane-distance restoration
   arrays while continuing to obtain fresh transform and canvas hierarchy
   arrays from Unity on every capture:
   `2EA2199EDC38F76AF6C4B20693A620169C913E4E08D34FFD9705306352EF45FD`.

The user accepted every candidate. Validation covered menu interaction,
main-menu return and save reload, stereo presentation, AA changes, all held
tools, physical bat and sponge behavior, online-order page selection, computer,
checkout, scale, tablet, scanner, and both landmark panels. The final log has
no managed exception or equipment capture failure and records the expected
dynamic canvas counts and panel creation after a main-menu reload. The
seven-change safe pass is archived at
`Builds/Checkpoints/PrereleasePerformanceSafePassAccepted-20260923`; the final
accepted DLL, source patch, config, native files, and clean test log are at
`Builds/Checkpoints/PrereleasePerformanceCaptureArraysCandidate-20260923`.

These changes statically remove avoidable searches and allocations, but no
controlled CPU/GPU frame-time comparison was collected. Do not claim a measured
FPS improvement. Caching Unity's live per-capture descendant-transform and
child-canvas results remains deferred. The September 19 attempt combined that
area with cached layer objects, skipped writes, and restoration changes and
coincided with black checkout and scale screens; its root cause was not proven.
The accepted eighth candidate retains fresh Unity hierarchy results and does
not skip writes.
