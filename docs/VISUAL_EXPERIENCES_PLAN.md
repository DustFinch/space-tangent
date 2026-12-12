# Visual experiences implementation plan

Status: implemented and verified by the complete model, input and GPU acceptance matrix. These are user journeys, not additional import-file formats. The standalone Windows candidate and its delivery evidence are recorded separately from managed coverage. The completed ground solar-eclipse experience remains available.

## Shared experience controls

Add an accessible journey picker with a short description, prerequisites and a start action. Reuse the existing view host, navigation, observer sites and renderer. A shared presentation timeline supports pause/resume, scrubbing, chapters, captions, restart and Escape. Physical epochs and camera distances remain explicit; presentation seconds are separate from physical time.

An experience belongs to a stable observer identity. It must not accidentally act on another view after switching, splitting or closing views. Independent cameras, epochs and the selected Delta-T model survive ordinary workspace operations. Clock synchronization follows the existing toolbar switch. Reload supersedes work safely; missing data must produce an actionable refusal rather than a substitute trajectory or a crash.

Keep the application model independent of Godot. Engine code owns controls, meshes and render resources. Add focused components rather than a broad scene or importer rewrite.

## 2. Halley's comet from Earth

Build an observing experience around a documented apparition using an installed original comet source. Choose a ground site and a visible night interval from the loaded geometry. Point at and follow the comet, show its tail and nearby sky, and allow accelerated passage with readable captions. Offer a perspective comparison without changing an independent observer unexpectedly.

Acceptance:

- Resolve the real catalogue object, source and supported dates; preserve its import provenance.
- Display a visible comet and tail in the ground view, with appropriate day/night visibility.
- Support site selection, chapter jumps, pause, scrubbing and cancellation.
- Test numerical time/direction handling and click the journey through the inactive-desktop UI.
- Capture a genuine GPU frame and verify that the comet/tail is visible, not just a label.

## 3. New Horizons in fifteen minutes

Follow the spacecraft through a roughly fifteen-minute presentation of its journey, slowing near Jupiter and Pluto. Use verified local mission data or documented public trajectory kernels. Show milestone captions and a useful onboard/following camera, with wider context where appropriate.

Acceptance:

- Verify trajectory origin, time coverage, target/frame identifiers and representative states.
- Use actual encounter epochs, with independent references and bounded interpolation.
- Do not describe an invented transfer or orientation as reconstructed mission data.
- Support play/pause, chapters, scrubbing and Escape without losing the other observer.
- Exercise the real dataset and retain rendered flyby captures and source hashes.

## 4. Milky Way to Andromeda and the Local Group

Create a continuous journey from the local stellar neighbourhood to an exterior Milky Way view, then through the Local Group towards Andromeda. Reuse spatial catalogues and the existing volumetric galactic-light model. Explain changing scales in captions.

Acceptance:

- Use a coherent physical coordinate frame and finite, stable camera placements at every scale.
- Show parallax and meaningful changes of viewpoint rather than a sequence of flat title cards.
- Preserve readable transitions and captions when moving between interstellar and intergalactic scales.
- Keep galactic-map computation and caches bounded; cancellation must retire unused work.
- Verify endpoints, intermediate camera states, independent views and real GPU images.

## 5. Illustrative evolution of the Solar System

Implement a clearly labelled illustrative mode with its own age scale. Depict evolving orbital layouts, the Moon's changing distance and the Sun's red-giant stage. Reuse existing body assets where suitable, but keep this presentation separate from ordinary ephemeris evaluation.

Acceptance:

- Never sample the installed planetary ephemeris billions of years outside its coverage.
- Label illustrative ages and assumptions; do not present this as a precise long-term forecast.
- Make the Sun, orbital layout and lunar distance visibly change under the age slider.
- Keep per-view presentation materials and resource ownership independent.
- Leaving the mode restores ordinary operation without corrupting scientific time or saved cameras.
- Verify finite states, reversible scrubbing, cancellation, rendering and cleanup.

## 6. Volumetric nebulae and galaxies

Add colourful planetary-nebula volumes and improve available galaxy presentations for nearby viewing and fly-throughs. Reuse catalogue positions and the existing deep-sky layer; distinguish measured placement from illustrative internal structure.

Acceptance:

- The cloud has depth and changes appearance from different directions and from inside it.
- Preserve foreground occlusion and avoid hard billboard edges during a fly-through.
- Use bounded steps, distance-dependent detail and explicit quality controls.
- Provide usable catalogue/journey entry points and retain relevant per-view visibility settings.
- Compare multiple rendered viewpoints and verify cleanup, reload and independent views.
- Keep attribution and redistribution constraints for any external data or artwork.

## 7. Black-hole journeys

Expose ready-to-use approaches and fly-arounds for the existing compact-object renderer. Improve the visible disk, corona, jets and photon-ring presentation while preserving the choice between physical and illustrative emission. Reuse the existing lensing implementation and performance controls.

Acceptance:

- Offer safe camera paths outside the event horizon and clear object/scale labels.
- Show observable background lensing and a readable disk/ring at the chosen viewpoint.
- Make illustrative emission explicit and provide usable rendering-quality controls.
- Keep sky captures, integration work and render resources bounded across two views and reloads.
- Test camera limits and rendering modes; retain genuine GPU images and timings on the acceptance machine.

## Delivery order and evidence

1. Preserve and commit the working eclipse baseline, then add common journey controls and Halley.
2. Verify mission inputs and implement New Horizons.
3. Implement the Local Group journey and its scale transitions.
4. Add the separate evolution presentation.
5. Add nebula volumes and galaxy fly-through presentation.
6. Finish compact-object journeys and the shared experience catalogue.
7. Run the expanded full acceptance matrix, measure at least 95 percent executable-line coverage separately for Core, Contracts, Application and Godot, and produce one final Windows candidate.

