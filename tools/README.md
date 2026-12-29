# SoundType Tools

The tools folder holds developer utilities for sound packs and release packaging.

## Scripts

| Script | Purpose |
| --- | --- |
| `generate-original-sound-packs.ps1` | Legacy/dev fallback for generated WAV packs; current bundled packs favor sourced profiles |
| `generate-placeholder-sounds.ps1` | Compatibility wrapper that calls the legacy generated-pack script |
| `publish-portable.ps1` | Builds the Windows x64 portable output into `artifacts` |
| `curate-recorded-packs.py` | Rebuilds the September 2026 CC0 keyboard/typewriter additions and four bell overlays; requires NumPy, SciPy, ffmpeg and the named source previews |
| `curate-distinct-packs.py` | Rebuilds the 2026-10-02 distinct-switch packs, rejecting repeated keystrokes; requires NumPy, SciPy, ffmpeg and the cached sources it lists |
| `audit-pack-duplicates.py` | Flags identical files, the same recording reused across or within packs, and packs that sound alike; fails on missing samples, cross-pack matches at 0.92 or higher, and within-pack copies at 0.99 or higher. Other similar sounds are advisory. Run before adding packs |
| `bell_finishing.py --out-dir <folder>` | Rebuilds the revised Enter effects using NumPy, the v1.1.0 source WAVs from Git and synthesized shell resonances |
| `pack_audio.py` | Shared 44.1 kHz mono decoder for the two catalog audits. Reads PCM16 WAVs directly and delegates other formats to ffmpeg |
| `audit-pack-quality.py` | Measures samples as played and flags clipping, clicks, late attacks, crackle, noise and level outliers |
| `draw-app-icon.ps1` | Regenerates the Windows ICO and all sizes of the WPF keycap logo |
| `pack_art/render.py` | Renders the 50 original Blender miniatures. See [Pack artwork](../docs/PACK_ARTWORK.md) |
| `draw-pack-icons.py` | Legacy Pillow fallback for packs without palette-managed artwork |

## Console Tools

| Tool | Purpose |
| --- | --- |
| [SoundType.ReleaseVerifier](SoundType.ReleaseVerifier/README.md) | Exercises local staging, file comparison, handoff, rollback and upgrade |
| `SoundType.PackValidator` | Validates folder packs, `.zip`, or `.soundpack` archives |
| `SoundType.MechvibesImporter` | Converts compatible Mechvibes folder packs into SoundType folder packs |

Run with the local SDK:

```powershell
.\.tools\dotnet\dotnet.exe run --project .\tools\SoundType.PackValidator\SoundType.PackValidator.csproj -- .\assets\packs\Freesound-Gate13Actions
.\.tools\dotnet\dotnet.exe run --project .\tools\SoundType.MechvibesImporter\SoundType.MechvibesImporter.csproj -- C:\source\pack .\dist\ConvertedPack
```

Only redistribute third-party converted packs when their original license allows it.

`publish-portable.ps1` leaves a direct local launch target at `artifacts\publish\SoundType\SoundType.exe` and also writes the release zip plus checksum beside it.
The executable is the only file at the release root; dependencies, assets, and
guides are grouped into `App`, `Assets`, and `Documentation` folders.
