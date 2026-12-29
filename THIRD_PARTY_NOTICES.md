# Third-Party Notices

SoundType includes original SoundType assets plus selected third-party sound profiles with permissive licenses.

## KeyboardSounds Pro

Source: https://github.com/keyboard-sounds/keyboardsounds-pro

KeyboardSounds Pro is licensed under the MIT License.

SoundType uses KeyboardSounds Pro as visual inspiration for the refreshed desktop layout and adapts its MIT-licensed audio architecture ideas into native C# implementations, including preloaded audio buffers, overlapping playback, 10-band equalization, key-position/random pan, and waveform previews.

SoundType also includes selected bundled keyboard sound profiles whose profile folders include MIT/kbsim license notices:

- Alpaca
- Gateron Black Ink
- Gateron Red Ink
- Holy Panda
- Cherry MX Black
- Cherry MX Blue
- Cherry MX Brown
- NovelKeys Cream
- Logitech G915 TKL Brown
- Opera GX

The copied profile folders in `assets/packs/KSP-*` preserve their upstream license file. The original copyright belongs to the upstream authors named in those license files.

## Mechvibes

Source: https://github.com/hainguyents13/mechvibes

Mechvibes is licensed under the MIT License.

SoundType includes selected full-travel keyboard sound profiles from `src/audio`:

- Turquoise Full Travel
- Cream Full Travel

The copied profile folders in `assets/packs/Mechvibes-*` preserve the upstream MIT license and source `config.json` as `SOURCE_CONFIG.json`.

## Freesound Typewriter Recordings

Source: https://freesound.org

License: Creative Commons 0 on each source page.

SoundType includes curated CC0 typewriter packs from these Freesound recordings:

- `assets/packs/Freesound-WW2Typewriter` from https://freesound.org/people/exterminat/sounds/164807/
- `assets/packs/Freesound-CloseVintage` from https://freesound.org/people/nvmbky/sounds/801118/
- `assets/packs/Freesound-OlivettiCollege` from https://freesound.org/people/Spacekittycat/sounds/770623/
- `assets/packs/Freesound-Gate13Actions` from https://freesound.org/people/Gate13/sounds/697389/

Each pack includes `SOURCE.txt`. Long recordings were segmented into short one-shot samples with fade-out headroom for low-latency overlapping playback.

## Chosic Typewriter Sound

Source: https://www.chosic.com/download-audio/54458/

License: Creative Commons CC0 Public Domain as stated on the Chosic page.

SoundType bundles this recording as `assets/packs/Chosic-TypewriterDesk` after one-shot segmentation.

## OpenGameArt Keyboard Soundpack #1

Source: https://opengameart.org/content/keyboard-soundpack-1-typing-and-single-keystrokes

Author: unicaegames

License: CC0

SoundType bundles the single-key Cherry KC 1000 recordings as `assets/packs/OGACherryKC1000`.

## Additional CC0 keyboard and typewriter recordings

- Royal Quiet De Luxe by videog: https://freesound.org/people/videog/sounds/240839/
- Smith Corona by escritor1: https://freesound.org/people/escritor1/sounds/455044/
- HHKB Topre by grcekh: https://freesound.org/people/grcekh/sounds/546164/
- IBM Model F XT by Fractal_: https://freesound.org/people/Fractal_/sounds/500430/

License: CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/).
SoundType extracts individual keypresses from the HQ previews and converts,
filters, normalizes and fades them. Pack-local SOURCE.txt files retain details.
Generated pack illustrations are not official manufacturer logos.

## SoundType Enter Ding Sources

SoundType bundles processed short Enter ding overlays as `assets/packs/SoundType-EnterDing`.

Sources:

- https://freesound.org/people/ramsamba/sounds/318687/
- https://freesound.org/s/318686/
- https://freesound.org/people/knufds/sounds/345955/
- https://freesound.org/people/MasterNavigator/sounds/444813/
- https://opengameart.org/content/point-bell
- https://opengameart.org/content/bell-dingschimes
- https://opengameart.org/content/pleasing-bell-sound-effect
- https://opengameart.org/content/correct-bell
- https://freesound.org/people/domrodrig/sounds/116779/ (Reception Bell and Felt Desk Bell)
- https://freesound.org/people/geraldfiebig/sounds/323130/ (acoustic reference for the modeled Silver Cycle Bell and Soft Cycle Chime)

License: Creative Commons 0 / public domain on the source pages. The bundled WAV files are trimmed, filtered, mixed, normalized, and shaped with post-attack monotonic fades for low-latency app playback. The two cycle bells recreate the metal resonances without the field recording. Warm Carriage Bell combines a short CC0 carriage sound with a modeled bell. The classic typewriter bell derivative keeps a longer residual ring tail with a steady decay, and the deep typewriter bell derivative is pitched and filtered lower so it is distinct from the classic bell.