Each implementation commit must build and have passing relevant tests. Keep commits cohesive; do not make a nonworking intermediate feature look complete. Record each journey's model, UI and rendered acceptance separately. Existing scientific tests, imported original add-ons and inactive-desktop GPU probes remain required evidence; a populated menu alone is not completion.

### Verified milestones

- Halley: implemented with shared presentation transport, a calculated 1986 dark-sky interval, ground dust/ion tails and a tracked space comparison. Twenty-nine new application tests pass, including the original comet catalogue with DE440 and both southern sites. The full application suite passes 891 tests with 11 existing optional-data skips. Inactive-desktop input/GPU acceptance verifies extended tail pixels, chapters, pause/restart/Escape, view switching, synchronized and independent clocks, scenario restore, reload and Delta-T.
- New Horizons: implemented as a fifteen-minute presentation with smooth camera turns, adaptive encounter framing and a spatial overview of the reconstructed transfer and eight planetary paths. The original SPK segments load through the existing SSC importer; four barycentric states match an independent native CSPICE reference to within one metre. Five real-data application regressions and five installer checks pass; the full application suite passes 896 tests with 11 existing optional-data skips. Inactive-desktop GPU/input acceptance verifies all chapters, actual Earth/Jupiter/Pluto globes, nine rendered overview paths, preparation cancellation, manual interruption, transport and scenario/reload camera and Delta-T preservation. The original Halley workflow also passes after the shared picker changes.
- Local Group: implemented as a continuous four-minute flight with eight scale-aware chapters, real spatial-star parallax and live GPU galactic volumes. Installed DSC centres drive both the flight and the live galaxy geometry. Nine new application tests pass; the full application suite passes 905 tests with 11 existing optional-data skips. Inactive-desktop input/GPU acceptance verifies all viewpoints, moving playback without static-map bakes, identical-camera layer comparisons, three bounded quality levels and independent camera/clock/Delta-T preservation through reload/save. The ordinary measured-dust sky, ground view and original Andromeda/Magellanic catalogue volumes pass their separate GPU regression.
- Illustrative evolution: implemented with an independent, explicitly approximate age scale and an owned per-view render world. Inner-system, eight-orbit and Earth–Moon views depict stellar growth, orbital expansion, lunar separation and a white-dwarf remnant without changing scientific epochs or cameras. Seven new model tests pass; the full application suite passes 912 tests with 11 existing optional-data skips. Inactive-desktop GPU/input acceptance verifies actual giant/remnant geometry, lunar separation at a fixed phase, every chapter, view choices, transport, view identity and return/reload behavior. Saving retains the scientific workspace; an illustration is transient.
- Planetary nebulae: implemented as two complete tours around and through catalogue-placed M57/M27 clouds. The core retains published placement references; the application and GPU own explicitly illustrative internal profiles. Eight new application cases pass; the full application suite passes 920 tests with 11 existing optional-data skips, and the core passes 1,047 with 23 existing skips. Inactive-desktop GPU/input acceptance verifies multiple directions and inside views, coloured layers, fixed-orientation boundary continuity, foreground/embedded depth clipping, quality/visibility, an imported shell/orientation override, the four-volume limit and independent camera/clock/Delta-T reload/save. The existing model-sprite path and Local Group journey pass their separate regressions. Live galaxies and their fly-through remain part of the verified Local Group experience.
- Compact objects: implemented as three complete seven-chapter tours, with separate physical and illustrative emission, stable catalogue spin, safe supported camera placements and per-observer resolution/corona/jet preferences. Eleven new application cases pass; the full application suite passes 931 tests with 11 existing optional-data skips. Inactive-desktop GPU/input acceptance verifies each object and chapter, actual background lensing, mode and plasma differences, frozen animation, all quality levels with unchanged logical picking, view binding, reload/save and explicit retirement of the six owned background faces. The original compact-lens regression passes, and the runtime profile passes with real Jason-1 trails, repeated reloads and a full/half-resolution mean RGB difference of 0.006814 against the 0.02 bound.
- All six journeys also pass the fresh expanded 107-run acceptance matrix, including the original regressions, eclipse and runtime-resolution checks. All source bytes remained unchanged throughout the run. Both complete unit suites pass: 1,047 core cases and 931 application cases, with 23 and 11 explicit existing optional-archive skips respectively. These skips are not counted as passed tests.

### Fresh complete coverage

The December 12, 2026 matrix combines only reports from the same verified source snapshot. It measures executable managed lines separately for each required module:

| Module | Covered / executable lines | Coverage |
| --- | ---: | ---: |
| Core | 15,734 / 16,533 | 95.167% |
| Contracts | 101 / 101 | 100.000% |
| Application | 11,149 / 11,677 | 95.478% |
| Godot | 14,931 / 15,650 | 95.406% |

Each module independently clears 95 percent. Shader execution and image quality are assessed by actual rendered comparisons, not included in C# line coverage. The matrix repeats every new journey on an inactive Windows desktop, retaining captures, independent cameras/epochs/Delta-T checks, real-data profile hashes and render-resource lifecycle evidence. Standalone export, exported-startup validation and inspection of the resulting Windows candidate remain separate from this managed coverage result.

The final report will list delivered journeys, verified datasets and limitations, test results and skips, exact coverage, local commits, screenshots and the final build. Missing optional source archives and deliberately excluded network services remain explicit gaps. Shader execution, image quality and user acceptance remain separate from managed line coverage.
