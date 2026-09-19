# Physical tool interaction plan

Started September 18, 2026 on `codex/gestures` from `development` commit
`ea3733e`. The verified binaries are preserved in
`Builds/Checkpoints/GesturesPreProbe-20260918`.

## Established behavior

- The bat, sponge, and mop meshes already follow the right controller. Their
  transforms are reapplied immediately before stereo rendering because game
  animations can overwrite them.
- The mop already has an accepted floor contact constraint. Preserve it. No
  floor collision probe or replacement is needed.
- The game exposes `ShoplifterInteraction` for the bat,
  `GlassInteraction`/`Dust` for window cleaning, and `MopInteraction`/`Dirt`
  for floor cleaning. The current VR mop use is trigger driven.
- Window contact can be evaluated against the window surface whether it is
  clean or dirty. Mop floor contact is already established. Dirt and dust are
  only needed when validating cleaning progress.
- Offline inspection of the installed `level3` scene confirms the held bat and
  sponge mesh objects have no Collider component. The bat mesh is about 0.956 m
  long along its local Y axis. The sponge mesh is about 0.247 x 0.073 x 0.125 m.
  The mop head mesh is about 0.617 x 0.040 x 0.186 m. A store section's
  `Variants` object has a BoxCollider even when its window grime is absent;
  `DustForGlass` has a separate collider. The store-section collider may include
  wall as well as glass, so the exact clean glass surface still needs to be
  distinguished from the surrounding frame. Grime is not required for the
  collision investigation.

## Work sequence

1. Inspect the game's tool meshes, clean window surfaces, NPC colliders, and
   native interaction paths from local assets and reference assemblies. Use
   passive runtime logging only for details that cannot be recovered offline;
   it must not require a dirty window or a dirt spot to measure collision.
2. Make the bat's visible striking section contact NPCs during a real swing.
   Route eligible hits through the game's native shoplifter action. Constrain
   the visible bat against walls and solid objects where their colliders allow
   it, while preserving controller attachment and ordinary world interaction.
3. Give the sponge contact with clean or dirty glass. Drive native window
   cleaning from a physical wipe only when grime exists. Keep contact and
   cleaning as separate behaviors.
4. Keep the mop's existing floor contact. Replace trigger based dirt cleaning
   with measured head movement across a dirt spot, counting front/back and
   side/side strokes. Standing still or hovering near dirt must not clean it.
5. Build and run static checks, then deploy managed changes from a preserved
   checkpoint. Arrange one combined headset validation after all three tools
   are ready, including cleaning progress when dirt and grime arise naturally.
   Inspect logs from that run and fix any demonstrated failures. Check nearby
   regressions: tool wheel, locomotion, laser/UI, equip/release, rendering,
   save progress, and frame pacing.

## Diagnostic rollback

An initial measurement-only build incorrectly required proximity to dirt and
grime. It was never used for a headset test. The installed managed DLL and
`Builds` copy were restored to the verified baseline SHA-256
`29EA03672FE312CC6FD9E7E598D6ACBE4E061914B82C4E4E5801773F5C6E5FAC`.
The native bridge and loader remained unchanged.

## Candidate implementation and evidence

- Native `ShoplifterInteraction.OnUse(true)` starts the existing swing and
  shoplifter response coroutine using its selected customer. Native
  `MopInteraction.CheckHoldingInteraction` invokes dirt cleaning while its use
  flag is active. Native `GlassInteraction.CheckHoldingInteraction` invokes
  window cleaning while its use flag is active. The candidate selects physical
  contacts, then uses those native paths rather than changing save or network
  behavior.
- The bat candidate sweeps the measured striking portion of its mesh and
  requires swing speed before targeting an NPC. Sponge and mop candidates use
  their measured mesh bounds and require motion along the contacted surface.
  The mop's existing ground constraint was not altered.
- Bat and sponge visual poses are swept against non-trigger scene colliders.
  Sponge contact runs on clean surfaces too; grime is used only for cleaning.
  The bridge's second placement before stereo rendering reapplies the
  constrained pose for the same frame.
