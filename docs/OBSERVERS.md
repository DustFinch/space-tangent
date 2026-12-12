# Observer views and reloading

**Observing → Calendars** shows the selected view's civil day in the Julian, Hebrew, tabular civil Islamic and Maya calendars, plus its ISO week and day of year. It uses UTC when available and the selected modeled UT1 otherwise. Calendar labels do not seek or synchronize views. These civil-day conversions do not model religious sunset or crescent visibility.

Use **Split view** to open two views. The clock switch next to it shows whether their times are linked. With **Clocks independent**, the hour-step and playback controls affect only their view. Find exact date and ΔT under **Observing → Time**. With synchronization enabled, both views use the epoch of the most recently used view. Each view retains its own camera mode and satellite selection.

**Reload add-ons** decodes source geometry on a worker and publishes meshes and the replacement world on the main thread. The current epochs, camera modes, available selections and ΔT preference carry forward. A failed reload leaves the previous generation visible. The ΔT option is saved in the Godot user profile. The Earth surface view uses the selected model for sidereal rotation.

The Godot headless smoke test exercises the workflow with the original Jason-1 and SORCE files. It checks independent and synchronized clocks, a successful reload, a failed reload and the saved ΔT value.

Each new load cancels and supersedes the previous load. The headless test verifies that only the latest request publishes and that the independent clock advances while its models are decoding. PNG decoding and GPU resource creation occur during main-thread publication.

Use **Scenario → Save scenario** to save the current one- or two-view scene to a `.stscene` file. **Open scenario** restores exact TDB epochs, playback, time synchronization, camera modes, selections, the active view and the scene's ΔT model. Choose a model directly in the toolbar to change the default saved in your profile.

Scenario files use versioned JSON and refer to loaded objects by their catalog IDs. Keep the required add-ons available when opening a scenario. An invalid file or missing object leaves the current views intact.

## Object navigation

Open **Search** or press **Enter**. Right-click a result and choose **Go to** to fly there in the active view. A star available as a pointing direction offers **Point at**. Click the selected object's name in the top bar to open its details. **Esc** or **Stop flight** stops at the current camera position. Drag with the right mouse button to orbit the camera pivot, and use the wheel to zoom. **Track** centers the selected object and follows its position as the view's clock advances.

Selecting an object leaves the epoch unchanged. If an Earth satellite has no state at that epoch, starting a flight or tracking may move the clock to the satellite's catalogue epoch. An independent second view keeps its own epoch and camera.

Saving a scenario writes both camera poses and tracking settings. Open the scenario again after restarting to restore those views. Native scenario JSON uses `"format": "spacetangent.scenario"` and `"version": 1`. The format retains all current observer settings. Experimental files without this signature and other versions are rejected and leave the current views unchanged.

## Observing from Earth

For a guided solar-eclipse close-up, open **Observing → Eclipses**. Start with Dallas on 8 April 2024, jump between contacts or watch the two-minute presentation. See [solar eclipses](SOLAR_ECLIPSES.md).

Open **Location** to choose Greenwich/UTC or Tromsø, or enter latitude, east longitude and height from −12 to 100 kilometres. Set the azimuth clockwise from north and the elevation above the local horizon, then choose **Apply to this view**. Each view can show its own horizon grid and cardinal points. Find the location and ephemeris tabs inside **Observing**. **Full Moon · Greenwich** selects the independently checked lunar direction and demonstration epoch at Greenwich.

**Ephemerides** shows the selected object's geometric altitude and azimuth at the active view's site and epoch. It also estimates civil twilight from the Sun's centre crossing −6° and the conventional level-horizon sunrise and sunset altitude of −0.833°. The date follows local mean solar time. Event times are shown in UTC when covered by the leap-second table and in modeled UT1 at earlier dates. The model uses a spherical Earth and a mean equator. Terrain and local atmospheric refraction can affect observed rise and set times.

Scenarios store each view's Earth observer camera and horizon overlays. A view without a saved site uses the neutral Greenwich/UTC default. Explicit coordinates in saved scenarios are preserved.

Each view remembers its last observing place on each body. Choosing Moon and then Earth returns to that view's previous Earth coordinates and direction. Splitting a view copies its places into an independent history; closing another view does not move that history to a different observer. Up to 16 bodies are remembered per view, retaining Earth when older entries are evicted.

