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
