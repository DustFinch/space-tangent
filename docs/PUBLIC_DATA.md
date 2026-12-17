# Public journey data

The Windows archive includes a verified set of 24 files in `data/`. These inputs support the seven gallery routes offline. User settings, scientific satellite packs, local catalogues and extra observation sites stay separate. Jason-1 requires an additional science pack.

## Preparing the same data from source

Use Python 3.12 with `spiceypy==8.4.0` and the pinned core submodule. Run from the repository root with a new output directory.

```powershell
python scripts/data/public_data.py --output .ci/public-data
python scripts/data/public_data.py --verify --output .ci/public-data
```

The first command fills `.ci/public-cache`. Use `--cache <folder>` for another location and `--offline` to require existing, hash-matched files. The verifier rejects missing, altered and extra files. Only the data directory belongs in the archive. For a source run, choose a fresh `src/SpaceTangent.Godot/.local-data` as the output directory.

## Inputs and limitations

- [Public inputs](../scripts/data/public-inputs.json) pins sizes and SHA-256 digests. The JPL DE440 kernel supplies solar system states and NAIF PCK00011 supplies orientation.
- [Solar System Scope](https://www.solarsystemscope.com/textures/) supplies planet maps, clouds, the Moon and Saturn's ring texture under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The files are renamed without changing their image data. Existing installations with a PNG cloud map keep precedence over JPEG. The maps illustrate the planets and do not represent live weather.
- [Halley](../data/journeys/halley.ssc) uses JPL Horizons solution 75, heliocentric osculating elements for 1 March 1986 TDB. The orbit approximates the apparition. The shape and tail are illustrative.
- The [New Horizons manifest](../scripts/data/new-horizons-source.json) pins NASA PDS mission kernels and Pluto's centre. For Jupiter, the installer requests only the original JUP365 directory and target 599 arrays. It checks each byte range, verifies the sparse extraction input and runs the core CSPICE tool for the 1990–2050 interval. The output must match the pinned digest. Allow 1.2 GB of temporary space for reconstruction.
- The Local Group, solar evolution, planetary nebula and black hole routes use the bundled catalogues, models and shaders. These visualizations include illustrative effects.

The release check sets `SPACETANGENT_SMOKE_JOURNEYS=1` with `-- --smoke-startup` on a rendering device. Each route must enter its player, present a frame and return. This check covers route startup. The longer GPU tests exercise chapters, navigation and playback.
