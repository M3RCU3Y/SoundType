"""Find duplicated or near-identical samples across the bundled sound packs.

Requires numpy and ffmpeg. Run from the repo root:

    python tools/audit-pack-duplicates.py [--threshold 0.92] [--packs-dir assets/packs]

Reports, in order of severity:
  1. Byte-identical files (copied WAVs).
  2. Samples whose waveforms match after alignment and gain normalisation
     (the same recording re-trimmed, re-encoded or turned up/down).
  3. Pack pairs whose overall timbre profile is very close, so they would
     sound like the same keyboard to a listener.

Exits non-zero when any cross-pack duplicate (1 or 2) is found.
"""
import argparse
import hashlib
import json
import subprocess
import sys
from collections import defaultdict
from itertools import combinations
from pathlib import Path

import numpy as np

RATE = 22050
WINDOW = int(RATE * 0.35)  # compare the first 350 ms after onset
BANDS = 48


def decode(path):
    out = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-f', 'f32le',
                          '-ac', '1', '-ar', str(RATE), '-'], capture_output=True, check=True)
    x = np.frombuffer(out.stdout, dtype='<f4').astype(np.float64)
    if x.size == 0:
        return x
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


def xcorr_peak(a, b, fa, fb):
    n = fa.size
    corr = np.fft.irfft(fa * np.conj(fb), n=(n - 1) * 2)
    denom = np.linalg.norm(a) * np.linalg.norm(b)
    return float(np.max(np.abs(corr)) / denom) if denom > 0 else 0.0


def pack_files(pack_dir):
    meta = json.loads((pack_dir / 'pack.json').read_text(encoding='utf-8-sig'))
    files = set()
    for items in (meta.get('groups') or {}).values():
        files.update(items)
    return sorted(files)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--packs-dir', default='assets/packs')
    parser.add_argument('--threshold', type=float, default=0.92,
                        help='normalised cross-correlation that counts as the same recording')
    parser.add_argument('--pack-distance', type=float, default=2.0,
                        help='mean band-profile dB distance below which two packs are flagged')
    args = parser.parse_args()

    samples = []  # (pack, rel, bytes_hash, wave, fft, profile)
    for pack_dir in sorted(p for p in Path(args.packs_dir).iterdir() if (p / 'pack.json').exists()):
        for rel in pack_files(pack_dir):
            path = pack_dir / rel
            if not path.exists():
                print(f'MISSING  {pack_dir.name}/{rel}')
                continue
            wave = decode(path)
            fft = np.fft.rfft(np.pad(wave, (0, WINDOW)))
            samples.append((pack_dir.name, rel, hashlib.sha256(path.read_bytes()).hexdigest(),
                            wave, fft, band_profile(wave)))

    cross_dupes = 0
    by_hash = defaultdict(list)
    for s in samples:
        by_hash[s[2]].append(f'{s[0]}/{s[1]}')
    for names in by_hash.values():
        if len(names) > 1:
            packs = {n.split('/')[0] for n in names}
            cross_dupes += len(packs) > 1
            print(f'IDENTICAL FILE  {"  ==  ".join(names)}')

    profiles = np.array([s[5] for s in samples])
    for i, j in combinations(range(len(samples)), 2):
        a, b = samples[i], samples[j]
        if a[2] == b[2]:
            continue
        # Cheap timbre prefilter before the cross-correlation.
        if np.mean(np.abs(profiles[i] - profiles[j])) > 6.0:
            continue
        score = xcorr_peak(a[3], b[3], a[4], b[4])
        if score >= args.threshold:
            scope = 'CROSS-PACK' if a[0] != b[0] else 'same pack '
            cross_dupes += a[0] != b[0]
            print(f'{scope} SAME RECORDING {score:.3f}  {a[0]}/{a[1]}  ~  {b[0]}/{b[1]}')

    pack_profiles = defaultdict(list)
    for s in samples:
        if '/normal/' in f'/{s[1]}' or s[1].startswith('normal'):
            pack_profiles[s[0]].append(s[5])
    means = {k: np.mean(v, axis=0) for k, v in pack_profiles.items() if v}
    close = []
    for a, b in combinations(sorted(means), 2):
        d = float(np.mean(np.abs(means[a] - means[b])))
        if d < args.pack_distance:
            close.append((d, a, b))
    for d, a, b in sorted(close):
        print(f'SIMILAR PACKS {d:.2f} dB  {a}  ~  {b}')

    print(f'\n{len(samples)} samples checked, {cross_dupes} cross-pack duplicates, '
          f'{len(close)} similar pack pairs.')
    return 1 if cross_dupes else 0


if __name__ == '__main__':
    sys.exit(main())
