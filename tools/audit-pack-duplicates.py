"""Find duplicated or near-identical samples across the bundled sound packs.

Requires numpy and ffmpeg. Run from the repo root:

    python tools/audit-pack-duplicates.py [--threshold 0.92] [--packs-dir assets/packs]

Reports, in order of severity:
  1. Byte-identical files (copied WAVs).
  2. Samples whose waveforms match after alignment and gain normalisation
     (the same recording re-trimmed, re-encoded or turned up/down).
  3. Pack pairs whose timbre profiles are close enough to warrant listening.

Exits non-zero for missing samples, cross-pack duplicates, or near-exact
copies within a pack (>= 0.99). Lower same-pack matches are advisory:
some switch packs intentionally include small pitch variations.
"""
import argparse
import hashlib
import json
import sys
from collections import defaultdict
from itertools import combinations
from pathlib import Path

import numpy as np

from pack_audio import RATE, read_audio

WINDOW = int(RATE * 0.35)  # compare the first 350 ms after onset
BANDS = 48
SAME_PACK_COPY = 0.99


def decode(path):
    x = read_audio(path)
    if x.size == 0:
        raise ValueError(f'Empty sample: {path}')
    peak = np.max(np.abs(x))
    onset = int(np.flatnonzero(np.abs(x) >= peak * 0.1)[0]) if peak > 0 else 0
    x = x[max(0, onset - 64):][:WINDOW]
    x = np.pad(x, (0, WINDOW - x.size))
    return x - x.mean()


def band_profile(x):
    spectrum = np.abs(np.fft.rfft(x * np.hanning(x.size))) + 1e-9
    edges = np.geomspace(1, spectrum.size - 1, BANDS + 1).astype(int)
    bands = np.array([spectrum[a:max(b, a + 1)].mean() for a, b in zip(edges[:-1], edges[1:])])
    db = 20 * np.log10(bands)
    return db - db.mean()


def xcorr_peak(fa, fb):
    # Original 48 kHz ticks may be only a fraction of a 44.1 kHz frame
    # apart after conversion. Interpolate their correlation at 4x rate.
    product = fa * np.conj(fb)
    product[-1] *= 0.5  # Nyquist now has a negative-frequency counterpart.
    corr = np.fft.irfft(product, n=8 * WINDOW)
    return float(np.max(np.abs(corr)) * 4)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--packs-dir', default='assets/packs')
    parser.add_argument('--threshold', type=float, default=0.92,
                        help='cross-pack copy and same-pack advisory threshold')
    parser.add_argument('--pack-distance', type=float, default=2.0,
                        help='mean band-profile dB distance below which two packs are flagged')
    args = parser.parse_args()

    samples = []  # (pack, rel, bytes_hash, unit-energy FFT)
    pack_profiles = defaultdict(list)
    missing = 0
    for pack_dir in sorted(p for p in Path(args.packs_dir).iterdir() if (p / 'pack.json').exists()):
        meta = json.loads((pack_dir / 'pack.json').read_text(encoding='utf-8-sig'))
        groups = meta['groups']
        for rel in sorted({file for files in groups.values() for file in files}):
            path = pack_dir / rel
            if not path.exists():
                print(f'MISSING  {pack_dir.name}/{rel}')
                missing += 1
                continue
            audio = decode(path)
            norm = np.sqrt(np.sum(audio * audio))
            if norm == 0:
                raise ValueError(f'Silent sample: {path}')
            fft = np.fft.rfft(audio / norm, n=2 * WINDOW).astype(np.complex64)
            samples.append((pack_dir.name, rel, hashlib.sha256(path.read_bytes()).hexdigest(), fft))
            if rel in groups.get('normal', []):
                pack_profiles[pack_dir.name].append(band_profile(audio))

    cross_dupes = 0
    within_dupes = 0
    by_hash = defaultdict(list)
    for s in samples:
        by_hash[s[2]].append(f'{s[0]}/{s[1]}')
    for names in by_hash.values():
        if len(names) > 1:
            packs = {n.split('/')[0] for n in names}
            cross_dupes += len(packs) > 1
            within_dupes += len(packs) < len(names)
            print(f'IDENTICAL FILE  {"  ==  ".join(names)}')

    if not samples:
        print('No samples found.')
        return 1

    # The sum of magnitude products bounds the correlation at any offset.
    # Unlike comparing timbre, this cannot skip copies with different lead-ins.
    magnitudes = np.stack([np.abs(s[3]) for s in samples])
    magnitudes[:, [0, -1]] /= np.sqrt(2)
    bounds = (magnitudes @ magnitudes.T) / WINDOW
    for i, j in combinations(range(len(samples)), 2):
        a, b = samples[i], samples[j]
        if a[2] == b[2]:
            continue
        if bounds[i, j] + 1e-5 < min(args.threshold, SAME_PACK_COPY):
            continue
        score = xcorr_peak(a[3], b[3])
        if a[0] != b[0] and score >= args.threshold:
            scope = 'CROSS-PACK COPY'
            cross_dupes += 1
        elif a[0] == b[0] and score >= SAME_PACK_COPY:
            scope = 'WITHIN-PACK COPY'
            within_dupes += 1
        elif score >= args.threshold:
            scope = 'SIMILAR KEYS'
        else:
            continue
        print(f'{scope} {score:.3f}  {a[0]}/{a[1]}  ~  {b[0]}/{b[1]}')

    means = {k: np.mean(v, axis=0) for k, v in pack_profiles.items() if v}
    close = []
    for a, b in combinations(sorted(means), 2):
        d = float(np.mean(np.abs(means[a] - means[b])))
        if d < args.pack_distance:
            close.append((d, a, b))
    for d, a, b in sorted(close):
        print(f'SIMILAR PACKS {d:.2f} dB  {a}  ~  {b}')

    print(f'\n{len(samples)} samples checked, {cross_dupes} cross-pack duplicates, '
          f'{within_dupes} within-pack duplicates, {len(close)} similar pack pairs.')
    return 1 if missing or cross_dupes or within_dupes else 0


if __name__ == '__main__':
    sys.exit(main())
