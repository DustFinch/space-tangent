# Windows build

CI compiles the Godot project on Windows and Linux and runs a headless simulator startup with pinned public DE440. Run `pwsh ./scripts/ci/godot-smoke.ps1` for the same download, hash verification, import and startup procedure. This verifies a real simulation session; GPU and original-add-on acceptance are separate checks. Keep generated `.uid` files for scripts and shaders under version control, and verify that a clean editor import leaves the checkout unchanged.

## Create a standalone ZIP

Start in a clean checkout with the pinned core submodule initialized. Use Windows x64, PowerShell 7, Python 3.12, the SDK from `global.json`, Godot 4.7.2 .NET and its matching .NET export templates. Select the console executable to capture errors and wait for the real export result.

```powershell
python -m pip install spiceypy==8.4.0
$godot = 'C:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe'
pwsh ./scripts/release/package-windows.ps1 -Godot $godot -OutputDirectory .ci/rc
```

Choose a new output directory. The script runs locked restores, builds the editor assembly, imports resources, builds ExportRelease and exports the Windows Desktop preset. Use packages from nuget.org. The ignored project-local NuGet cache isolates downloads from packages bundled with the editor that may have different archive hashes.

The [public data installer](PUBLIC_DATA.md) reads a verified cache or downloads missing inputs. Supply `-Cache <folder>` and `-Offline` to require cached data. NuGet and the editor still need their own tools and dependencies. Installed add-ons and user settings are excluded.

The resulting directory contains the Windows staging tree, export log, versioned ZIP and its SHA-256 sidecar. The archive has a stable member order and timestamps. Native builds can include variable metadata, so verify each produced archive with its own checksum. The packer reads back the archive and checks its contents, runtime, credits and public data.

```powershell
$zip = Get-ChildItem .ci/rc/SpaceTangent-*-win-x64.zip
(Get-FileHash $zip.FullName -Algorithm SHA256).Hash
Expand-Archive $zip.FullName -DestinationPath .ci/expanded
```

Keep `COPYING.txt`, `THIRD_PARTY_NOTICES.txt` and `licenses/` beside the executable. Verify the source links in the notices before distribution. Make the exact application and core sources available with the binary. The Windows CI job downloads SHA-512-checked templates, builds a ZIP, extracts it and checks startup in English and Russian. It does not publish binaries.

## Additional data beside the executable

- `data/de440.440` contains the verified DE440 input.
- `data/science` uses the layout in [the science add-on notes](SCIENCE_ADDONS.md).
- `data/surface` contains the JPEG cloud map and Moon texture or the PNG alternative described in [the full-Moon observation notes](MOON_LIGHTING.md).
- `data/mission` optionally contains the Cassini mission catalogue, original model and its local kernels. See [the mission setup](CASSINI_MISSION.md).
- `data/timeline` optionally contains the sampled Cassini and Huygens world data. Its SSC layout and optional kernels are in [the mission setup](CASSINI_MISSION.md).
- `data/terrain` optionally contains the LOLA elevation map and its Moon orientation kernel. See [the lunar terrain setup](LUNAR_TERRAIN.md).

The source export excludes test scenes and local data. Distribute external data according to its own terms.
