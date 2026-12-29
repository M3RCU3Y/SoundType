# Sound Pack Sample Provenance

This document is a maintainer reference for where the bundled SoundType samples came from. It is intentionally based on the local source-of-truth files committed with each pack:

- `assets/packs/*/pack.json`
- `assets/packs/*/LICENSE`
- `assets/packs/*/SOURCE.txt`
- `assets/packs/*/SOURCE_README.txt`
- `assets/packs/*/SOURCE_CONFIG.json`
- `THIRD_PARTY_NOTICES.md`

When adding or replacing samples, update the pack-local source file first, then update this summary.

## Summary by Source Family

| Source family | Bundled folders | License in repo | Local proof files |
| --- | --- | --- | --- |
| KeyboardSounds Pro / kbsim | `assets/packs/KSP-*` | MIT | `pack.json`, `LICENSE` |
| Mechvibes | `assets/packs/Mechvibes-*` | MIT | `pack.json`, `LICENSE`, `SOURCE_CONFIG.json` |
| Freesound typewriter recordings | `assets/packs/Freesound-*` | CC0 1.0 | `pack.json`, `SOURCE.txt` |
| Chosic typewriter recording | `assets/packs/Chosic-TypewriterDesk` | Creative Commons CC0 Public Domain | `pack.json`, `SOURCE.txt` |
| OpenGameArt keyboard/typewriter sounds | `assets/packs/OGACherryKC1000`, `assets/packs/OpenGameArt-OrbitTypewriter` | CC0 | `pack.json`, `SOURCE_README.txt` or `SOURCE.txt` |
| SoundType Enter ding overlays | `assets/packs/SoundType-EnterDing` | CC0 sources and modeled bells for 01–20, generated effects for 21–24 | `pack.json`, `SOURCE.txt`, `SOUNDTYPE_BELLS_SOURCE.txt`, `THIRD_PARTY_NOTICES.md` |
| SoundType originals | `SoundType-WillowAir`, `SoundType-HearthDesktop`, `SoundType-MidnightMarble`, `SoundType-VioletSpark`, `SoundType-NightPress`, `SoundType-Linen` | Generated with OpenAI Sound, edited for the app | Each folder's `SOURCE.txt` and `pack.json` |

The six original packs contain 118 key effects. The four additional Enter effects are separate overlays. The pack names and descriptions describe intended timbres. They do not claim a physical machine was recorded. The category artwork and prompts are documented in [STUDIO_ARTWORK.md](STUDIO_ARTWORK.md).

See `SOURCE_EDITS.txt` under KSP-MXBrown, KSP-OperaGX and OGACherryKC1000 for the release correction and duplicate removals.

## Pack-by-Pack Provenance