- The managed Release build compiles with zero warnings and errors. This is
  source and asset evidence, not a headset verification. In particular,
  collision against a clean pane depends on the store's existing collider
  matching the visible glass, and visual constraints could reveal attachment
  jitter or affect frame pacing. The next headset pass must check those
  behaviors before treating this candidate as verified.
- The candidate managed DLL was deployed with SHA-256
  `8CAACED5C86A0FF263EAEC04CA39F8254A1AD9E136AFF10C2EE0D52933A9C264`.
  The game was closed during deployment. The native bridge and adjacent loader
  were not changed. The verified managed baseline remains in the checkpoint
  directory above for an immediate rollback if the headset test fails.

## First headset result and correction

The first headset pass found no new bat or sponge collision and no physical
actions. It also found that the candidate disabled the existing right-trigger
actions, which the user wants retained. The failed candidate was immediately
removed from both the game install and `Builds`; both were restored to the
verified `29EA03672FE312CC6FD9E7E598D6ACBE4E061914B82C4E4E5801773F5C6E5FAC`
managed DLL. No native binary changed.

The game log confirms all three visible attachments were active during that
pass and the mop's original floor constraint activated. It contains no new
gesture contact or action log. Offline inspection of the installed `level3`
scene then established that the controller-attached bat object is a parent
with the bat MeshFilter on a child. The failed implementation searched only
the parent, so bat contact processing always returned early. The repository's
existing attachment code also records that equipment interaction components
can lack `m_PlayerInstance` early in their lifecycle. The failed resolver
required that link, so it could reject the local mop and sponge interactions.
Finally, the failed build explicitly swallowed right-trigger presses and
removed the earlier mop trigger handler.

The corrected source now searches the bat child mesh, identifies mop and
sponge interactions by their local tool objects, keeps the original trigger
routes, and invokes native cleaning while the physically selected target is
current. It logs tool readiness on equip without needing dirt or grime. This
correction is source and asset verified but remains headset unverified until
the next combined pass.

The corrected managed candidate was installed while the game was closed. Its
installed and built SHA-256 match:
`7E6DD4E1FE396DD25340135210FEF1F18C07CA36B9084F9D62DA3CCF6BFFDA92`.
The native bridge and loader remain unchanged. The earlier verified DLL is
still preserved in `Builds/Checkpoints/GesturesPreProbe-20260918`.

## Second headset result

The second headset pass confirmed that right trigger works again, but bat and
sponge collision and all three gesture actions still failed. The game was
closed, and the installed managed DLL and `Builds` copy were restored to the
verified checkpoint before further investigation. The game log confirms the
gesture processor ran and found both visible meshes. It reports a working mop
floor ray correction, no new bat/sponge contact events, and initial
`nativeActionReady=false` states for mop and sponge. The mop trigger later
found dirt, so its initial false state was not permanent; the readiness log
needs to track transitions.

The floor constraint uses the mop head's current renderer bounds and a ray to
the floor each frame. The failed bat/sponge constraint only swept from a prior
pose. Unity's `Physics.SphereCast` does not report a collider already
overlapping the sphere at the sweep's origin. The bat's action also required
6 mm of movement in one frame; at a 240 Hz game frame target, that implies
1.44 m/s even though the intended speed threshold was 0.7 m/s. Visual
constraint could then erase the measured bat motion at contact.

The next source candidate uses primitive contact volumes measured from the
tool meshes, overlap queries at the current pose, and `ComputePenetration` to
resolve initial intersection. It retains the prior sweep for approach and
the trigger baseline. Bat swing speed is measured before visual correction.
Mop/sponge native interactions are resolved from the local player hierarchy
first, with logged readiness transitions. This candidate has not been
deployed or headset tested.