## Additional CC0 studio recordings

Apple Pro by BrodieSound: https://freesound.org/people/BrodieSound/sounds/349377/
Leopold FC660M by stu556: https://freesound.org/people/stu556/sounds/450281/
Velvet Handbell by Faranta: https://freesound.org/people/Faranta/sounds/448504/
Glass Glockenspiel by hollandm: https://freesound.org/people/hollandm/sounds/693344/
Quiet Singing Bowl by Monkay: https://freesound.org/people/Monkay/sounds/48325/

CC0 1.0: https://creativecommons.org/publicdomain/zero/1.0/
Processed from public HQ MP3 previews. Pack-local source files document edits.
Faranta credits Zott820261006 and radwoc (Freesound pack 20825).

## SoundType original effects

Willow Air, Hearth Desktop, Midnight Marble, Violet Spark, Night Press and Linen Typewriter contain original generated effects made with OpenAI Sound. Brass Plunger, Porcelain Drop, Crystal Tick and Amber Bell (Enter overlays 21–24) use the same source method. The CC0 notices for the earlier bells apply only to those recordings. Source take identifiers and editing notes appear in each original pack's SOURCE.txt and SoundType-EnterDing/SOUNDTYPE_BELLS_SOURCE.txt.

## October 2026 CC0 collection

- Hermes Precisa 305 by Joseph SARDIN / BigSoundBank: https://bigsoundbank.com/typewriter-5-s2838.html
- Hermes spacebar: https://bigsoundbank.com/typewriter-space-s2843.html
- Hermes margin bell (also Enter overlay 20): https://bigsoundbank.com/typewriter-bell-s2844.html
- Raspberry Pi keyboard by Joseph SARDIN / BigSoundBank: https://bigsoundbank.com/slow-raspberry-keyboard-s1732.html
- Orbit Typewriter by Cassie-OrbitGames: https://opengameart.org/content/typewriter-sounds
- Apple M0118 / ALPS SKCM Orange by robni7: https://freesound.org/people/robni7/sounds/680714/

CC0 1.0: https://creativecommons.org/publicdomain/zero/1.0/
BigSoundBank and OpenGameArt samples use original WAV downloads; the ALPS
recording uses its public HQ MP3 preview. Converted, trimmed, filtered,
normalized and faded for playback. Each pack records exact excerpts and source
hashes in SOURCE.txt; overlay 20 uses HERMES_BELL_SOURCE.txt. SoundType packs use original, stylized Blender illustrations. See
https://github.com/M3RCU3Y/SoundType/blob/main/docs/PACK_ARTWORK.md for the models and credits.

## Distinct-switch CC0 collection

- StavSounds Clicky and StavSounds Tactile by StavSounds: https://freesound.org/people/StavSounds/packs/42151/
- Unicomp Buckling Spring by SamsterBirdies: https://freesound.org/people/SamsterBirdies/sounds/489423/
- WhiteFox Hako Violet by grcekh: https://freesound.org/people/grcekh/sounds/546167/
- MacBook Pro 2018 by khenshom: https://freesound.org/people/khenshom/sounds/565645/
- Brother Typewriter by mlekoman: https://freesound.org/people/mlekoman/sounds/320571/
- Leipzig Typewriter by Garuda1982: https://freesound.org/people/Garuda1982/sounds/608136/
- Old Office Typewriter by duck37fm: https://freesound.org/people/duck37fm/sounds/452675/
- Kailh Box Jade by el_boss: https://freesound.org/people/el_boss/sounds/643558/
- Gateron Baby Kangaroo by redpanda69: https://freesound.org/people/redpanda69/sounds/686168/
- Logitech K811 by SoundsLikeFoley: https://freesound.org/people/SoundsLikeFoley/sounds/396304/
- Technics Gat Yellow by zrrion: https://freesound.org/people/zrrion/sounds/665075/
- IBM Electric 85 by zrrion: https://freesound.org/people/zrrion/sounds/586853/
- Keychron K7 Pro by bangcorrupt: https://freesound.org/people/bangcorrupt/sounds/833612/
- ikki68 Aurora by Reina0613: https://freesound.org/people/Reina0613/sounds/709460/
- Glorious Panda by quasifandango: https://freesound.org/people/quasifandango/sounds/581070/

CC0 1.0: https://creativecommons.org/publicdomain/zero/1.0/
StavSounds samples are separately uploaded keypresses; the others are excerpts
of public HQ MP3 previews. Converted, trimmed, filtered, normalized and faded
for playback. Each pack's SOURCE.txt records source hashes and exact excerpts.
Pack illustrations are procedural drawings from tools/draw-pack-icons.py.
