# Planetary maps

The Windows ZIP uses [public journey maps](PUBLIC_DATA.md). The following inputs are alternatives for local installations and reference checks.

For the orbital Earth view, set `SPACETANGENT_PLANET_TEXTURES` to an absolute directory, use `src/SpaceTangent.Godot/.local-data/planets` in a source checkout, or put the maps in `data/planets` beside the exported application. The application uses `earth.jpg` for the surface and optionally `earth-night.jpg` for city lights. The cloud map is shared with the [surface observer](MOON_LIGHTING.md).

| File | Source | SHA-256 |
| --- | --- | --- |
| `earth.jpg` | [NASA Earth Observatory, Blue Marble Next Generation, July 2004, 5400 × 2700](https://science.nasa.gov/earth/earth-observatory/blue-marble-next-generation/base-map/) | `f55226d46d27e05511f2118dc6aa24f5dbf9b6b2cddc87cc6e0e7dd067c00b11` |
| `earth-night.jpg` | [NASA Earth Observatory, Black Marble 2016 grayscale, 3600 × 1800](https://science.nasa.gov/earth/earth-observatory/earth-at-night/maps/) | `4d2158f59123dadf0696a1cf8909c45018a1de8d0daab40da04122a5aa7f27c6` |

Blue Marble imagery credit goes to NASA Earth Observatory, Reto Stöckli and Robert Simmon. Black Marble uses NASA and NOAA Suomi NPP VIIRS observations. The maps are optional local assets.

The orbital renderer and the surface observer share the single-scattering profiles. The texture orientation uses the Earth observer's selected ΔT model and is available inside its 1900–2099 range. At more distant epochs, the orbital renderer uses the generic Earth material. The global maps show broad features from orbit. Regional detail requires a separate surface dataset.

## Looking for activity

Fly to a planet or moon in the object list. Approach to a few body radii, enable clouds and advance the simulation clock. Each view samples its own epoch. Pausing freezes the pattern and returning to a date restores it.

- Jupiter, Saturn, Uranus and Neptune have moving cloud belts. The strength varies by planet. On Mars, dust fronts sweep across the equatorial regions.
- Look along the limb of Io for erupting plumes and turn toward the south pole of Enceladus to see ice jets. The cloud switch hides airborne material. Vent glow on Io stays visible. Optional surface maps replace the illustrative terrain.
- Approach Saturn from above the ring plane to see finer bands and concentrations of material. Gaps and optical depth still come from the supplied ring map.

The weather, vent positions, eruption cycles and aggregate sizes are illustrative. They have no effect on navigation or the ephemeris. The effects apply to the live globe renderer. Imported replacement meshes and recorded geometry keep their own materials.

For a reproducible GPU comparison, run `res://tests/EarthOrbitProbe.tscn` with the public data, `SPACETANGENT_EARTH_PROBE_OUTPUT` set to a new directory and `SPACETANGENT_COVERAGE_PROFILE=planet-activity`. Disable VSync for timing. The probe records near, middle and distant views at 960 × 540 and checks pause, time reversal, cloud controls, resolved rings and the shadow on Saturn's limb. Timings cover 24 rendered frame intervals per pose after warm-up, excluding image readback. They include engine and desktop scheduling time.

## Historical solar system

Place the pinned `vsop87-legacy.bin` beside `de440.440` in `data`, or set `SPACETANGENT_VSOP87` to its absolute path. The analytic planetary and lunar models extend the orbit view to years 1–4000. The kernel remains authoritative throughout its original coverage, with a 32-day transition at either end. The analytic positions have lower accuracy than DE440. A craft or terrain resource with its own date range remains limited to that range. [Details and hashes](https://github.com/dustfinch/space-tangent-core/blob/main/docs/DE440.md)

## Original atmosphere tables

The optional `data/atmospheres` directory, or `SPACETANGENT_ATMOSPHERE_ROOT`, accepts `builtin-original-earth.atmscat`, `builtin-original-mars.atmscat`, and `builtin-original-titan.atmscat`. Each file supplies both the transmission table and the inscatter volume. The renderer uses them from above and inside the atmosphere. Earth keeps its own surface maps, cloud lighting, and eclipse geometry with either atmosphere path.

Venus uses its cloud map and an approximate cloud-top haze. The atmosphere lookup files are supplied separately as local data.

## Other planets

Place equirectangular images in the same directory with the filenames `mercury.jpg`, `venus-clouds.jpg`, `mars.jpg`, `jupiter.jpg`, `saturn.jpg`, `uranus.jpg` and `neptune.jpg`. Optional ring profiles are `jupiter-rings.png`, `saturn-rings.png`, `uranus-rings.png`, and `neptune-rings.png`. Each is a horizontal strip with alpha, sampled from its inner edge at the left to its outer edge at the right. Use `SPACETANGENT_RING_TEXTURES` to supply the four profiles from a separate directory. The renderer also supports solid-color planets when the optional image files are absent.

For body-fixed orientation, use the [NAIF text PCK](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/pck/pck00011.tpc) as `pck00011.tpc`. The existing timeline pack's PCK can also supply these frames. Without a PCK, the globes use an inertial orientation and the ring plane is unavailable.

| System | Center correction | TDB coverage of the locally verified input |
| --- | --- | --- |
| Mars | `center-4.bsp` · MAR099s | 1995-01-01 through 2050-01-01 |
| Jupiter | `center-5.bsp` · JUP365 | 1990-01-01 through 2050-01-01 |
| Saturn | `center-6.bsp` · SAT480 | 1950-01-01 through 2050-01-01 |
| Uranus | `center-7.bsp` · URA111 | 1990-01-01 through 2050-01-01 |
| Neptune | `center-8.bsp` · NEP097 | 1990-01-01 through 2050-01-01 |

The [NAIF satellite kernel archive](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/spk/satellites/) supplies these offsets in J2000 axes, with each planet relative to its own system barycenter. Outside the supplied kernel coverage the planet center transitions to the system barycenter over one day. The overview always draws the heliocentric DE440 system paths. Mercury, Venus and Earth already have physical center states in DE440. The default inner and outer views cover different groups. Use **Layers → Planet orbits** to toggle the guide paths.

The local Olympus Mons preset reads `terrain-mars.bin`, an elevation grid in the same signed-height format as the lunar terrain pack. The verified grid comes from [Mars Global Surveyor MOLA](https://pds-geosciences.wustl.edu/missions/mgs/mola.html), is sampled at 4096 × 2048, and has a 3396 km spherical reference radius.

The planetary textures are local sidecar assets. Record the source, author credits and licenses for each map before redistribution.

## Moons and small bodies

The Moon is taken from DE440. The Mars and Jupiter kernel files can also supply Phobos, Deimos, Io, Europa, Ganymede and Callisto. These states are relative to the system barycenter. The graph derives parent-relative motion by subtracting the physical planet center. The optional `moons-6.bsp` uses SAT441 records for Saturn's moons. The optional `center-9.bsp` uses PLU058 records for Pluto with the DE440 Pluto system barycenter as its fallback. In the verified pack, these two files cover 1990–2050 TDB.

The Galilean moons, Mimas through Iapetus, the five major moons of Uranus, and Triton remain navigable beyond the supplied satellite kernels. The orbit uses E5, TASS 1.7, GUST86, or the Triton model for its system. Exact kernel states take priority in coverage, and the graph blends into the analytic state over one day at each boundary. Hyperion currently uses an inertial orientation because the verified PCK supplies no rotation model for it.

The optional `ceres.xyzv`, `vesta.xyzv` and `67p.xyzv` files contain geometric heliocentric ICRS vectors from [JPL Horizons](https://ssd.jpl.nasa.gov/horizons/). Use Julian date TDB, kilometers, and kilometers per second. The verified input covers 2010–2050 at three-day intervals. Outside that span the application reports that the target has no usable state. Within five astronomical units of the Sun, catalogued comets can show an anti-solar ion tail, curved dust following the orbit, and a coma that fades as the observer enters it. The rendering uses a qualitative activity profile and a nominal size, including for imported MPC comets.

Optional maps have the same names as their objects in lowercase, such as `titan.jpg` and `pluto.jpg`. The verified Phobos, Deimos and Vesta renderers use ellipsoid approximations.

### Local MPC selections

Add a file with the `.mpc` extension to the root or `data` directory of a local **SSC body catalogue** source. It can contain original fixed-column [MPCORB asteroid rows](https://docs.minorplanetcenter.net/mpc-ops-docs/orbits/minor-planet-orbit-format/) and [CometEls comet rows](https://docs.minorplanetcenter.net/mpc-ops-docs/orbits/comet-orbit-format/#ephemerides-and-orbital-elements-format). Reload add-ons to discover new files or replace edited records. Search for the name or the readable designation and fly to the result. The osculating elements are propagated as two-body orbits, including open comet trajectories. They approximate the trajectory around the element epoch. Size estimates from H are illustrative.

Select the rows you want to install. The local body sources share a 512-object limit. Malformed rows and duplicate designations within a source are reported in the Godot log. The verified rows include Eros, Apophis, Halley, and three interstellar objects.

### Local color and normal pyramids

Put an original local `NameTemplate` world catalogue or an existing packed `pack.json` in `data/surface-tiles` beside the app. `SPACETANGENT_SURFACE_TILES` can point to the catalogue directory instead. Keep the original texture subdirectories with a source catalogue and the `textures` directory with a packed catalogue. The renderer chooses a level from screen-space derivatives and samples the nearest available ancestor when a tile is missing.

The Mars globe and Olympus Mons relief use the same original color and normal pages. The DDS arrays preserve their compression and mipmaps, including the larger level-zero normal maps. The current implementation uploads the selected local maps at startup. The verified Mars pyramid contains 170 color tiles and 170 normal tiles across four levels.

## Surface locations

Supply local `*_locs.ssc` files in `data/surface-locations`, or set `SPACETANGENT_SURFACE_LOCATIONS` to their directory. Search for a location on a loaded body and use **Go to** or **G**. The camera approaches above the site and rotates with its parent. The selected label appears on the visible side. **Ctrl+L** toggles additional labels at the current map scale. Locations require a valid state and rotation for their parent at the selected epoch.

### Mars moon models

Place the original Phobos and Deimos CMOD files and their declared DDS textures in `data/planets/models`, or set `SPACETANGENT_PLANET_MODELS` to the model directory. The original pair uses raw kilometre coordinates. The corresponding archived GLB files also work, including the embedded DDS colour texture for Deimos. The archived Phobos GLB omits the normal map from its CMOD source. Restart after replacing these optional built-in moon assets.

Phoebe, Proteus and Nereid use the original fixed-element catalogue orbits and orientations. Phobos and Deimos keep the precise SPK states where present and join to the source catalogue orbits outside the kernel window. The fallback uses the Mars mean equator, sampled from the text PCK when available. The fixed-element orbits are approximate outside their reference epochs.

The same model directory can contain the original `mimas.cmod`, `hyperion.cmod`, `phoebe.cmod`, `proteus.cmod`, and `roughsphere.cms` files. These shapes use the catalogue dimensions and center offsets. The local surface maps from the planetary data directory retain their authored mesh coordinates. Nereid uses the displaced sphere definition. The underlying orbit and body axes come from the installed ephemeris and orientation data.
