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
- MX Black Full Travel
- MX Brown Full Travel
- MX Blue Full Travel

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

## OpenGameArt Mechanical Typewriter Tap

Source: https://opengameart.org/content/mechanical-sounds

Author: BMacZero

License: CC0

SoundType bundles the short typewriter tap from this set as `assets/packs/OpenGameArt-BMacTypewriter`. CC0 does not require attribution, but the source is recorded here for provenance.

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
- https://freesound.org/people/geraldfiebig/sounds/323130/ (Silver Cycle Bell and Soft Cycle Chime)

License: Creative Commons 0 / public domain on the source pages. The bundled WAV files are trimmed, filtered, mixed, normalized, and shaped with post-attack monotonic fades for low-latency app playback. The classic typewriter bell derivative keeps a longer residual ring tail with a steady decay, and the deep typewriter bell derivative is pitched and filtered lower so it is distinct from the classic bell.
