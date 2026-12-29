# Enter Ding source notes

SoundType uses the hidden `soundtype-enter-ding` pack, version `1.6.1`.
Settings offers 24 named sounds and **Random**. The `normal`, `enter`
and individual `ding-NN` groups reference the same WAV files in the
[pack folder](../assets/packs/SoundType-EnterDing). The loader reuses the
decoded audio across those groups.

| ID | Name | Source |
| --- | --- | --- |
| 01 | Classic Typewriter Bell | CC0 typewriter |
| 02 | Bright Margin Bell | CC0 typewriter |
| 03 | Antique Return Bell | CC0 typewriter |
| 04 | Warm Carriage Bell | CC0 carriage movement and modeled brass |
| 05 | Clean Line Bell | CC0 bell |
| 06 | Tiny Line Bell | CC0 bell |
| 07 | Reward Tap Bell | CC0 bell |
| 08 | Golden Margin Bell | CC0 bell |
| 09 | Pleasing Star Bell | CC0 bell |
| 10 | Warm Desk Bell | CC0 bell |
| 11 | Round Desk Bell | CC0 bell |
| 12 | Deep Typewriter Bell | CC0 typewriter |
| 13 | Reception Bell | domrodrig |
| 14 | Silver Cycle Bell | Modeled after geraldfiebig’s recording |
| 15 | Felt Desk Bell | domrodrig |
| 16 | Soft Cycle Chime | Modeled after geraldfiebig’s recording |
| 17 | Velvet Handbell | Faranta |
| 18 | Glass Glockenspiel | hollandm |
| 19 | Quiet Singing Bowl | Monkay |
| 20 | Hermes Margin Bell | Joseph SARDIN |
| 21 | Brass Plunger | SoundType original, OpenAI Sound |
| 22 | Porcelain Drop | SoundType original, OpenAI Sound |
| 23 | Crystal Tick | SoundType original, OpenAI Sound |
| 24 | Amber Bell | SoundType original, OpenAI Sound |

## December 2026 listening pass

The earlier cycle bell extracts included a nearby conversation during the
decay. Both now use a synthesized mechanical strike and individually damped
metal resonances based on the CC0 reference’s spectrum. No recorded samples
are present in either effect. The soft version uses a lower pitch and a
shorter ring. The carriage bell keeps the original latch under a new brass
ring and the felt bell loses 55 ms of room sound at the start.

A treble rolloff softens Clean Line and Tiny Line. Per-bell trims reduce
loudness jumps in Random mode. The app still uses the same settings keys
and one Enter volume control. The entire pass is offline and adds no work
to a keystroke.

Run from the repository root with NumPy and Git tag `v1.1.0` available.

```powershell
python tools/bell_finishing.py --out-dir artifacts/bell-comparison
```

Compare those 13 outputs to the same filenames in the pack. The tool reads
the earlier version directly from Git so re-running it will not compound
edits. The original input credits, timestamps and key output hashes are in
[SOURCE.txt](../assets/packs/SoundType-EnterDing/SOURCE.txt). See also the
[musical bells](../assets/packs/SoundType-EnterDing/MUSICAL_BELLS_SOURCE.txt),
[Hermes bell](../assets/packs/SoundType-EnterDing/HERMES_BELL_SOURCE.txt),
[SoundType originals](../assets/packs/SoundType-EnterDing/SOUNDTYPE_BELLS_SOURCE.txt)
and [third-party notices](../THIRD_PARTY_NOTICES.md).