Further review found the gesture window only accumulated movement while the
head overlapped dirt or grime. A normal stroke can cross a small patch before
the 0.12-second window activates. Mop motion now accumulates across clean
floor, and sponge motion accumulates while touching clean glass; native
cleaning still requires overlap with dirty content. The contact shapes are
parked far from gameplay and queried at the current tool pose through
`ComputePenetration`, so they do not become physical gameplay colliders.
Offline scene inspection also found that each `DustForGlass/Plane` cleanup
collider is about 0.53 m thick in world space, while its visible mesh is a
thin plane. The parent showcase has a separate non-trigger MeshCollider, and
the section's `Variants` has a wall collider. The candidate therefore ignores
the thick Dust cleanup volume for visible contact and uses the store's solid
surfaces; Dust is still queried for cleaning. This preserves the distinction
between touching clean glass and finding grime.
The candidate records one bat swing, mop head stroke, and sponge surface wipe
per equip session without requiring an NPC, dirt, or grime. A later test can
therefore diagnose motion and collision immediately; cleanup progress still
requires naturally available dirty content.

The new managed candidate was installed while the game was closed. Built and
installed SHA-256 match:
`9B2F4ABED7E9A8774F902FB1218169E055465D50C90B831E00DF016FCC9EA156`.
The native bridge and loader were not changed. The last verified managed DLL
remains in the checkpoint directory for rollback.

## Third headset result and measurement build

The third headset pass again found no bat or sponge collision and no physical
tool action. The user also reported intermittent mop visibility. The latest
log confirms the bat swing and mop head stroke detectors ran, and native
readiness became true for the three tools. It contains no solid contact,
sponge wipe, or physical action event. The mop attachment and floor constraint
were logged, but the log does not show the frame of the reported visibility
loss, so its cause is still unknown. The game was closed and both installed
and `Builds` DLLs were immediately restored to the verified checkpoint hash
`29EA03672FE312CC6FD9E7E598D6ACBE4E061914B82C4E4E5801773F5C6E5FAC`.

The source was then restored to the verified `ea3733e` behavior and given only
read-only tool measurements. The diagnostic records each rendered tool's bounds,
active/renderer state, pose, and world collider overlaps. It does not move any
tool or call an action. It logs on clean surfaces, so its headset pass requires
no dirt, grime, or NPC. The Release build had zero warnings and errors. The
game was closed when the measurement DLL was installed; built and installed
hashes both equal
`3DBD1D375B33405D44EA9EAA125FE61F323EF8DEFF4662E71D9BBC74D6DFA76E`.
The original verified DLL is still preserved in the checkpoint directory.

## Clean-surface probe and mop visibility root cause

In the diagnostic headset run, the sponge was held near a clean window for
several seconds, yet its renderer bounds had zero world-collider overlaps at
every sample. The bat also had zero world overlaps at one-second samples; a
brief swing contact could have occurred between samples. These are measurements
of the visible model, not proof that every nearby object has a collider.

The mop's renderer stayed enabled on the VR tool layer while its world height
alternated between roughly 0.7 m and 3.1 m. The first ground-constraint log
named `---GAME---/Store/Store &&/Ceiling/Floor_4x4m (4)` as the hit collider.
Offline inspection of the installed `level3` asset confirmed that this object
is under `Ceiling` at Y=3.0 m. The previous ray began two meters above the mop
head and could hit this ceiling before the walking floor, pushing the entire
model out of view. This explains the reported intermittent disappearance.

The ground ray now starts at the gameplay eye height, below that ceiling,
while retaining the same floor mask, raycast, renderer bounds, and upward
correction. The change is isolated to the mop ground constraint and requires
headset validation of both visibility and floor contact. The Release build
completed with zero warnings or errors; built and installed managed DLLs match
SHA-256 `61E1D6A93E0E71905E6357E1E209CF1324308E5DC629861A762B054EE2CCC373`.

