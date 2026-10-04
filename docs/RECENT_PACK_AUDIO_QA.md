# Recent pack audio QA — 2026-10-02

Fixed a preview race: the UI used to commit the selected pack before its audio
finished loading, so an immediate preview could play the previous active pack.
Activation now commits after loading, concurrent requests for the same pack await
one task, and stale loads cannot replace a newer selection. Explicit preview
requests include the pack ID. Missing or evicted explicitly requested packs no
longer fall back to another pack's audio.

Raspberry Pi 1.0.1 retains its original recording and pitch, with a second-order
4.5 kHz low-pass to soften the high click and emphasize its short plastic-key body.
Orbit retains its longer, bright press/release gestures. Other recent packs retain
their independent source recordings; all original URLs, hashes and excerpt times
remain in each pack's SOURCE.txt.

`tools/audit-pack-audio.py` examined 90 samples from the six recent keyboard/typewriter
packs, making 3,344 cross-pack waveform comparisons. No exact or gain/polarity/time
offset copies were found at the 0.98 correlation threshold. The highest correlation
was 0.664 (an ALPS Orange/Apple Pro pair).

Normal-key medians from the shipped PCM16 assets:

| Pack | Keys | 5–95% energy span | Spectral centroid | Energy above 4 kHz |
| --- | ---: | ---: | ---: | ---: |
| Raspberry Pi | 16 | 14.86 ms | 1,453 Hz | 11.0% |
| Orbit Typewriter | 8 | 224.55 ms | 5,445 Hz | 76.7% |
| Hermes Precisa 305 | 16 | 4.71 ms | 5,697 Hz | 75.4% |
| Apple ALPS Orange | 16 | 75.39 ms | 1,604 Hz | 6.2% |
| Apple Pro | 16 | 54.76 ms | 2,725 Hz | 16.3% |
| Leopold FC660M | 16 | 48.44 ms | 4,654 Hz | 44.4% |

These measurements show waveform/timing/frequency differences, not a guarantee
that every listener perceives every pair as distinct. Native listening checks
remain in QA_CHECKLIST.md. No listening-only result is claimed here.

Validation: Debug build completed with no warnings or errors; all 200 tests passed.
New regressions exercise missing/evicted pack previews and route all six real
packs through the audio engine, compare output with the requested decoded samples,
and verify different output fingerprints while retaining the active keyboard pack.
The machine-readable local report is `artifacts/audio-qa/recent-pack-audit.json`.

Reproduce the audit with Python plus NumPy/SciPy:

```powershell
python tools/audit-pack-audio.py --output artifacts/audio-qa/recent-pack-audit.json
```
