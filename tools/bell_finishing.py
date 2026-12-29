"""Master the revised Enter effects offline (NumPy, 44.1 kHz mono).

Run with --out-dir <directory> for a lossless comparison to the v1.1.0
sources. The two bicycle bells contain *no* room recording. Their resonances
are based on spectral peaks in the CC0 reference credited in SOURCE.txt.
"""

import argparse
import io
from pathlib import Path
import subprocess
import wave

import numpy as np

from pack_audio import RATE

ROOT = Path(__file__).resolve().parents[1]
BELL_DIR = 'assets/packs/SoundType-EnterDing/enter'

# Auditioned trims in dB, referenced to the first two typewriter bells.
# The bright line bells also receive a treble rolloff below.
TRIM_DB = {5: -5, 6: -3.5, 7: -3.5, 8: -6.5, 10: -1.5, 11: -4.5,
           13: -3.5, 14: -5, 15: -4.5, 16: -5, 18: -3, 20: -4.5}


def _ring(seconds, partials, seed, contact, rebound=0):
    """Excite individually damped shell resonances and a short spring sound."""
    t = np.arange(round(seconds * RATE)) / RATE
    rng = np.random.default_rng(seed)
    x = np.zeros_like(t)
    # A glancing second contact produces the rattle of the metal lever.
    for delay, strength in [(0, 1), (.027, rebound)]:
        if not strength:
            continue
        u = np.maximum(0, t - delay)
        modes = np.zeros_like(t)
        for frequency, weight, decay in partials:
            phase = rng.uniform(0, 2 * np.pi)
            modes += weight * np.exp(-u / decay) * np.sin(2 * np.pi * frequency * u + phase)
        noise = rng.normal(size=t.size)
        strike = np.convolve(noise, [.24, .45, .24, -.15, -.25, -.18, -.12], mode='same')
        strike *= np.exp(-u / .0045)
        x += strength * (1 - np.exp(-u / .00065)) * (modes + contact * strike)
    return x


def _rebuild(number, source):
    if number == 4:
        # Keep the original carriage movement under the new brass resonance.
        x = _ring(1.35, [(868, .52, .184), (1507, .31, .18), (2251, .27, .121),
                         (4107, .148, .092), (5147, .075, .032), (336, .35, .012),
                         (864.5, .094, .097), (2275, .032, .069)], 4, .265)
        latch = source[round(.101 * RATE):round(.18 * RATE)]
        envelope = np.linspace(1, 0, len(latch)) ** 1.5
        x[:len(latch)] += 3.7 * latch * envelope
    elif number == 14:
        x = _ring(1.52, [(1789, .44, .25), (1716, .095, .06), (4469, .38, .203),
                         (7763, .143, .124), (7822, .22, .136), (412, .44, .018),
                         (1195, .15, .018), (635, .45, .009), (188, .33, .008),
                         (4482, .112, .081)], 14, .77, rebound=.74)
    elif number == 15:
        x = source[round(.055 * RATE):].copy()
    elif number == 16:
        # A thicker, muted shell. Faster upper partial decay, no rebound.
        x = _ring(1.06, [(1289, .56, .187), (1235, .092, .047), (3220, .22, .136),
                         (5593, .058, .051), (5636, .05, .06), (355, .47, .015),
                         (867, .175, .009), (1294, .128, .103), (214, .3, .012)], 16, .455)
    else:
        return source

    x[:44] *= np.linspace(0, 1, 44)
    x[-4410:] *= np.linspace(1, 0, 4410)
    return x * (.6 / np.max(np.abs(x)))


def finish_bell(number, source=None):
    x = _rebuild(number, source)
    if number in (5, 6):
        # Smooth the 7–9 kHz strike without filtering out its lower overtones.
        for _ in range(3):
            x = np.convolve(x, [.25, .5, .25], mode='same')
    if number in TRIM_DB:
        x = x * 10 ** (TRIM_DB[number] / 20)
    return x


def _original(filename):
    data = subprocess.run(['git', 'show', f'v1.1.0:{BELL_DIR}/{filename}'], cwd=ROOT,
                          check=True, capture_output=True).stdout
    with wave.open(io.BytesIO(data), 'rb') as wav:
        if (wav.getframerate(), wav.getnchannels(), wav.getsampwidth()) != (RATE, 1, 2):
            raise ValueError(f'Expected a mono PCM16 source at {RATE} Hz')
        return np.frombuffer(wav.readframes(wav.getnframes()), dtype='<i2') / 32767


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out-dir', required=True, type=Path)
    args = parser.parse_args()
    args.out_dir.mkdir(exist_ok=True, parents=True)
    for number in sorted({4, *TRIM_DB}):
        name = f'ding-{number:02}.wav'
        source = None if number in (14, 16) else _original(name)
        samples = finish_bell(number, source)
        with wave.open(str(args.out_dir / name), 'wb') as wav:
            wav.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
            wav.writeframes(np.round(samples * 32767).astype('<i2').tobytes())


if __name__ == '__main__':
    main()
