# Enter Ding Sample Source Notes

This tracked maintainer note records where the Enter Ding samples in
`assets/packs/SoundType-EnterDing` came from, based on the local source-of-truth
files already in the repo.

## Local Files Checked

- `assets/packs/SoundType-EnterDing/pack.json`
- `assets/packs/SoundType-EnterDing/SOURCE.txt`
- `THIRD_PARTY_NOTICES.md`
- `docs/SAMPLE_PROVENANCE.md`

## Pack

- Pack id: `soundtype-enter-ding`
- Pack name: `SoundType Enter Ding`
- Version: `1.5.0`
- Local folder: `assets/packs/SoundType-EnterDing`
- Shipped groups:
  - `normal` and `enter`: reference `enter/ding-01.wav` through `enter/ding-20.wav`
  - individual groups: `ding-01` through `ding-20`

Each WAV is stored once in `enter/`; the groups share those paths. The app
exposes the twenty variants in Settings as:

- `ding-01`: Classic Typewriter Bell
- `ding-02`: Bright Margin Bell
- `ding-03`: Antique Return Bell
- `ding-04`: Warm Carriage Bell
- `ding-05`: Clean Line Bell
- `ding-06`: Tiny Line Bell
- `ding-07`: Reward Tap Bell
- `ding-08`: Golden Margin Bell
- `ding-09`: Pleasing Star Bell
- `ding-10`: Warm Desk Bell
- `ding-11`: Round Desk Bell
- `ding-12`: Deep Typewriter Bell
- `ding-13`: Reception Bell
- `ding-14`: Silver Cycle Bell
- `ding-15`: Felt Desk Bell
- `ding-16`: Soft Cycle Chime
- `ding-17`: Velvet Handbell
- `ding-18`: Glass Glockenspiel
- `ding-19`: Quiet Singing Bowl
- `ding-20`: Hermes Margin Bell

The added desk/cycle recordings are documented in `SOURCE.txt`; musical bells
retain URLs, hashes and excerpt times in `MUSICAL_BELLS_SOURCE.txt`. The original
Hermes recording and its edits are documented in `HERMES_BELL_SOURCE.txt`.

## Source Recordings Listed Locally

`assets/packs/SoundType-EnterDing/SOURCE.txt` lists these source recordings:

- `https://freesound.org/people/ramsamba/sounds/318687/`
  - Local note: `Typewriter Bell.wav`
- `https://freesound.org/s/318686/`
  - Local note: `Typewriter Carriage Return.wav`
- `https://freesound.org/people/knufds/sounds/345955/`
  - Local note: `Typewriter bell & carriage reset`
- `https://freesound.org/people/MasterNavigator/sounds/444813/`
  - Local note: `typewriter bell`
- `https://opengameart.org/content/point-bell`
- `https://opengameart.org/content/bell-dingschimes`
- `https://opengameart.org/content/pleasing-bell-sound-effect`
  - Local note: `pleasing-bell.wav`
- `https://opengameart.org/content/correct-bell`
  - Local note: `bell.wav`

The newer variants are processed from OpenGameArt downloads plus derivatives of
the classic typewriter bell:

- `sd_0.wav`
- `pleasing-bell.wav`
- `bell.wav`

## License / Provenance Note

The local pack metadata says:

- `license`: `Processed CC0 source recordings. See SOURCE.txt and THIRD_PARTY_NOTICES.md.`

The local `SOURCE.txt` says:

- License: Creative Commons 0 / public domain source recordings.

`THIRD_PARTY_NOTICES.md` also records the same Enter Ding source links and says
the bundled WAV files are trimmed, filtered, mixed, and normalized derivatives
for low-latency playback. The classic typewriter bell derivative keeps a longer
residual tail so it can decay naturally instead of cutting off after the initial
strike.

## Processing Note

The local source note says the source recordings were:

- converted to mono 44.1 kHz 16-bit WAV
- trimmed for short Enter overlays
- high/low-pass filtered
- lightly mixed with a typewriter carriage transient
- normalized with limiter headroom
- faded in/out to avoid clicks, crackle, clipping, repeated-tail buildup, or
  harsh ringing

## Confidence

This document is based on local repository records, not a fresh web re-check of
each source page. The repo-local attribution trail is internally consistent:
`pack.json`, `SOURCE.txt`, `THIRD_PARTY_NOTICES.md`, and
`docs/SAMPLE_PROVENANCE.md` all point to the same provenance story.
