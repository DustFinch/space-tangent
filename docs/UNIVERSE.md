# From Earth to the cosmic web

The twelve-minute flight uses one camera in equatorial coordinates. The presentation
clock moves the camera without advancing the observer's epoch. The positions
form a redshift map, not a reconstruction of present-day motions. The survey
footprint has missing directions. Do not interpret every gap as a cosmic void.

## Flying by hand

Start in Space and roll the wheel down to move away from Earth. A burst of
wheel ticks accelerates travel. Roll up to turn back, hold Shift for small
adjustments or press Escape to brake. Wheel travel stops at 1,389.72 Mpc
to keep the two survey regions legible at the default 49° field of view.
An older scene beyond that distance can still zoom back in gradually. Drag
with the left button to orbit and with the right to look around.

WASD moves in the plane of the camera's forward and right axes. Q and E move
vertically. Hold Shift to speed up keyboard movement. Nearby surfaces and
the selected target limit the step size. Click a star or galaxy to select
it, press G or double-click to approach, F to toggle tracking and Home to
fly back to Earth.

Open **Scale** inside a viewport to pick one of eleven distances. This
changes the distance around your current pivot. It keeps your direction,
so you may need to orbit to see a landmark. The readout shows the camera
range, the distance to the selection (◎) when different and the speed
while moving. F9 hides the controls, landmark labels and orbital curves.
Each view has its own momentum and scale.

The manual view uses the full survey footprint. The guided flight can show
a thin slice near the Sloan Great Wall. STU1 numbers identify rows in this
offline sample. They are local references and should not be used for
cross-matching external catalogues. Distant targets have illustrative
light profiles. Their internal stars and planetary systems are unresolved.

## Standalone stellar field

[HYG v4.1](https://github.com/astronexus/HYG-Database/blob/c7f7f883fe678cc7680169a50ccd7dcc49b060ce/hyg/CURRENT/hygdata_v41.csv)
by David Nash / Astronexus supplies 17,525 stars within 24 parsecs or with
visual magnitude at most 7. The derived table retains the original
[CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) terms. To
rebuild it from the pinned spatial table described in [Spatial sky](SPATIAL_SKY.md),
run the following command from the repository root.

```
python scripts/sky/prepare_flight_stars.py hyg-astrometry.tsv src/SpaceTangent.Application/FlightStars.gz
```

A configured spatial catalogue takes priority. The GPU uses a sample of
bright and nearby stars, with positions refreshed after a year of elapsed
simulation time. Distant associations and dust are illustrative. To repeat
the GPU route, set `SPACETANGENT_MANUAL_SCALE_SMOKE_ONLY=1` and
`SPACETANGENT_JOURNEY_CAPTURE` to an empty output directory before running
`res://tests/WorkspaceInputSmoke.tscn` with a graphical renderer. The test
injects events into the viewport. It checks picking, camera orientation,
scale navigation, tracking, return and sampled frame brightness.

## Rebuilding the offline survey

Run Python 3.11 or later from the repository root.

```
python scripts/sky/prepare_universe.py INPUT_DIRECTORY src/SpaceTangent.Application/Universe.bin
```

The converter checks every input digest before unpacking. It uses no network
access. Supply these files in INPUT_DIRECTORY.

* [Updated Nearby Galaxy Catalog](https://heasarc.gsfc.nasa.gov/W3Browse/catalog/neargalcat.html),
  Karachentsev, Makarov & Kaisina (2013).
  Save [the table](https://heasarc.gsfc.nasa.gov/FTP/heasarc/dbase/tdat_files/heasarc_neargalcat.tdat.gz)
  as `neargalcat.tdat.gz`. Keep 792 entries at 0.01–11 Mpc and omit the four
  galaxies already represented by dedicated volumes.
* [2MASS Redshift Survey](https://heasarc.gsfc.nasa.gov/W3Browse/catalog/twomassrsc.html),
  Huchra et al. (2012). Save [the table](https://heasarc.gsfc.nasa.gov/FTP/heasarc/dbase/tdat_files/heasarc_twomassrsc.tdat.gz)
  as `twomassrsc.tdat.gz`. Use 26,932 radial velocities divided by 70 km/s/Mpc
  between 11 and 140 Mpc. Peculiar velocities stretch clusters along the line of sight.
* [DESI DR1](https://data.desi.lbl.gov/doc/releases/dr1/), BGS bright clustering
  tables from [iron v1.2](https://data.desi.lbl.gov/public/dr1/survey/catalogs/dr1/LSS/iron/LSScats/v1.2/).
  Save `BGS_BRIGHT_NGC_clustering.dat.fits` as `BGS-pic.fits` and
  `BGS_BRIGHT_SGC_clustering.dat.fits` as `BGS-SGC.fits`.
  [PIC mirror](https://webdav-hdfs.pic.es/data/public/DESI/DR1/survey/catalogs/dr1/LSS/iron/LSScats/v1.2/).
  Convert redshift to comoving distance with flat ΛCDM, Ωm = 0.3 and H0 = 70.
  Keep a deterministic sample of 187,801 objects from 140 Mpc to z = 0.135.
  Sample the equatorial strip more densely. Never use these counts as an unbiased
  estimate of matter density or of galaxy membership in a particular structure.

The STU1 header and three little-endian 32-bit counts precede the three arrays.
Each row has three signed 16-bit equatorial components in steps of 0.4, 5 or
18.18 kpc and two display bytes. The bytes encode a colour proxy and light
weight. They are illustrative, not calibrated photometry. A position cut does
not remove every possible duplicate between different distance estimators.

The distribution includes the data notices, modifications and credits in
[THIRD_PARTY_NOTICES](../release/THIRD_PARTY_NOTICES.txt).