Places are saved automatically after a short pause and on exit, separately from **Save current views for startup**. A saved startup workspace restores its layout, epochs and cameras; automatic preferences update only the places belonging to its matching view identities. A fresh workspace resumes the last remaining primary place. Opening a scenario explicitly uses that scenario's places. Scenarios preserve view identities and inactive body history. An unavailable saved body falls back to the remembered Earth place while keeping its inactive entry. Corrupt preferences or a failed save leave the running views intact and show a status message.

The surface camera and twilight also use the long-range ephemeris. Enter a historical Julian date in the TDB field to use the surface model with the active ΔT preference. The display labels that time as UT1 and scenarios retain the exact TDB epoch. Modern UTC and published leap seconds use the original conversion.

## Headless workspace input test

After building the Godot project, set `SPACETANGENT_DE440`, `SPACETANGENT_SCIENCE_ROOT` and `SPACETANGENT_SURFACE_TEXTURES` to the local DE440 file, original science add-ons and Earth surface textures. From the repository root, run:

```powershell
godot --headless --path src/SpaceTangent.Godot res://tests/WorkspaceInputSmoke.tscn
```

The test sends mouse and keyboard events to the Godot viewport. It searches for Jason-1, flies to it and tracks it while the second view shows the full Moon. It verifies independent and synchronized clocks, both cameras and ΔT after reloading add-ons, and a scenario save and reopen through the file dialogs. The test uses a temporary directory for the scenario and ΔT settings.

## Measurements

Press **Ctrl+A** and drag across a perspective view to measure the angle between the two sight lines. The endpoints keep their world directions as the camera turns. Press **Ctrl+A** again to close the tool.

To measure distance, select the first object and press **Ctrl+M**, then select the second object and press **Ctrl+M** again. The active view reports geometric distance and one-way light time for its epoch. **Ctrl+Shift+M** clears the pair.

## Observer clock shortcuts

Use J to start reverse playback, K and L to change the active clock's rate by a factor of ten, and Space to pause or resume. Changing the rate with K or L preserves pause. The existing UTC fields accept a published leap second, for example `2016-12-31 23:59:60`.

With a body selected, press ? for its light travel time or − to move the clock back by that amount. Press − again to undo the original displacement exactly, even after changing the selection, splitting views, saving or reloading add-ons. The view caption shows the applied clock offset. This is a reversible clock shift, not continuous retarded-time rendering. Synchronized views share it; independent clocks shift only in their own view. Scenarios save the offset. A scene without a stored offset uses the measured-forward fallback when the shift is turned off.

Selecting or navigating to an orbit outside its coverage can move the clock to the object's available epoch. The status reports the object, new epoch and whether shared clocks moved. Object details also identify approximate barycentre positions and missing centre kernels or coverage.

## Observation events

Use Ctrl+E in a view to search from its current epoch. Select a spacecraft with TLE data for passes above 10° during the next two days, or a planet for close conjunctions over the next 45 days. With the Sun selected the search uses the observer's site for solar eclipses. The default search also includes lunar eclipses. For a selected first-generation Iridium with a historical TLE, the search returns its next predicted antenna flare within two days when one is visible. The same shortcut returns a pass when there is no flare in that interval. From a ground view with no object selected, the search also considers the next three days of flares across the loaded historical group. Jumping to a flare centers the ground camera on it. Its brightness fades as the satellite moves away from the reflection angle.

The status line gives the next result and its peak time. Press Ctrl+Shift+E to open it in the view that ran the search. Independent views keep their epochs and cameras. A changed target, site, clock model or add-on generation requires a fresh search.

## Observing places

Place the archived `sites.txt` in `data` or set `SPACETANGENT_EARTH_PLACES` to its path. Keep its accompanying credits when redistributing it. Search for a city or observatory by its original or English name. **Go to** uses that place in the active Earth observer and leaves its epoch and the other views in place.

The optional `data/saved-sites.tsv` or `SPACETANGENT_SAVED_EARTH_PLACES` uses the archived tab-separated format. Each row contains a name, latitude, longitude, altitude in meters, UTC offset in hours, and an optional IANA time zone. Reload add-ons after editing it. A scenario saves the chosen observer coordinates. Selecting the named place again applies its latest coordinates.

## Night ephemerides

Select a target and press **Ctrl+N**. The existing Ephemerides page shows the refined upper culmination and the best half-hour sample with the target at least 10° high and the Sun below −12°. Samples start at 18:00 local mean solar time on the active view's date. Use **Ctrl+Shift+N** to seek to the best dark sample and **Ctrl+Alt+N** to export all 29 rows to the local observations directory.