Before the next headset run, the read-only probe was extended to sample
overlap transitions at 20 Hz and report the nearest world collider within
one meter. This resolves the one-second bat-swing sampling gap and distinguishes
a clean window without a physics collider from a tool that stops just short.
No gesture action was re-enabled. The revised built and installed DLLs match
SHA-256 `86FEB34F1D6DA651BB2DEDD63C82EE30FFD4D4111DE2317298A7CB5CFDC35C98`.

The follow-up headset run confirmed the mop remained visible. Its ground ray
hit `Store &&/Floors/SceneFloorPrefab/Floor_2x2m (4)/Floor_1x1m` with a first
correction of only 0.0053 m, rather than a ceiling collider. The sponge and bat
still showed zero world overlaps in their rendered bounds; the one-meter
nearby query also reported none. Some raw hits were present and filtered as
player descendants, so the next probe records their actual names, root names,
and filter result. This will distinguish missing world colliders from an
incorrect ancestry filter. The read-only revision built with zero warnings and
errors, and built and installed hashes match
`1E19481B695084801AA37AFD541765DE86397805B487230540BFFE1B9DC20052`.

Offline spatial inspection of the installed `level3` asset at the logged tool
positions found that the nominal nearby wall colliders belong to section
branches named `--- To be disabled ---`, which can be removed as the store
opens. At the sponge location, the visible store window/entrance variants have
mesh renderers, but several of their clean glass surfaces have no collider of
their own; dirt planes provide separate cleanup colliders when present. The
runtime query result of zero nearby world colliders is consistent with that
asset structure. This explains why the mop's broad floor ray was straightforward
while bat and sponge contact cannot be inferred from their render meshes or
from cleanup grime alone. The raw-hit probe remains installed to confirm which
colliders remain active at runtime before modifying contact behavior.

## Corrected diagnosis after raw-hit run

The raw-hit run disproved the earlier interpretation of zero world colliders:
the physics methods returned positive hit counts, but every element read from
the managed `Collider[]` remained null. Decompilation of the installed
`UnityEngine.PhysicsModule` and `Il2CppInterop.Runtime` references showed why:
`OverlapBoxNonAlloc`, `OverlapSphereNonAlloc`, and the other NonAlloc overloads
take `Il2CppReferenceArray<Collider>` (or `Il2CppStructArray<RaycastHit>` for
sweeps). Implicit conversion from a managed array creates a separate native
array and copies its initial contents into it; it does not copy query results
back. The failed gesture code made this same mistake in every contact query.
The absence of contacts in those headset logs therefore says nothing reliable
about the active window or wall colliders. The asset observations about some
window meshes lacking their own collider remain true, but are not established
as the cause of this failure. The previous paragraph's runtime conclusion is
superseded by this diagnosis.

The gesture candidate was restored with native IL2CPP arrays for both collider
and sweep results. The read-only probe uses the same corrected array type. The
verified right-trigger routes remain in place, and the now validated mop
ceiling fix remains in place. The Release build completed with zero warnings
and errors. Built and installed managed DLLs match SHA-256
`260F25E9B9CC5840F2D1A5DE9EF8A638123C0C0834ABCD200FF83D47A00C746D`.
Visible bat/sponge pose constraints and gesture actions still need headset
validation; if they introduce a regression, restore the verified checkpoint.

## Native-array headset result and rollback

The candidate with native IL2CPP buffers produced bat collision with walls,
shelves, and other objects, and native mop cleaning began on dirt. The user
reported that the mop stroke was too sensitive, the bat did not collide with
NPCs, and the sponge became invisible. The game log shows the sponge active
at its native unequipped floor position before controller attachment and
`nativeActionReady=false`, yet the collision code constrained it immediately.
The next equipped pose was then swept from that floor position, explaining why
the sponge could remain away from the hand. Sponge collision must start only
after the local interaction reports the sponge equipped.

The only captured nearby NPC trigger was `Cashier` on layer 6; the candidate
ignored it because its trigger allowlist only recognized `Customer` and
`ShoplifterTutorialCustomer`. Physical NPC collision must include cashier
and other NPC types separately from the native bat hit target, which accepts
customer types. The mop motion threshold was 0.020 m travel and 0.010 m net
over 0.12 s, consistent with the reported over-sensitivity; the run did not
record enough per-stroke motion to choose a measured replacement threshold.

