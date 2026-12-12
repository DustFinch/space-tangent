# Guided journeys

Open the **Scenario** section (bookmark icon), then **Journeys**. Presentation seconds are separate from physical simulation time. Play, Pause, Restart, Stop, chapter buttons and the time slider control the presentation. Escape stops it at its current position.

A journey is attached to the view in which it was started. Switching to another view pauses it; return to the original view to resume. Independent views retain their cameras and clocks. When the normal clock-synchronization switch is enabled, chapter jumps and playback intentionally share the physical epoch. The Delta-T model is retained.

Reloading add-ons preserves the current camera and time, stops playback and invalidates the prepared journey. Start again to resolve objects against the new catalogue. A saved scenario retains the ordinary observer state; it does not silently restart a presentation on opening.

## Halley from Earth

Choose **8 April 1986**, **Siding Spring** or **La Silla**, then **Start Halley journey**. An installed SSC comet catalogue containing Halley is required. The application resolves the imported object and calculates its highest dark-sky position on that UTC date, requiring the comet to be above 15 degrees and the Sun below minus 12 degrees. It selects a continuous interval of up to three hours and presents it in two minutes. Other dates and the current view's Earth site are also available; unsuitable observing intervals are refused explicitly.

The observing camera follows the nucleus in a 25-degree star field. The dust and ion tails use the physical nucleus and anti-solar direction, with illustrative activity, shape and brightness. This is not a photometric reconstruction. Only comets inside five astronomical units of the Sun have this activity profile. Atmospheric extinction, the horizon, daylight and the comet-tail visibility switch remain effective. Clouds are hidden for the demonstration.

The original 1986 conic elements are an approximation to the orbit, not a reconstruction that includes every perturbation. Use an appropriate catalogue for the apparition being shown. The southern viewing geometry is consistent with the [Australian Bureau of Statistics' contemporary account](https://www.abs.gov.au/ausstats/abs%40.nsf/featurearticlesbytitle/2ECF77F2BD1C26B7CA2569DE00290F51); [ESA records the closest Earth approach on 11 April 1986](https://www.esa.int/articles/about-us/directorates/science/11-april).

**Compare in space · this view** pauses the journey and opens a tracked three-dimensional camera 20 million kilometres from the nucleus. Choose a chapter to return to the ground. It changes the current view only; split the workspace beforehand to keep a second, independent comparison camera.

The GPU/input regression runs through `WorkspaceInputSmoke.tscn` with `SPACETANGENT_HALLEY_JOURNEY_SMOKE_ONLY=1`. The pinned profile must supply DE440, surface textures, the original Jason-1 source and the actual comet catalogue through `SPACETANGENT_SSC_ADDON_ROOT`. `SPACETANGENT_JOURNEY_CAPTURE` selects the capture directory. The test compares rendered tail-on/tail-off images outside the coma and checks transport, view identity, clock synchronization, scenario restore, add-on reload and Delta-T. Rendering runs on an inactive Windows desktop; the system mouse is not used.
