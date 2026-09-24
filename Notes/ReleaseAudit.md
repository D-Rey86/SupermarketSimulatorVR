# First public release audit

Audit date: September 23, 2026
Branch: `codex/first-public-release`
Baseline commit: `822e15c`

## Current disposition

The source, runtime boundary, documentation and packaging path have been audited.
No runtime behavior was changed during release preparation. The source and
release binaries are licensed under MIT. A `0.1.0` release candidate has been
created. The release is not ready to publish until that exact archive passes the
headset clean-install smoke test below.

## Verified in this audit

### Builds and binary boundary

- Managed `Release` build succeeds with zero warnings and zero errors.
- The managed project now emits version, product, author and description
  metadata for `0.1.0`.
- Native `Release|x64` build succeeds with zero warnings and zero errors when
  built to an isolated output directory.
- A clean native rebuild is not substituted for the headset-tested DLL. PE
  timestamps and linker state change its hash even when source is unchanged.
- The headset-tested native bridge remains:
  `C87FED9C67FB4ADA160FB86A962F0B36647BC0962891BE7256AF62E937E06797`.
- The pinned Khronos loader remains:
  `66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF`.
- The native bridge is x64, ASLR/NX-enabled, and exports every entry point used
  by the managed bridge.
- The native bridge loads `openxr_loader.dll` from its own directory with
  `LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32`. The managed
  plugin also loads the native bridge by full plugin-directory path.
- No game, BepInEx, Unity or Photon assembly is committed to the source
  repository. BepInEx is downloaded from its official build server and
  redistributed only after its pinned archive hash is verified.
- No symbols, import libraries, configs, logs, captures or build directories are
  tracked for redistribution.

### Runtime and performance review

- The runtime source has no HTTP/network client, process-launch, registry or
  arbitrary file-write path.
- The three high-frequency Unity callbacks were reviewed against the accepted
  performance work. Stable object/component data, eye arrays, panel data and
  scratch collections remain cached with invalidation paths.
- Remaining global searches and physics queries are tied to invalidation,
  throttled resolution or active interaction paths. The known capture hierarchy
  queries are intentionally preserved because the combined caching experiment
  coincided with black checkout/scale panels and its cause was not proven.
- No release-only logging, capture, calibration hotkey or temporary diagnostic
  was found in the runtime source.
- No speculative performance change was made. `Notes/PerformanceAudit.md`
  retains measured costs and deferred work that requires controlled headset
  profiling.

### Documentation and packaging

- `README.md` now documents prerequisites, exact tested versions, installation,
  OpenXR runtime selection, first launch, settings, controls, updating,
  uninstalling, tested hardware, known limitations and bug-report data.
- `CHANGELOG.md` contains public `0.1.0` release notes.
- `THIRD-PARTY-NOTICES.md` records the exact redistributed BepInEx build,
  source revision, archive hash, LGPL terms and bundled dependency versions,
  along with the redistributed Khronos loader.
- Repository-root `LICENSE` applies the MIT License to the project's original
  source and release binaries under Dustin Reyes's copyright.
- The complete Apache 2.0 license for the redistributed loader is included.
- The controls guide is a structurally valid DOCX package containing its main
  document, styles and content-type metadata. Its prior nine-page visual review
  remains the visual baseline.
- `Tools/New-ReleasePackage.ps1` builds the managed plugin, enforces matching
  `0.1.0` versions, rejects a non-verified native bridge, loader, BepInEx
  archive or BepInEx license, stages the complete BepInEx distribution, and
  writes runtime and archive SHA-256 checksums.
- A disposable end-to-end package test produced the intended archive layout and
  contained no PDB, LIB, EXP, config, log, capture, game-reference, build or
  developer-tool files. The disposable test used a clearly marked temporary
  license and is not a publishable archive.
- The final candidate archive contains the verified controls guide byte for
  byte under `Docs/Supermarket Simulator VR Controls Guide.docx`. Guide SHA-256:
  `6AF623237B0D9883F0072A8A02D63F691037E91F425515E2DBAF843E5B053465`.
- All 228 files from the official BepInEx binary archive were compared against
  the staged release and match byte for byte. Users do not need a separate
  BepInEx download.
- Candidate archive SHA-256:
  `BFC69EDA6BE030A244C1723540D7B56E92A1BF66973CFCE590A733644FF3627D`.

## Required before publication

1. Install `Releases/SupermarketSimulatorVR-0.1.0.zip` into a clean game
   directory with no existing BepInEx installation, confirming that the one
   archive supplies both the loader and mod.
2. With the headset, verify startup, save load, pause to main menu to save
   reload, VR settings, ordinary menus, computer, checkout, one physical tool,
   one online order and one vehicle. Confirm normal frame pacing and absence of
   repeated exceptions in `BepInEx/LogOutput.log`.
3. Preserve that log and associate the generated DLL and archive hashes with
   the passing run.
4. Tag and publish the exact tested commit and archive only after the smoke test
   passes.

AMD GPUs, mixed-GPU machines, other game versions and other controller profiles
remain explicitly untested compatibility areas, not hidden release claims.
