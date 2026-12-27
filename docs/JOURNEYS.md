# Guided journeys

The Windows app starts in borderless full screen on first interactive launch. Press **F11**, **Alt+Enter** or the four-corner button at the top right to switch between full screen and a window. On exit, the app remembers the monitor, window position, size and mode alongside the active settings file. A missing monitor falls back to the primary display.

Press **F9** for a clean view during free flight, split-screen observation or a journey. The pointer disappears after three idle seconds and returns when moved. **Esc** or **F9** brings back the controls without leaving full screen. The next launch always shows the controls.

The Windows input regression uses `WorkspaceInputSmoke.tscn` with `SPACETANGENT_DISPLAY_SMOKE_ONLY=1` on an isolated desktop. It exercises the toolbar, both shortcuts, clean views, cursor wake-up, camera preservation and window preferences. Set `SPACETANGENT_JOURNEY_CAPTURE` to keep the screenshots.

Open **Journeys** on the main toolbar or use the play icon on the left rail. The list opens on the left without moving the current view. Select a preview to start or press Enter for the Dallas eclipse. Tab moves between cards. Escape closes the list. The gallery checks the loaded catalogue and renderer each time it opens. Missing inputs lead to **Packs and add-ons**. Full trajectory validation runs when the route starts.

In the gallery player, press Space to pause or continue. Use the chapter list or drag the timeline to seek. **Gentle** halves the speed and dims highlights. Toggle captions independently or press F9 to hide and restore the interface.

In **Life of the Sun**, drag with either mouse button to orbit the illustration and use the wheel to zoom. Double-click with the left button to reset the angle and distance. You can turn the camera during playback or pause to inspect a particular age. The illustration keeps its angle when you seek and leaves your regular observing cameras untouched.

Choose **Explore from here** or press Escape to pause and use the normal tools. **Resume route** returns to the same point in the presentation. **Stay here** keeps the current views. **Return to original view** brings back the original cameras, clocks and layout.

During the April 8, 2024 eclipse, choose **+ New York** to compare both cities at the same instant. **Earth from space** switches the second camera to an illustrative viewpoint high above Dallas. **Dallas only** closes the companion. This comparison needs one free view and follows the Dallas timeline even with clock synchronization off.

In the ordinary workspace, select an object and choose **Compare** to fly a second camera there. The first camera stays in place. Press Tab to change the active view. Expand one view temporarily to inspect it, then restore the split.

Use **Route settings** for a different nebula, black hole or observing site. The **Scenario** section (bookmark icon) still includes **Journeys**. Presentation seconds are separate from physical simulation time. In the advanced controls, Play, Pause, Restart, Stop, chapter buttons and the time slider control the presentation. Escape stops it at its current position.

With the view focused, **Space** pauses or resumes the journey or solar eclipse controlling that view. The clock button above the view starts or pauses ordinary simulation time. A focused button or text field keeps its usual keyboard behavior.

Pause and Escape retain the prepared chapters for resuming. Stop cancels preparation or discards the prepared journey. Start prepares it again. Both leave the current ordinary observer camera and clock intact. Manual target selection or a manual change to the guided space camera also pauses playback.

A journey is attached to the view in which it was started. Switching to another view pauses it; return to the original view to resume. Independent views retain their cameras and clocks. When the normal clock-synchronization switch is enabled, chapter jumps and playback intentionally share the physical epoch. The Delta-T model is retained.

Reloading add-ons preserves the current camera and time, stops playback and invalidates the prepared journey. Start again to resolve objects against the new catalogue. A saved scenario retains the ordinary observer state; it does not silently restart a presentation on opening.

Clear weather, a visible tail and the mission overview labels are temporary. Stop restores the original layers and keeps any adjustments you made by hand. Saving a view inside a nebula, galaxy or near a black hole keeps the rendering mode needed to see the destination when you reopen it.

## Watch and explore

The gallery opens a player over the live view. Use the chapter picker, slider and camera control to change the shot. Captions are optional. Gentle mode runs the presentation at half speed and dims highlights without changing the physical clock rate. F9 hides the controls for capture. F9 or Escape restores them.