| Folder | Pack name | Sample source | License / provenance note | Local files to inspect |
| --- | --- | --- | --- | --- |
| `Chosic-TypewriterDesk` | Typewriter Desk | Chosic download `https://www.chosic.com/download-audio/54458/` | Creative Commons CC0 Public Domain. The source recording was converted to mono 44.1 kHz WAV, filtered, segmented into one-shots, normalized, and faded for key playback. | `pack.json`, `SOURCE.txt` |
| `Freesound-CloseVintage` | Close Vintage Typewriter | Freesound sound `801118` by `nvmbky` | CC0 1.0. The source recording was converted to mono 44.1 kHz WAV, filtered, segmented into one-shots, normalized, and faded for key playback. | `pack.json`, `SOURCE.txt` |
| `Freesound-Gate13Actions` | Gate13 Typewriter Actions | Freesound sound `697389` by `Gate13` | CC0 1.0. The source recording was converted to mono 44.1 kHz WAV, filtered, segmented into one-shots, normalized, and faded for key playback. | `pack.json`, `SOURCE.txt` |
| `Freesound-OlivettiCollege` | Olivetti College | Freesound sound `770623` by `Spacekittycat` | CC0 1.0. The source recording was converted to mono 44.1 kHz WAV, filtered, segmented into compact key hits, normalized, and faded. | `pack.json`, `SOURCE.txt` |
| `Freesound-WW2Typewriter` | WW2 Typewriter | Freesound sound `164807` by `exterminat` | CC0 1.0. Slow and fast typing passes were cut into tight one-shots. | `pack.json`, `SOURCE.txt` |
| `KSP-Alpaca` | Alpaca Switches | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/alpaca`; license file names `https://github.com/tplai/kbsim` as the audio sample origin | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-GateronBlackInk` | Gateron Black Ink | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/gateron-black-ink`; license file names `https://github.com/tplai/kbsim` as the audio sample origin | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-GateronRedInk` | Gateron Red Ink | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/gateron-red-ink`; license file names `https://github.com/tplai/kbsim` as the audio sample origin | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-HolyPanda` | Holy Panda | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/holy-panda`; license file names `https://github.com/tplai/kbsim` as the audio sample origin | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-LogitechG915Brown` | Logitech G915 TKL Brown | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/logitech-g915-tkl-brown` | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-MXBlack` | Cherry MX Black | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/mx-black`; license file names `https://github.com/tplai/kbsim` as the audio sample origin | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-MXBlue` | Cherry MX Blue | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/mx-blue`; license file names `https://github.com/tplai/kbsim` as the audio sample origin | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-MXBrown` | Cherry MX Brown | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/mx-brown`; license file names `https://github.com/tplai/kbsim` as the audio sample origin | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-NKCream` | NovelKeys Cream | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/nk-cream` | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `KSP-OperaGX` | Opera GX Keyboard | KeyboardSounds Pro bundled profile `desktop/bundled-profiles/opera-gx` | MIT. Preserve the bundled `LICENSE`. | `pack.json`, `LICENSE` |
| `Mechvibes-CreamFullTravel` | Cream Full Travel | Mechvibes `src/audio/cream-travel` at commit `b7cb633`; original Mechvibes config preserved | MIT. Preserve `LICENSE` and `SOURCE_CONFIG.json`. | `pack.json`, `LICENSE`, `SOURCE_CONFIG.json` |
| `Mechvibes-TurquoiseFullTravel` | Turquoise Full Travel | Mechvibes `src/audio/turquoise` at commit `b7cb633`; original Mechvibes config preserved | MIT. Preserve `LICENSE` and `SOURCE_CONFIG.json`. | `pack.json`, `LICENSE`, `SOURCE_CONFIG.json` |
| `OGACherryKC1000` | Cherry KC 1000 Real Keys | OpenGameArt keyboard soundpack `https://opengameart.org/content/keyboard-soundpack-1-typing-and-single-keystrokes` by `unicaegames` | CC0. Source README says the asset includes human typing sounds, generated sounds, and 32 single keypress sounds; SoundType bundles the single keypress recordings. | `pack.json`, `SOURCE_README.txt` |
| `SoundType-EnterDing` | SoundType Enter Ding 01–20 | CC0 Freesound, BigSoundBank and OpenGameArt sources plus modeled rings | Details in [Enter Ding sources](ENTER_DING_SOURCE_NOTES.md). Converted to mono 44.1 kHz WAV, trimmed, filtered, mixed, normalized with limiter headroom, and faded for Enter overlays. The classic bell and typewriter-style variants keep longer residual ring tails; newer variants include `sd_0.wav`, `pleasing-bell.wav`, and `bell.wav`. | `pack.json`, `SOURCE.txt`, `THIRD_PARTY_NOTICES.md` |

## SoundType Enter Ding Source List

`assets/packs/SoundType-EnterDing/SOURCE.txt` lists these source recordings:

- `https://freesound.org/people/ramsamba/sounds/318687/`
- `https://freesound.org/s/318686/`
- `https://freesound.org/people/knufds/sounds/345955/`
- `https://freesound.org/people/MasterNavigator/sounds/444813/`
- `https://opengameart.org/content/point-bell`
- `https://opengameart.org/content/bell-dingschimes`
- `https://opengameart.org/content/pleasing-bell-sound-effect`
- `https://opengameart.org/content/correct-bell`

## September 2026 catalog additions

Four additional CC0 recordings supply 16 distinct extracted keypresses each:

| Folder | Recording | Author |
| --- | --- | --- |
| `Freesound-RoyalQuietDeLuxe` | https://freesound.org/people/videog/sounds/240839/ | videog |
| `Freesound-SmithCorona` | https://freesound.org/people/escritor1/sounds/455044/ | escritor1 |
| `Freesound-HHKBTopre` | https://freesound.org/people/grcekh/sounds/546164/ | grcekh |
| `Freesound-IBMModelF` | https://freesound.org/people/Fractal_/sounds/500430/ | Fractal_ |

