"""Audit recent keyboard packs for copied audio and describe their sound balance.

Requires NumPy and SciPy. Run from any directory; paths resolve against the repo.
Waveform correlation finds gain/polarity/time-offset copies, not perceptual equivalence.
Frequency/energy summaries assist listening checks; they cannot replace them.
"""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[1]
RECENT = ['BigSoundBank-RaspberryPi', 'OpenGameArt-OrbitTypewriter',
          'BigSoundBank-HermesPrecisa305', 'Freesound-AppleALPSOrange',
          'Freesound-ApplePro', 'Freesound-LeopoldFC660M']


def read(path):
    rate, samples = wavfile.read(path)
    if samples.dtype != np.int16 or rate != 44100:
        raise ValueError(f'Expected curated PCM16/44.1 kHz audio: {path}')
    x = samples.astype(float) / 32768
    if x.ndim == 2:
        x = x.mean(axis=1)
    x -= x.mean()
    if not np.all(np.isfinite(x)) or np.max(np.abs(x)) < .01:
        raise ValueError(f'Empty or inaudible audio: {path}')
    return x


def describe(x):
    frequencies, power = signal.welch(x, 44100, nperseg=min(2048, len(x)))
    energy = np.cumsum(x * x) / np.sum(x * x)
    return [len(x) / 44.1,
            (np.searchsorted(energy, .95) - np.searchsorted(energy, .05)) / 44.1,
            np.sum(frequencies * power) / power.sum(),
            power[frequencies > 4000].sum() / power.sum()]


def audit(folders):
    sounds = []
    summaries = []
    for folder in folders:
        directory = ROOT / 'assets/packs' / folder
        metadata = json.loads((directory / 'pack.json').read_text(encoding='utf-8'))
        normal = []
        files = sorted(set(path for group in metadata['groups'].values() for path in group))
        for relative in files:
            path = directory / relative
            x = read(path)
            sounds.append((folder, relative, x, hashlib.sha256(path.read_bytes()).hexdigest()))
            if relative in metadata['groups']['normal']:
                normal.append(describe(x))
        values = np.median(normal, axis=0)
        summaries.append(dict(pack=metadata['name'], normal_samples=len(normal),
            median_duration_ms=round(values[0], 2), median_energy_span_ms=round(values[1], 2),
            median_centroid_hz=round(values[2], 1), energy_above_4khz_percent=round(values[3] * 100, 1)))

    copies = []
    closest = dict(correlation=0)
    comparisons = 0
    for i, (folder, relative, x, digest) in enumerate(sounds):
        for other_folder, other_relative, y, other_digest in sounds[i + 1:]:
            if folder == other_folder:
                continue
            comparisons += 1
            correlation = float(np.max(np.abs(signal.correlate(x, y, method='fft')))
                                / np.sqrt(np.sum(x * x) * np.sum(y * y)))
            pair = dict(first=f'{folder}/{relative}', second=f'{other_folder}/{other_relative}',
                        correlation=round(correlation, 6))
            if correlation > closest['correlation']:
                closest = pair
            if digest == other_digest or correlation >= .98:
                copies.append(pair)
    return dict(packs=summaries, samples_checked=len(sounds), cross_pack_comparisons=comparisons,
                copied_audio=copies, highest_waveform_correlation=closest,
                limitation='Distinct waveforms do not guarantee perceptually distinct sounds; audition packs too.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folders', nargs='*', default=RECENT)
    parser.add_argument('--output', type=Path)
    args = parser.parse_args()
    report = audit(args.folders)
    output = json.dumps(report, indent=2) + '\n'
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(output, encoding='utf-8')
    print(output)
    raise SystemExit(1 if report['copied_audio'] else 0)