The failed candidate log was preserved under ignored local diagnostics. The
source and installed managed DLL were restored to the last mop-visible
diagnostic behavior from commit `d064050`; a clean Release rebuild had zero
warnings and errors and produced SHA-256
`9BD9DD78F1D1109ABF5182B203DEA4AE4C50A379B635E655C07BC61B79B747D0`.
This rollback removes gesture actions until the next candidate is ready.

## Follow-up candidate prepared

The new source keeps native IL2CPP hit buffers, the verified mop floor-ray
origin, and the baseline right-trigger routes. Sponge contact now resets while
the local glass interaction is not ready; in the failed run this would skip the
unequipped floor pose and initialize from the controller-attached pose. Trigger
contacts on `Cashier`, `CustomerHelper`, and `OnlineOrderCustomer` are admitted
to the visible collision constraint as well as customer types. The game's
native `ShoplifterInteraction` fields only accept `Customer` and
`ShoplifterTutorialCustomer` for an actual hit response, so employee reactions
remain a separate design question. Mop activation now requires 8 cm of head
travel and 5 cm of net horizontal displacement over 0.25 s, with a 0.20 s
hold; the previous values were 2 cm and 1 cm over 0.12 s. Activation logs
the measured travel, displacement, and duration for further calibration.

The Release build compiles with zero warnings and errors. The source changes
are grounded in the failed run's pre-equip sponge floor pose, cashier trigger,
and confirmed low mop threshold. Sponge visibility, NPC collision, mop feel,
and unrelated trigger behavior remain headset-unverified, so this is a
candidate rather than a verified build.
Built and installed DLLs match SHA-256
`5348A1FAE537B7863D502A2BE669BE48EC499F87CFC38CA9AC672343D6E3D188`;
the game was closed during installation.
The user clarified the intended split: employee NPCs need physical bat
collision, while the native hit response is for customers and shoplifters.
The mop-visible rollback source at commit `66d067e` was also rebuilt and its
managed DLL preserved at
`Builds/Checkpoints/GesturesMopVisible-20260918/SupermarketSimulatorVR.dll`
with SHA-256
`239BC6E8DD7679B5323442921EDE1002757B081452DA5C1256ED19C9BE187177`.
The candidate source was restored afterward; `Builds` and the installed DLL
again match the candidate hash above.

## September 19 headset confirmation and follow-up

The user confirmed the installed bat, sponge, and mop gestures and ordinary
tool behavior work. They requested a less sensitive sponge wipe because a
window can start cleaning when they walk up to it, plus visible bat collision
with outside pedestrians without a hit reaction. This build is the new
headset-verified baseline. Its installed managed DLL was copied to
`Builds/Checkpoints/GesturesVerified-20260919/SupermarketSimulatorVR.dll`
with SHA-256 `5348A1FAE537B7863D502A2BE669BE48EC499F87CFC38CA9AC672343D6E3D188`.

The sponge currently accepts 1.5 cm of surface travel and 0.8 cm net motion
over 0.12 seconds. The follow-up requires 6 cm travel and 4 cm net motion
over 0.25 seconds, with a 0.15-second action hold. It logs the accepted
travel, displacement, and duration. Window contact and right-trigger cleaning
are unchanged.

The installed `resources.assets` contains 58 `NPC ... Variant`/`_NPC_Base`
pedestrian prefab GameObjects; each inspected root CapsuleCollider is disabled.
The outside pedestrian generator uses `WaypointNavigator`/`NPC` prefabs.
The candidate copies each active pedestrian's disabled capsule into a
separate trigger child on game layer 19 while the bat is equipped, and
disables that child when the bat is away. The game's PhysicsManager collision
matrix has zero collision pairs for layer 19; explicit overlap queries still
see layer-19 colliders in runtime logs. The bat overlap admits only this named
trigger for pedestrian contact. Native hits still require `Customer` or
`ShoplifterTutorialCustomer`; no native hit is issued to street NPCs.