These use the publicly available HQ MP3 previews, not lossless originals. Each
pack's `SOURCE.txt` records the source hash and exact excerpt times. Samples are
mono 44.1 kHz PCM16, high-pass filtered at 90 Hz, peak-normalized with headroom,
and faded at the edges. No existing catalog samples were reused. The recordings
do not identify individual keys, so special keys use the normal fallback.

Enter overlays 13 and 15 use a reception bell by domrodrig. Cycle bells
14 and 16 now use a spring transient and damped resonances modeled after
geraldfiebig's bicycle bell. No field audio remains in these two variants.
Their former background speech was easiest to hear at the end of the ring.
See the overlay pack's `SOURCE.txt` for URLs, timing and processing.
The offline remaster tool uses NumPy and the original v1.1.0 WAVs from Git.

See [Pack artwork](PACK_ARTWORK.md) for the sources of the current Blender illustrations and the history of earlier covers.

## October 2026 catalog additions

| Folder | Recording | Author | Included audio |
| --- | --- | --- | --- |
| `BigSoundBank-HermesPrecisa305` | https://bigsoundbank.com/typewriter-5-s2838.html | Joseph SARDIN | 16 keys, separately recorded spacebar and margin bell |
| `OpenGameArt-OrbitTypewriter` | https://opengameart.org/content/typewriter-sounds | Cassie-OrbitGames | Eight original typewriter press/release recordings |
| `Freesound-AppleALPSOrange` | https://freesound.org/people/robni7/sounds/680714/ | robni7 | 16 extracted Apple M0118 / ALPS SKCM Orange keys |
| `BigSoundBank-RaspberryPi` | https://bigsoundbank.com/slow-raspberry-keyboard-s1732.html | Joseph SARDIN | 16 extracted Raspberry Pi keyboard keys |

All four sources are CC0 1.0, verified on their source pages on 2026-10-02.
BigSoundBank is a new source family in the bundled catalog. BigSoundBank and
OpenGameArt use original WAV downloads; Freesound uses its public HQ MP3 preview.
Pack-local SOURCE.txt records download URLs, SHA256 hashes and exact excerpts.
Only the Hermes source identifies special keys; all other packs use normal fallback.
Samples are mono 44.1 kHz PCM16 with a 90 Hz high-pass, headroom and edge fades.
Raspberry Pi version 1.0.1 also uses a second-order 4.5 kHz low-pass to emphasize
its short plastic-key body; Orbit retains the bright, longer press/release recording.
Both preserve their source pitch. `tools/audit-pack-audio.py` checks the six newest
keyboard/typewriter packs for exact and gain/offset-equivalent cross-pack audio copies
and reports duration, energy span and frequency balance for comparison.

Enter overlay 20 is Hermes Margin Bell, from
https://bigsoundbank.com/typewriter-bell-s2844.html. Its additional low-pass,
decay and smooth gain envelope are recorded in HERMES_BELL_SOURCE.txt.
Rebuild these assets with `tools/curate-october-packs.py`; its SOURCES mapping
lists the inputs expected in `.external/october-catalog`.

## Distinct-switch collection (2026-10-02)

| Folder | Recording | Author | Included audio |
| --- | --- | --- | --- |
| `Freesound-StavClicky` | https://freesound.org/people/StavSounds/packs/42151/ | StavSounds | 18 separately uploaded clicky keypresses |
| `Freesound-StavTactile` | https://freesound.org/people/StavSounds/packs/42151/ | StavSounds | 13 separately uploaded tactile keypresses |
| `Freesound-UnicompBucklingSpring` | https://freesound.org/people/SamsterBirdies/sounds/489423/ | SamsterBirdies | 16 extracted keys |
| `Freesound-WhiteFoxHakoViolet` | https://freesound.org/people/grcekh/sounds/546167/ | grcekh | 16 extracted keys |
| `Freesound-MacBookPro2018` | https://freesound.org/people/khenshom/sounds/565645/ | khenshom | 16 extracted keys |
| `Freesound-BrotherTypewriter` | https://freesound.org/people/mlekoman/sounds/320571/ | mlekoman | 16 extracted keys |
| `Freesound-LeipzigTypewriter` | https://freesound.org/people/Garuda1982/sounds/608136/ | Garuda1982 | 16 extracted keys |
| `Freesound-OfficeTypewriter` | https://freesound.org/people/duck37fm/sounds/452675/ | duck37fm | 16 extracted keys |