**Explore from here** or Escape pauses the player and exposes the observer controls. **Resume route** takes the original observer back to the saved chapter position. **Stay here** closes the player at your current camera. **Return to original view** restores the workspace from before the trip, including the other observers, split and clock settings. The future Sun is an illustration, so exploration there uses the underlying scientific view.

Reloading add-ons ends the visit and keeps its destination. An old return point cannot be applied to the new catalogue. To exercise the player in the workspace input probe set `SPACETANGENT_GALLERY_SMOKE_ONLY=1` and point `SPACETANGENT_JOURNEY_CAPTURE` at a scratch directory.

### Gallery images

The previews are viewport captures from the eight SpaceTangent journey probes. The New Horizons departure uses the cloud-free Earth view. Blue Marble imagery credit goes to NASA Earth Observatory, Reto Stöckli and Robert Simmon. Black Marble uses NASA and NOAA Suomi NPP VIIRS observations. See [planetary data](PLANET_DATA.md). The gallery loads the captures without loading the external maps or mission files.

## Earth to the cosmic web

Start **Earth to the cosmic web** to follow a twelve-minute flight with eleven stops.
The presentation clock controls the distance while the physical clock stays fixed.
Scroll down to travel outwards or up to return. A burst of 23 wheel detents spans
the route. Hold Shift to make small adjustments. Drag with either mouse button to
orbit the current pivot and double-click the left button to reset the angle.
Manual zoom pauses playback. Press Space to resume at the new scale.

Use the camera button to cycle through three views. **Observed** shows the full
catalogue sample without flow guides or equatorial emphasis. **Cinematic** adds
glow, illustrates converging flows around the Great Attractor and brings out an
equatorial slice through both survey caps. **Structure** names landmarks and
highlights the redshift range near the Sloan Great Wall. The dashed circles are
scale guides. The orange region includes unrelated galaxies at similar distances.

**Stay here** leaves the camera with the cinematic galaxy field. Saving the view
keeps the pose and galaxy layer. The chapter, flow guides and display choice
belong to the player. See the [survey notes](UNIVERSE.md) for the selection,
distance estimates, coverage gaps and attribution.

## Milky Way to Andromeda

Choose **Milky Way → Andromeda** and start the four-minute tour. Eight chapters cross the Solar neighbourhood, nearby stars, the Milky Way disk and halo, the Local Group and Andromeda's disk. The camera moves continuously in one spatial coordinate frame. Nearby stars use the installed spatial catalogue, so a real HYG catalogue is needed for stellar parallax; the large-scale galactic shapes are available without downloading artwork.

This is an explicitly illustrative, faster-than-light camera flight. The physical date stays fixed throughout; it is neither a spacecraft trajectory nor a cosmological evolution. Distances are shown in light years. The live Andromeda volume and the flight use the same installed catalogue centre, including an imported DSC override. Internal stellar distributions, dust and emission colours are illustrative. The normal static galactic sky retains its separate measured local dust-map path.

**Local Group overview · this view** pauses at a wide view of the Milky Way and Andromeda. Chapter buttons return to other scales. Fast, Balanced and Detailed quality use bounded 32, 64 and 96 ray samples per intersected volume. Quality and the live-volume preference belong to each observer and survive scene save and add-on reload. Turning off **Deep-sky objects** hides the volumes without moving the camera. Ordinary navigation remains available after pausing or stopping the tour.

The inactive-desktop input/GPU test uses `SPACETANGENT_LOCAL_GROUP_JOURNEY_SMOKE_ONLY=1` with a pinned real spatial catalogue. It exercises every chapter, continuous playback, layer toggling at an unchanged camera, all quality settings and reload/save with independent epochs, cameras and Delta-T. Rendered inside/outside views and per-viewport GPU timings are retained. The shader executes on the GPU; its visual acceptance is separate from managed line coverage.

## Illustrative Solar evolution

Choose **Solar evolution · illustrative** for a three-minute presentation on a separate age scale. Chapters show the present system, a changed Earth–Moon separation, an expanding red giant and a cooling white dwarf. Choose **Inner Solar System**, **All eight orbits** or **Earth–Moon comparison** while scrubbing. The last view makes the lunar separation readable. The large Sun is a shaded three-dimensional photosphere; planetary globes reuse installed surface maps where available.

