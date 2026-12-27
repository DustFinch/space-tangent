# From Earth to the cosmic web

The twelve-minute flight uses one camera in equatorial coordinates. The presentation
clock moves the camera without advancing the observer's epoch. The positions
form a redshift map, not a reconstruction of present-day motions. The survey
footprint has missing directions. Do not interpret every gap as a cosmic void.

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