All sources are CC0 1.0, verified on their source pages on 2026-10-02. Rebuild
with `tools/curate-distinct-packs.py` (inputs listed in its docstring). Within a
pack, any keystroke whose aligned waveform correlates >= 0.90 with one already
chosen is rejected, and clips that stay loud for more than 30 ms (carriage
returns, ratchets, bells) are skipped. Special keys use normal fallback.

### Switch-family additions (2026-10-03)

| Folder | Recording | Author | Included audio |
| --- | --- | --- | --- |
| `Freesound-KailhBoxJade` | https://freesound.org/people/el_boss/sounds/643558/ | el_boss | 16 extracted keys |
| `Freesound-GateronBabyKangaroo` | https://freesound.org/people/redpanda69/sounds/686168/ | redpanda69 | 16 extracted keys |
| `Freesound-LogitechK811` | https://freesound.org/people/SoundsLikeFoley/sounds/396304/ | SoundsLikeFoley | 16 extracted keys |
| `Freesound-TechnicsGatYellow` | https://freesound.org/people/zrrion/sounds/665075/ | zrrion | 16 extracted keys |
| `Freesound-IBMElectric85` | https://freesound.org/people/zrrion/sounds/586853/ | zrrion | 16 extracted keys |
| `Freesound-KeychronK7Pro` | https://freesound.org/people/bangcorrupt/sounds/833612/ | bangcorrupt | 16 extracted keys |
| `Freesound-Ikki68WSBrown` | https://freesound.org/people/Reina0613/sounds/709460/ | Reina0613 | 16 extracted keys |
| `Freesound-GloriousPanda` | https://freesound.org/people/quasifandango/sounds/581070/ | quasifandango | 16 extracted keys |

All CC0 1.0, verified on their source pages on 2026-10-03, cut by
`curate-distinct-packs.py`. Clips cut from typing are also rejected when the
next keystroke bleeds into the tail, and every key stays within 8 dB (either
way) of its pack's median level, measured as shipped (peak-normalized).
Each new pack's closest neighbour is no closer than existing pack pairs.

### Duplicate cleanup

`tools/audit-pack-duplicates.py` compares every bundled sample against every
other one (file hash plus aligned waveform correlation) and flags packs whose
average timbre is nearly identical. It found, and this change removed:

- `Mechvibes-MXBlackFullTravel`, `Mechvibes-MXBlueFullTravel`,
  `Mechvibes-MXBrownFullTravel`: byte-identical copies of `KSP-MXBlack`,
  `KSP-MXBlue` and `KSP-MXBrown`.
- `OpenGameArt-BMacTypewriter`: one sample copied into all four slots.
- Special-key or normal-group entries that repeated another sample in the same
  pack (Alpaca and G915 backspace, NK Cream shift, Gateron Black Ink key 4,
  four Opera GX keys, typewriter normal clips reused as space/enter/backspace,
  and the Enter Ding `normal/` copies of `enter/`).

`RetiredSoundPacks` hides the removed pack ids on installs that still have the
folders (portable updates only add files) and moves saved selections to the
surviving pack. `BuiltInPacks_NeverShipTheSameAudioFileTwice` blocks
byte-identical audio from coming back.

### Sound quality pass

`tools/audit-pack-quality.py` measures every sample as the app plays it and
flags clipping, start/end clicks, late attacks, noisy tails, crackle, DC offset
and keys far quieter than the rest of their pack. Fixes from the first pass:

- App loader: trims lead-in quieter than -30 dB of the peak (keeps 1 ms before
  the attack), adds 1 ms / 4 ms edge fades, and caps per-sample normalization
  gain at 0.95 peak. Before, pack normalization hard-clipped 16 louder samples
  (for example Cream backspace and eight Cherry KC 1000 keys), and Cherry
  KC 1000 keys started ~38 ms late because of room noise before the hit.