This is a prescribed illustration, not a long-term orbital or stellar forecast. The broad sequence is described by [NASA's Sun-like stellar lifecycle](https://science.nasa.gov/resource/the-life-cycle-of-a-sun-like-star-annotated/) and [ESA's overview of the Sun's future](https://www.esa.int/media/the-sun-s-future). The presentation's ages, stellar radius/temperature/mass curves and orbital assumptions are deliberately simplified. They are not fitted stellar-evolution tracks. In this example the Sun peaks at 300 present solar radii and later retains 0.54 solar masses. Circular orbit distances expand inversely with the prescribed stellar mass; tides and multi-body perturbations are not integrated. Engulfed inner planets stay absent when the star contracts. Earth's engulfment is one illustrative case, not a precise prediction.

Lunar separation follows a bounded illustrative curve rather than indefinitely extending today's recession rate. Solar-view planet radii are enlarged 220 times, Earth–Moon radii 12 times; a labelled minimum visible size applies. Orbital separations retain a common scale within each view, but orbital phases are deliberately accelerated for readability. The future-age readout is independent of the normal UTC/Delta-T clock.

The illustration owns a separate render world per observer and never requests planetary ephemerides at the displayed future ages. It holds the active scientific date, preserves its camera and leaves independent observers intact. **Stop**, **Return to scientific view**, manual target/camera changes and add-on reload uncover the ordinary view. Pause and Escape retain the presentation for resuming. Saving a scenario preserves the scientific workspace; reopening does not start an illustration automatically.

The inactive-desktop UI/GPU regression uses `SPACETANGENT_EVOLUTION_JOURNEY_SMOKE_ONLY=1`. It compares geometry below the caption region, verifies red-giant/remnant images and lunar separation at a fixed orbital phase, exercises all chapters and view choices, and checks switching observers, transport, return, manual interruption and reload with Jason-1, a full-Moon camera and the retained Delta-T model.

## Inside a nebula

Open **Journeys**, choose a field in the selector below **Inside a nebula**, then press the card to start. **Route settings** also lists the individual tours. Each lasts two minutes. Use the chapter markers to seek, **Explore** to steer freely, and resume to rejoin the path. **Wide view** returns to the portrait. The scientific clock stays fixed.

| Field | What to look for |
| --- | --- |
| M57 · Ring | Nested shells, dark knots and the exposed central star |
| M27 · Dumbbell | Two unequal lobes and a hollow waist |
| M42 · Orion | Approach from the Solar System, then enter the cavity around the four Trapezium stars |
| B33 · Horsehead | A dark ridge silhouetted against glowing gas |
| M16 · Eagle | A passage between the Pillars of Creation |
| M1 · Crab | Filaments, two jets and a pulsar slowed to one beat per presentation second |
| NGC 7293 · Helix | Two inclined shells with radial knots |
| NGC 2237 · Rosette | Illuminated folds around a young stellar group |

See the [catalogue references](https://github.com/DustFinch/space-tangent-core/blob/main/docs/PLANETARY_NEBULAE.md) for positions and representative sizes. Gas, stellar associations, colours and illumination are original procedural illustrations. The renderer integrates emission and absorption along each ray up to the nearest opaque surface. A short secondary integration toward the light estimates shadows in the star-forming regions. The model makes no prediction about naked-eye brightness or the true density at a particular location.

**Fast**, **Balanced** and **Detailed** allow up to 32, 64 and 96 samples per ray. Short paths and distant fields with a small angular extent use fewer samples. Up to four volumes share a lattice in each viewport. Quality is shared with live galaxies and saved per observer. **Deep-sky objects** toggles the cloud even when selected.

An imported DSC record can replace placement, size and orientation. Explicit `Mesh` references retain the model or sprite path. Supported procedural `Type` values include `PlanetaryRing`, `PlanetaryBipolar`, `PlanetaryShell`, `Planetary`, `OrionCloud`, `DarkHorsehead`, `EaglePillars`, `CrabRemnant`, `PlanetaryHelix` and `RosetteCloud`. The gallery disables unavailable profiles. Other fields retain their ordinary catalogue presentation.

Run the GPU input regression with `SPACETANGENT_NEBULA_JOURNEY_SMOKE_ONLY=1`. It covers all eight paths, depth clipping, boundary continuity, pulse timing, the quality controls and independent Jason-1 camera, clock and Delta-T persistence through reload. The authored DSC shell is a test fixture. Set `SPACETANGENT_JOURNEY_CAPTURE` to an output directory for the original frames and reusable single-view portrait scenes.

## Compact-object encounters

Choose **Black holes** and select **Sagittarius A***, **M87*** or **Cygnus X-1**. The two-and-a-half-minute tour has seven chapters, including a close ring view, a polar view and a passage around the far side. Camera ranges stay between eight and ninety Schwarzschild radii. These are supported illustrative camera placements, not free-fall trajectories or a calculation of spacecraft survival. The scientific epoch stays fixed. The camera uses the actual world-state position, including an installed host-galaxy catalogue override.

**Physical thermal model** retains the existing relativistic ray integrator and thin-disk temperature model, including its assumed ten-percent-Eddington accretion rate. It is not an observational reconstruction. An unknown disk axis remains unknown in physical mode; no disk is invented for it. **Illustrative visible plasma** supplies a representative axis where necessary and adds artistic visible-light emission, corona and jets. The source catalogue's spin is retained in both modes. Unknown spin is not fitted to improve the image. Corona and jet switches affect illustrative emission only.

Fast, Balanced and Detailed quality render the three-dimensional buffer at 50, 75 and 100 percent linear resolution. Logical widget sizes, pointer rays and picking stay unchanged; the physical ray integrator is unchanged. Ordinary non-lensed views return to full resolution. Quality, emission mode and corona/jet preferences are saved separately for each observer and survive add-on reload. Pause freezes the tour's plasma animation as well as the camera. Stop or reload releases the presentation clock and leaves an ordinary navigable view.

The background uses the installed spatial catalogue instead of projecting a fixed Earth star field into distant locations. Finite catalogue coverage can leave few stars at remote objects. Each lens owns six bounded 1024-pixel background faces; a paused static sky does not recapture every frame, and closing an observer retires these render resources.

The inactive-desktop UI/GPU regression uses `SPACETANGENT_COMPACT_JOURNEY_SMOKE_ONLY=1`. It checks all three objects and every chapter, actual distorted background geometry outside the shadow, mode and corona/jet image differences at the same frozen plasma time, three resolution settings with stable pointer rays and picking, transport and observer binding. Reload/save retains independent Jason-1 cameras, epochs and Delta-T. A separate original compact-lens regression checks physical/illustrative rendering and foreground preservation; the runtime profile also compares full and half resolution against its image-difference bound.

## Halley from Earth

Choose **8 April 1986**, **Siding Spring** or **La Silla**, then **Start Halley journey**. An installed SSC comet catalogue containing Halley is required. The application resolves the imported object and calculates its highest dark-sky position on that UTC date, requiring the comet to be above 15 degrees and the Sun below minus 12 degrees. It selects a continuous interval of up to three hours and presents it in two minutes. Other dates and the current view's Earth site are also available; unsuitable observing intervals are refused explicitly.

The observing camera follows the nucleus in a 25-degree star field. The dust and ion tails use the physical nucleus and anti-solar direction, with illustrative activity, shape and brightness. This is not a photometric reconstruction. Only comets inside five astronomical units of the Sun have this activity profile. Atmospheric extinction, the horizon, daylight and the comet-tail visibility switch remain effective. Clouds are hidden for the demonstration.

The original 1986 conic elements are an approximation to the orbit, not a reconstruction that includes every perturbation. Use an appropriate catalogue for the apparition being shown. The southern viewing geometry is consistent with the [Australian Bureau of Statistics' contemporary account](https://www.abs.gov.au/ausstats/abs%40.nsf/featurearticlesbytitle/2ECF77F2BD1C26B7CA2569DE00290F51); [ESA records the closest Earth approach on 11 April 1986](https://www.esa.int/articles/about-us/directorates/science/11-april).

**Compare in space · this view** pauses the journey and opens a tracked three-dimensional camera 20 million kilometres from the nucleus. Choose a chapter to return to the ground. It changes the current view only; split the workspace beforehand to keep a second, independent comparison camera.

The GPU/input regression runs through `WorkspaceInputSmoke.tscn` with `SPACETANGENT_HALLEY_JOURNEY_SMOKE_ONLY=1`. The pinned profile must supply DE440, surface textures, the original Jason-1 source and the actual comet catalogue through `SPACETANGENT_SSC_ADDON_ROOT`. `SPACETANGENT_JOURNEY_CAPTURE` selects the capture directory. The test compares rendered tail-on/tail-off images outside the coma and checks transport, view identity, clock synchronization, scenario restore, add-on reload and Delta-T. Rendering runs on an inactive Windows desktop; the system mouse is not used.

## New Horizons in fifteen minutes

Choose **New Horizons** in the journey picker and start. The presentation follows an installed spacecraft catalogue from Earth departure in January 2006 through the Jupiter gravity assist in February 2007 and the Pluto encounter in July 2015. The camera rides 25 metres beside the imported spacecraft position. It turns smoothly towards the next destination and adapts its field of view to keep the approaching globe readable. Positions are data driven; the camera direction is illustrative and does not claim to reconstruct spacecraft attitude.

The fifteen-minute presentation has slow encounter chapters, pause, restart, scrubbing and Escape. **Solar System overview · this view** pauses it and opens a spatial view of the actual transfer with orbital context for eight planets. The transfer path is sampled from the installed trajectory; the planetary paths use the installed ephemeris within its supported interval. These are three-dimensional lines in the same coordinate system as the physical globes. Choose a chapter to return onboard.

### Install the original mission inputs

The regular planetary data must already provide DE440, globe textures and `center-5.bsp`. Fetch the pinned reconstructed mission kernels from the [NASA PDS New Horizons SPICE archive](https://naif.jpl.nasa.gov/pub/naif/pds/data/nh-j_p_ss-spice-6-v1.0/nhsp_1000/data/spk/):

```shell
python scripts/data/fetch_new_horizons.py --mission-directory src/SpaceTangent.Godot/.local-data/new-horizons --planet-directory src/SpaceTangent.Godot/.local-data/planets
```

The installer checks original file sizes and SHA-256 hashes, installs the small SSC adapter and copies the precise Pluto centre kernel as `center-9.bsp`. It refuses to overwrite different existing data. The kernels are not fitted or resampled. The early 2007 outbound segment is the archive's preliminary reconstruction. Source URLs and hashes are retained in `scripts/data/new-horizons-source.json`; the adapter uses explicit SPICE axes to preserve J2000 positions without changing the conventional SSC frame behavior.

In **Packs and add-ons**, add the downloaded mission directory as a body catalogue and reload. If using another planet-data directory, pass its actual path to `--planet-directory`. A missing mission interval or encounter centre produces a refusal; the app does not substitute an invented transfer or treat the Pluto barycentre as the planet's surface.

The [published Jupiter encounter](https://science.nasa.gov/mission/new-horizons/) is 28 February 2007 at 05:43:40 UTC. The Pluto chapter uses 14 July 2015 at 11:49:57 UTC, approximately 12,500 kilometres above the surface. The archive trajectory and planetary ephemeris are distinct solutions, so this is not an instrument-navigation reconstruction at arbitrary precision.

The application regressions compare four imported barycentric J2000 states against independently generated native CSPICE values, inspect the complete presentation and its camera turns, verify encounter distances and reject disconnected trajectories before changing either observer. `SPACETANGENT_NEW_HORIZONS` and `SPACETANGENT_NEW_HORIZONS_PLANETS` point tests at the pinned input directories.

The inactive-desktop GPU/input test uses `SPACETANGENT_MISSION_JOURNEY_SMOKE_ONLY=1`. It clicks every chapter, checks real Earth/Jupiter/Pluto images and spatial-path pixels, exercises the transport and view binding, restores the onboard camera after reload/save, and switches back to the Halley journey. Managed line coverage remains separate from the rendered evidence.