The proxy may still be visible to an unrelated explicit game raycast while
the bat is equipped. Headset validation should check bat contact on an
outside pedestrian, no hit reaction, and normal nearby interaction, plus
sponge cleaning only after an intentional wipe. Existing mop and trigger
paths need a quick regression check. The game was closed for installation.
The Release build completed with zero warnings and errors. Built and installed
managed DLLs match SHA-256
`03226D5489598074C27FF786FC61B6EE3D235C446BEB61D58B132FD1BD7F44EE`.

The next headset run found no bat collision with outside pedestrians. The
failed run's log contains no `street NPC contact added` entry and no gesture
exception, so the candidate never created a proxy. Its log was saved at
`.localappdata/gesture_tools/failed_street_npc_candidate_20260919.log`, and
the installed and `Builds` managed DLLs were immediately restored to the
headset-verified `5348A1FA...` checkpoint while investigating.

Offline inspection confirms an enabled `NPCTrafficManager` component on the
scene's `Pedestrian Traffic` GameObject, and the game's `SpawnNpc` appends
its `WaypointNavigator` to `ActiveNPCs`. The `NoktaSingleton<T>` implementation
checks only its cached instance in `HasInstance`; its `Instance` getter can
find the scene component lazily. The previous proxy code returned on
`!NPCTrafficManager.HasInstance` before requesting that getter. This is a
specific plausible cause of the missing proxies, although the failed log did
not record the manager state directly. The follow-up requests `Instance`
directly and logs the active pedestrian count when found; proxy creation
still logs each new contact. The revised Release build completed with zero
warnings and errors. Built and installed DLLs match SHA-256
`419AB12EF9DB35E302BE33B0DE96B2DC6713C8B49E2D7D547E8BD1F27EFE6F8A`.
The verified checkpoint remains available for immediate rollback if this
candidate fails.

## Accepted result and release cleanup — September 19

The user confirmed that the bat now contacts outside pedestrians. The final
headset log independently shows the lazy manager lookup finding one active
pedestrian, contact shapes being added as pedestrians spawned, and four
`SSVR Street NPC Bat Contact` collisions. This confirms the missing-manager
gate caused the first outside-pedestrian failure. The log also shows a
0.067 m sponge wipe triggering native glass cleaning, 0.122-0.213 m mop
strokes triggering native dirt cleaning, and normal bat collision against a
cashier. The user previously confirmed wall/object bat contact, customer
hits, sponge visibility, mop visibility, and trigger actions. Pedestrians
remain collision-only; native hits are restricted to customers/shoplifters.

The headset-accepted pre-cleanup managed DLL is preserved at
`Builds/Checkpoints/GesturesAcceptedPreCleanup-20260919/SupermarketSimulatorVR.dll`
with SHA-256
`419AB12EF9DB35E302BE33B0DE96B2DC6713C8B49E2D7D547E8BD1F27EFE6F8A`.
Release cleanup removes `ToolContactDiagnostics` and its per-frame call, along
with the gesture motion/contact/readiness logging and fields used only by
those logs. Contact handling, motion thresholds, native action calls, the
mop ground ray, and right-trigger paths are unchanged. The managed Release
build has zero warnings/errors, and decompilation of the built DLL lists
`PhysicalToolGestures` but no `ToolContactDiagnostics`. All gesture behavior
is compiled into `SupermarketSimulatorVR.dll`; there are no extra gesture
assets or scripts to deploy. The existing native OpenXR DLL and loader remain
separate, unchanged runtime dependencies. The clean DLL was not itself
headset-tested before merge, so the accepted pre-cleanup DLL remains the
physical rollback checkpoint.
Built and installed cleaned managed DLLs match SHA-256
`5C7FEEFC805B51B94C470B06D348A09D0772F1E77A1F38CB808BE2EE05957FA8`.