- Removed clips that caught the next keystroke, landed late, crackled or played
  8+ dB quieter than their pack: Chosic 23-25, 28, 29; Gate13 1, 7, 8, 10, 11,
  14, 15, 22, 24-26, 28-30; Apple ALPS 3; Apple Pro 8, 15; Close Vintage 26;
  HHKB 11; Leopold 4; Olivetti 23; WW2 31; Cherry KC 1000 8, 9, 11, 20, 25, 26;
  Orbit 2.
- Orbit keys 3-5 now start 3 ms before the type-bar strike (2 ms fade-in);
  they previously opened with up to 200 ms of key travel. Re-running
  `curate-october-packs.py` would restore the long versions.
- Royal Quiet De Luxe is re-cut by `curate-distinct-packs.py` with a 9 kHz
  low-pass and the overlap rules below; the old cut had overlapping strokes.
- New-pack curation also rejects clips whose loudest hit is not the first one,
  clips with crackle, keys over 25 ms late, and keys 8 dB under the pack median.
- NK Cream `tab.wav` +11 dB and `backspace.wav` -5 dB to match its other keys;
  G915 `space-release-3.wav` had its DC offset removed.
- Final release pass: NK Cream Tab also receives a second-order 12 kHz low-pass,
  removing sharp high-frequency spikes (audit crackle count 38 to 0) without
  changing its timing. First-30-ms RMS changes by approximately -0.025 dB;
  input/output hashes and edits are retained in its `SOURCE_EDITS.txt`.
- Apple Pro and Leopold removals are not encoded in `curate-studio-packs.py`;
  re-running it would bring those clips back.

The 1.2.0 listening pass covered all 24 Enter choices, the six new keyboards
and the clips flagged by the quality audit. Two cycle bells contained speech
under the strike. The new modeled rings remove it. Warm Carriage Bell now
layers brass over the original carriage transient, Felt Desk Bell starts
sooner, and the brightest line bells have a gentler high end. Random mode
benefits from individual gain trims. See [the remaster notes](ENTER_DING_SOURCE_NOTES.md).
Two release samples in Hearth Desktop and Midnight Marble received a final
34 ms fade to soften their tails.

The remaining 28 sample advisories concern short ticks, energy near the end
of short legacy recordings and 26–29 ms of initial key travel in three
G915 and MX Black samples. The in-app fade smooths endpoints. The audit
still reports these heuristics so future changes can be evaluated by ear.
There are no clipping, edge, crackle or DC offset flags and no duplicate
recordings in this build. Hardware latency is a separate manual check.

## Maintenance Notes

- Keep `THIRD_PARTY_NOTICES.md` user-facing and concise.
- Keep this file maintainer-facing and specific enough to answer "where did this bundled sample come from?"
- Do not rely only on this summary for licensing. The pack-local `LICENSE`, `SOURCE.txt`, `SOURCE_README.txt`, and `SOURCE_CONFIG.json` files are the stronger source of truth.
- If a pack is renamed, update both the folder name in this document and the corresponding `pack.json` entry.

## Second studio collection (2026-09-07)

- Apple Pro: BrodieSound, https://freesound.org/people/BrodieSound/sounds/349377/
- Leopold FC660M: stu556, https://freesound.org/people/stu556/sounds/450281/
- Velvet Handbell: Faranta, https://freesound.org/people/Faranta/sounds/448504/
- Glass Glockenspiel: hollandm, https://freesound.org/people/hollandm/sounds/693344/
- Quiet Singing Bowl: Monkay, https://freesound.org/people/Monkay/sounds/48325/

All five source pages identify CC0 1.0. We used the public HQ MP3 previews,
not the lossless originals. The keyboard packs contain 16 separately extracted
attacks each, with no pitch-shifted duplicates. Special keys use normal fallback.
The musical bells use low-pass filtering, headroom, smooth gain automation and
short fades to control the decay. Rebuild with `tools/curate-studio-packs.py`.
Exact excerpt times and input SHA256 values are in pack-local SOURCE.txt and
SoundType-EnterDing/MUSICAL_BELLS_SOURCE.txt. Faranta also credits
Zott820261006 and radwoc (Freesound pack 20825) for source recordings.