The CSV records TDB Julian dates and geometric Sun and target altitude and azimuth in degrees. Unavailable quantities are empty. Independent views keep their epochs and cameras. A different target, site, observer, ΔT model or add-on generation requires recalculation.

## Ground sky conditions

An archived site with a Bortle class applies its ground sky profile when opened. In an Earth surface view, **Ctrl+G** enables the profile or cycles through the nine classes. **Ctrl+Alt+G** switches the profile on or off. The Ephemerides page shows pressure and apparent altitude alongside the geometric values. Night tables and event calculations keep their geometric definitions.

Scenarios store the optional `conditions` object inside each `earthObserver`. It accepts `bortle`, `temperatureCelsius`, `pressureHectopascals`, `extinction`, `refraction` and `scintillation`. Leave pressure empty to estimate it from altitude. Extinction is in visual magnitudes per zenith airmass. The profile refracts star and Moon directions, dims and scintillates stars, and adds modeled night sky glow. The Sun and clouds retain the geometric lighting calculation.

The sky quality and limiting magnitude table follows the archived sky profiles based on [John Bortle's scale](https://www.skyandtelescope.org/wp-content/uploads/BortleDarkSkyScale.pdf). Relative optical airmass uses [Kasten and Young's approximation](https://opg.optica.org/ao/abstract.cfm?URI=ao-28-22-4735).

## Meteors

Press **Ctrl+H** in an Earth surface view to toggle shower radiants and animated trails. The renderer applies the current site's sky limit to the trail rate and fades the layer in daylight. **Ctrl+Shift+H** finds the next major annual peak from the active epoch. **Ctrl+Alt+H** seeks to that peak in the view that requested it. Variable outburst maxima are displayed as active radiants in season without counting them as recurring peak forecasts.

Scenarios preserve the meteor layer per view. Shower and sporadic trails are a simulation of expected activity. The dates are geometric solar-longitude crossings from the installed ephemeris.

## Local panoramas

Put landscape folders under `data/landscapes` or set `SPACETANGENT_LANDSCAPES` to their common parent. Each folder contains `landscape.ini` and its PNG or horizon files. The Earth observer reads spherical, old-style panel, fisheye and polygonal panoramas with their local lights and fog. Keep each panorama's original credits and license with its files.

Press **Ctrl+P** to cycle the available Earth panoramas and **Ctrl+Alt+P** to clear the active view. Panorama changes leave the observer's coordinates and epoch in place. Scenarios save the chosen local folder ID. A missing panorama falls back to the geometric ground.

## Virtual optics

In a perspective flight or Earth surface view, use **Ctrl+0** to look through the current eyepiece or return to the normal view. **Ctrl+Shift+0** cycles telescopes, **Ctrl+Alt+0** cycles eyepieces, **Shift+0** cycles Barlow factors and **Alt+0** flips the image. The view reports its magnification and true field. The Earth observer can hold the selected target, and the lens applies diffraction and ground seeing.

An archived `optics-v1.json` is loaded from the local user profile or the path set in `SPACETANGENT_OPTICS_FILE`. It uses a `Telescopes` array with `Name`, `ApertureMillimeters` and `FocalMillimeters`, and an `Eyepieces` array with `Name`, `FocalMillimeters` and `ApparentFieldDegrees`. Scenarios preserve each view's profile and whether the eyepiece is active. Closing the eyepiece returns to the observer's original field and camera.

## Screenshots, video and observer replay

**F10** saves a PNG of the rendered workspace. **Shift+F10** starts and stops a 30 fps Motion JPEG AVI with a matching `.stframes` recording. Files go to the local captures directory or the directory set in `SPACETANGENT_CAPTURE_OUTPUT`. Simulation time and flights step by 1/30 second of playback per rendered frame while recording. The movie finishes before the AVI size limit, with a replay frame for each video frame.

Open a `.stframes` recording with the existing scenario dialog. It restores each observer, camera, epoch and ΔT from the sequence and pauses at the final state. Keep the corresponding add-ons available. Use Escape to leave the replay early.

Pass application arguments after `--`. Use `--startup-scenario <path>` to open a scene, `--startup-movie <seconds>` to record a timed clip, or `--startup-replay <path>` to replay a recording. `--startup-screenshot <path>` saves the opened scene or the final replay frame, and `--startup-exit` exits after the requested work. `--inspect-legacy-recording <path>` reports the frame count, schema and epochs from the archived binary format after checking its record checksums. For an archived recording, `--startup-replay <file.celframe>` checks the complete archive, then reconstructs a single perspective camera at 30 fps using the recorded orientation, field of view, TDB epoch, and the nearest body available in the installed ephemeris. The archive needs at most 100,000 frames, a file of up to 512 MiB, and fields of view from 2° to 120°. It uses the current ΔT and renderer. It restores recorded body geometry, star fields, orbits, labels, shadows, comet tails and compact-object lenses. Surface maps and model files come from installed data. The archive opens as a perspective view even when the original observation used a surface site.

### Archived observer settings

Pass `--startup-legacy-settings <settings.json>` after the engine's `--` separator. You can first load a scenario with `--startup-scenario <file.stscene>`, then save the result to a separate file with `--startup-save-scenario <destination.stscene> --startup-exit`.

The import applies ΔT, observer conditions, Earth site coordinates, landscape selection, supported sky layers and reference marks, field of view, camera sensitivity and inertia, automatic orbit period and direction, and optical preferences. It keeps the active observer's camera mode, position, selection and epoch. Other views retain their settings. Keep any optional `optics-v1.json` beside the archived settings for custom optical profiles.

### Saved sites in archived profiles

The startup option `--startup-legacy-settings <path>` can also read archived saved observing sites. It adds valid new sites to the user list and leaves existing entries with the same ID in place. The names are searchable through the existing Earth-place search. When `SPACETANGENT_SAVED_EARTH_PLACES` is set, it identifies the list to update.

## Surface observers beyond Earth

Choose **Location → Observer body**, then enter geodetic latitude, east longitude, height and viewing direction. Bodies with a radius of at least 150 km and an available position and orientation can host a surface observer. The menu includes built-in planets/moons and suitable installed catalogue bodies; unavailable frames are reported instead of replaced by an Earth frame. Gas-planet positions refer to their reference ellipsoid, not a solid landing surface.

The camera remains attached to that body while its clock advances. The view retains its surface mode, field of view, site, horizon grid and cardinal points; the other observer remains independent when time is unlinked. Scenarios save the body ID, which also works in scene links, bookmarks and frame recordings. Archived observing profiles now restore supported non-Earth sites into this structured camera.

Mapped natural bodies use a ray-intersected reference ellipsoid near the ground, with installed surface maps and solar illumination. This removes orbit-mesh faceting and near-plane clipping at metre-scale heights; it is not a terrain elevation model. Existing dedicated lunar/Martian relief modes remain available. Procedural worlds retain their terrain rendering. Horizontal coordinates are geometric; Earth atmospheric conditions, saved Earth places, civil twilight and local Earth eclipse/pass/flare searches do not apply to other bodies. Observing charts use UTC dates (modeled UT1 before UTC coverage) and a zero geometric horizon for these sites; a 24-hour chart is not a claim about the body's solar-day length.

Local circumpolar circles follow the observing body's spin pole. Catalogue equatorial grids and the equator of date retain their astronomical Earth-reference definitions.

Saved observing-body IDs and their frames are validated in every camera mode before a scenario is applied. If an add-on reload removes a site's body or orientation, that site's saved settings reset to Earth; an affected structured surface view returns to space. The reload status identifies those views. Other observers, epochs and ΔT are retained, and the resulting scenario can be saved and reopened.

Non-Earth surface controls do not require Earth cloud maps. With no Earth maps installed, editing an Earth site still updates its observing calculations and keeps a space view available.

Site heights may range from −12 to 100 km relative to the reference ellipsoid. Profiles, saved Earth places and scenarios retain negative heights. Calculations use the actual geodetic height; the generic near-ground renderer clamps a below-datum camera above its reference surface because it has no basin DEM. This does not model a physical descent into Hellas or underground. Ctrl+Shift+C exports an equivalent legacy perspective pose from an available structured surface observer without changing either view.

An SSC body needs an explicit orientation or rotation for surface observing; the importer's identity fallback for displaying a model is insufficient. Background charts include pure SSC bodies and their safe dependencies. Scripted declarations (including fallback and timeline declarations) and all transitively dependent state/frame rules are excluded. A site's unavailable calculation frame is reported explicitly instead of producing an unexplained empty chart.

Timeline attitudes are checked by phase declarations; an unused top-level spin does not make an undeclared phase a known surface frame.

## Nearby events

Open **Location → Nearby events** and calculate from the paused active view. The list covers 45 days of geocentric lunar phases, planetary oppositions, inner-planet elongations, seasons and close approaches. Eclipses use the saved Earth site; the first umbral shadow of a Galilean moon on Jupiter is searched over three days using a spherical receiver. These are search models, not an observatory precision service. The shadow calculation uses the captured safe graph, excluding scripted catalogue rules and their dependencies.

Event directions now use one first-order annual-aberration correction with light time. Shadow searches use the umbral cone including its apex, retaining hybrid intersections. Captured event calculations use the safe graph described above, including independent pure catalogue rules.

When a meteor catalogue is installed, major annual showers and strong potential outbursts are included as date-only rows. Their button seeks civil midnight, not a claimed exact maximum. Event buttons pause and seek the active observer; independent views retain their camera and epoch. Results belong to the view, site, data generation and ΔT that requested them. Recalculate after any of those changes. Ctrl+E retains its existing local eclipse, conjunction, pass and flare workflow.

## Observing charts and daily ephemerides

The **Ephemerides → Visible tonight** button restores the night list. It finds nautical darkness after local noon, falling back to civil twilight and sunset/sunrise at high latitudes, and distinguishes polar day from missing ephemerides or no qualifying targets. It lists the planets and Moon, installed named stars brighter than magnitude 1.5, and installed Messier objects with known magnitudes brighter than 8. Ten-minute samples give the highest altitude and the first/last sample above 10°; these are sampled windows, not exact contacts. Earth refraction follows the saved observing conditions. Clicking a row pauses, selects and points the active surface observer while preserving independent views. The list stays usable after pointing at another row, and is invalidated by a different view, site, ΔT or source generation. Computations use their captured date while a running clock continues.

Open **Location → Observing charts**, select a target and calculate. The day chart shows target/Sun/Moon altitude from local midnight to the next midnight, including 23/25-hour dates. The civil-year chart plots target altitude at local midnight with solar shading and a strip of observable nights: target above 10° while the Sun is below −12°, checked at half-hour intervals from 18:00 to 08:00. The best-night label compares qualifying midnight samples. The monthly chart samples the topocentric angle to the Moon every six hours over 30 days.

Each annual night strip refers to the night leading into its labelled midnight (18:00 on the previous date to 08:00 on that date). Best midnight, plotted altitude and chart seeking use that same instant. Civil-clock transitions determine the actual interval length.

Visible tonight chooses the longest covered below-threshold interval inside its noon-to-noon window, including a dark interval clipped at either edge or the whole window. Multiple solar crossings are retained. This supports non-Earth rotations without interpreting a night already in progress as polar daylight. Non-Earth windows still use UTC dates and do not claim to represent a complete local sol.

The 30-day table gives the first rise and set, highest covered altitude, estimated magnitude and solar elongation. CSV preserves full TDB instants, invariant decimal points and coverage flags. Earth rise/set uses a level horizon with standard refraction and an approximate Sun/Moon semidiameter; magnitudes use a simple Lambert model and are estimates. Missing ephemerides remain gaps. The background sampler supports built-in bodies, science tracks and positioned catalogues without running scripted add-on callbacks. Recalculate after selecting another target, site, view, ΔT or reloading sources. Click a chart or table maximum to seek without moving independent observers.

Turning or repointing the camera does not invalidate the calculated site geometry or prevent CSV export. Empty chart samples cannot seek or pause the clock. Local Earth eclipse/pass/flare searches require an Earth site even when the camera is currently in space mode.

## Finder overlays

Use `--startup-telrad` for the 0.5°, 2°, and 4° rings, and `--startup-camera 1` through `4` for APS-C, full frame, ASI533, and ASI2600. Use sensor index `0` to clear the camera frame. These options apply to the active view. The sensor footprint uses the selected telescope focal length and Barlow. An active eyepiece hides its own finder overlays. The observatory uses the physical lunar diameter when either a finder or eyepiece is active.

Scenarios store each view's settings. Importing an archived observer profile also restores its Telrad, camera frame and eyepiece-circle settings.

The Location panel shows the Earth map when the surface view is available. Use the wheel to zoom and drag to pan. Click a catalogue marker or a point on the map to move the active observer. Enter a name and choose **Save site** to add it to the saved list. Saving again under the same name updates its coordinates and keeps the stored time zone.
