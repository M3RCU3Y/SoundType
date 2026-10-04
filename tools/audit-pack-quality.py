"""Flag samples that would sound scratchy, clicky, clipped, late or out of level.

Requires numpy and ffmpeg. Run from the repo root:

    python tools/audit-pack-quality.py [--packs-dir assets/packs] [--verbose]

Samples are measured as the app plays them (after load-time trimming and fades).
Per sample it measures:
  clip      runs of 3+ samples at full scale (audible distortion)
  edge      abrupt first/last sample (a click when playback starts or stops)
  lead      silence before the attack (feels laggy when typing)
  hiss      noise floor in the tail relative to the peak
  crackle   isolated sample-to-sample jumps after the attack (pops/scratches)
  dc        DC offset
Per pack it flags samples far louder or quieter than the pack median.
Exits non-zero when any sample fails.
"""
import argparse
import json
import subprocess
import sys
from pathlib import Path

import numpy as np

RATE = 44100


def decode(path):
    out = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-f', 'f32le', '-ac', '1',
                          '-ar', str(RATE), '-'], capture_output=True, check=True).stdout
    return np.frombuffer(out, dtype='<f4').astype(np.float64)


def as_played(x):
    """Mirror SoundPackAudioProcessor: silence trim, -30 dB lead-in trim with 1 ms pre-roll, edge fades."""
    loud = np.flatnonzero(np.abs(x) >= .003)
    if not loud.size:
        return x[:0]
    x = x[loud[0]:np.flatnonzero(np.abs(x) >= .0005)[-1] + 1]
    first = np.flatnonzero(np.abs(x) >= np.max(np.abs(x)) * .03)[0]
    x = x[max(0, first - 44):].copy()
    fade_in, fade_out = min(44, x.size // 4), min(176, x.size // 4)
    x[:fade_in] *= np.arange(1, fade_in + 1) / (fade_in + 1)
    if fade_out:
        x[-fade_out:] *= np.arange(fade_out)[::-1] / fade_out
    return x


def db(value):
    return 20 * np.log10(max(value, 1e-9))


def measure(x):
    peak = float(np.max(np.abs(x))) if x.size else 0.0
    m = {'dur_ms': x.size / RATE * 1000, 'peak_db': db(peak)}
    if peak <= 0:
        return m
    clipped = np.abs(x) >= 0.999
    runs = np.diff(np.flatnonzero(np.diff(np.r_[0, clipped.astype(int), 0]))).reshape(-1, 2)[:, 0] \
        if clipped.any() else np.array([])
    m['clip_runs'] = int(np.sum(runs >= 3))
    m['edge_start'] = abs(x[0]) / peak
    m['edge_end'] = abs(x[-1]) / peak
    onset = int(np.flatnonzero(np.abs(x) >= peak * 0.1)[0])
    m['lead_ms'] = onset / RATE * 1000
    tail = x[-int(min(x.size // 4, RATE * 0.02)):]
    m['hiss_db'] = db(np.sqrt(np.mean(tail ** 2))) - db(peak) if tail.size else -120
    m['dc'] = abs(float(np.mean(x))) / peak
    # Crackle: second-difference spikes well after the attack, compared to local energy.
    body = x[onset + int(0.025 * RATE):]
    if body.size > 256:
        d2 = np.abs(np.diff(body, 2))
        env = np.convolve(np.abs(body), np.ones(64) / 64, mode='same')[1:-1] + peak * 0.002
        m['crackle'] = int(np.sum((d2 / env > 6.0) & (d2 > peak * 0.05)))
    else:
        m['crackle'] = 0
    m['rms_db'] = db(np.sqrt(np.mean(x[onset:onset + int(0.03 * RATE)] ** 2)))
    return m


def problems(m):
    found = []
    if m.get('clip_runs', 0):
        found.append(f"clipped x{m['clip_runs']}")
    if m.get('edge_start', 0) > 0.05:
        found.append(f"click at start ({m['edge_start']:.2f})")
    if m.get('edge_end', 0) > 0.02:
        found.append(f"click at end ({m['edge_end']:.2f})")
    if m.get('lead_ms', 0) > 25:
        found.append(f"late attack {m['lead_ms']:.0f}ms")
    if m.get('hiss_db', -120) > -30:
        found.append(f"noisy tail {m['hiss_db']:.0f}dB")
    if m.get('crackle', 0) > 3:
        found.append(f"crackle x{m['crackle']}")
    if m.get('dc', 0) > 0.05:
        found.append(f"DC offset {m['dc']:.2f}")
    if m['dur_ms'] < 25:
        found.append(f"too short {m['dur_ms']:.0f}ms")
    return found


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--packs-dir', default='assets/packs')
    parser.add_argument('--verbose', action='store_true')
    args = parser.parse_args()
    failures = 0
    for pack_dir in sorted(p for p in Path(args.packs_dir).iterdir() if (p / 'pack.json').exists()):
        meta = json.loads((pack_dir / 'pack.json').read_text(encoding='utf-8-sig'))
        system = 'system' in [t.lower() for t in meta.get('tags', [])]
        files = sorted({f for group in meta['groups'].values() for f in group})
        stats = {f: measure(as_played(decode(pack_dir / f))) for f in files}
        normal = [stats[f]['rms_db'] for f in meta['groups']['normal'] if 'rms_db' in stats[f]]
        median = float(np.median(normal)) if normal else 0
        for f, m in stats.items():
            issues = problems(m)
            if system:  # bells ring by design; only distortion and clicks matter
                issues = [i for i in issues if not i.startswith(('noisy', 'too short'))]
            if f in meta['groups']['normal'] and 'rms_db' in m and abs(m['rms_db'] - median) > 9:
                issues.append(f"level {m['rms_db'] - median:+.0f}dB vs pack")
            if issues:
                failures += 1
                print(f'{pack_dir.name}/{f}: ' + ', '.join(issues))
            elif args.verbose:
                print(f'{pack_dir.name}/{f}: ok')
    print(f'\n{failures} samples with issues.')
    return 1 if failures else 0


if __name__ == '__main__':
    sys.exit(main())
