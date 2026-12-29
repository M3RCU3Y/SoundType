"""Rebuild the September 2026 CC0 additions from downloaded Freesound HQ previews.

Requires numpy, scipy and ffmpeg. Inputs live in .external/catalog-expansion;
source URLs and exact selected time ranges are written beside each pack.
"""
import hashlib
import json
from pathlib import Path
import subprocess
import numpy as np
from scipy import signal
from scipy.io import wavfile
from bell_finishing import finish_bell
from pack_art.manifest import preview_fields

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / '.external/catalog-expansion'
PACKS = ROOT / 'assets/packs'
RATE = 44100


def decode(name):
    result = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(CACHE / (name + '.mp3')),
                             '-f', 'f32le', '-ac', '1', '-ar', str(RATE), '-'],
                            capture_output=True, check=True)
    x = np.frombuffer(result.stdout, dtype='<f4').astype(float)
    return signal.sosfilt(signal.butter(2, 90, 'highpass', fs=RATE, output='sos'), x)


def finish(x, peak=0.65, tail=.018):
    x = x.copy()
    x -= np.mean(x)
    x *= peak / max(np.max(np.abs(x)), 1e-8)
    attack = min(len(x), int(.0015 * RATE))
    end = min(len(x), int(tail * RATE))
    x[:attack] *= np.linspace(0, 1, attack)
    x[-end:] *= np.linspace(1, 0, end)
    return x


def write(path, x):
    path.parent.mkdir(parents=True, exist_ok=True)
    wavfile.write(path, RATE, np.round(x * 32767).astype(np.int16))


def candidates(x, start=0, end=None):
    hop = 220
    rms = np.sqrt(np.mean(x[:len(x)//hop*hop].reshape(-1, hop)**2, axis=1))
    peaks, _ = signal.find_peaks(rms, height=max(np.max(rms)*.10, .002),
                                 prominence=max(np.max(rms)*.055, .001), distance=18)
    selected = []
    for p in peaks:
        t = p*hop/RATE
        if t < start or t > (end or len(x)/RATE):
            continue
        # Keep an attack plus its release, but stop ahead of the next key attack.
        onset = p
        while onset > 0 and p-onset < 10 and rms[onset-1] > rms[p]*.12:
            onset -= 1
        a = max(0, onset*hop-int(.002*RATE))
        following = peaks[peaks > p]
        b = min(len(x), a+int(.18*RATE))
        if len(following):
            b = min(b, int((following[0]-3)*hop))
        if b-a < int(.06*RATE):
            continue
        # Prefer well-separated attacks with a quiet tail.
        segment = x[a:b]
        score = rms[p] / (np.sqrt(np.mean(segment[-440:]**2))+.002)
        selected.append((score, a, b))
    return sorted(selected, reverse=True)


def pack(name, folder, title, author, sound_id, description, tags, start=0, end=None):
    x = decode(name)
    picks = candidates(x, start, end)[:16]
    if len(picks) < 6:
        raise ValueError(f'Insufficient isolated keys: {name}')
    picks.sort(key=lambda p: p[1])
    target = PACKS / folder
    files = []
    ranges = []
    for i, (_, a, b) in enumerate(picks, 1):
        filename = f'normal/key-{i:02}.wav'
        write(target / filename, finish(x[a:b]))
        files.append(filename)
        ranges.append(f'{filename}: {a/RATE:.6f} to {b/RATE:.6f} seconds')
    metadata = dict(id=folder.lower(), name=title, author=author, version='1.0.0',
                    description=description, license='CC0 1.0; see SOURCE.txt.',
                    **preview_fields(target), tags=tags, groups={'normal': files},
                    keyOverrides={}, defaults=dict(volume=.7, pitchVariation=0, randomize=True))
    (target/'pack.json').write_text(json.dumps(metadata, indent=2)+'\n', encoding='utf-8')
    url = f'https://freesound.org/people/{author}/sounds/{sound_id}/'
    source = (f'{title}\nRecording by {author}\n{url}\nLicense: CC0 1.0\n'
              'https://creativecommons.org/publicdomain/zero/1.0/\n'
              'Downloaded Freesound HQ MP3 preview on 2026-09-07, not the lossless original.\n'
              f'Source SHA256: {hashlib.sha256((CACHE/(name+".mp3")).read_bytes()).hexdigest()}\n'
              'Converted to mono 44.1 kHz PCM16; 90 Hz high-pass; isolated attacks, '
              'peak headroom and short edge fades. No pitch-shifted duplicates.\n'
              'Special keys fall back to normal: source has no verified per-key labels.\n\n'
              + '\n'.join(ranges)+'\n')
    (target/'SOURCE.txt').write_text(source, encoding='utf-8')
    print(title, len(files), 'samples')


def bells():
    target = PACKS / 'SoundType-EnterDing'
    # Use the desk bell take for both the full and filtered strikes.
    desk = decode('deskbell')
    for number, title, end, cutoff in [(13, 'Reception Bell', 2.85, 9000),
                                       (15, 'Felt Desk Bell', 1.90, 2200)]:
        x = desk[int(.24*RATE):int(end*RATE)]
        x = signal.sosfilt(signal.butter(2, cutoff, fs=RATE, output='sos'), x)
        x *= np.exp(-np.arange(len(x))/RATE * (1.1 if number == 13 else 4.0))
        original = np.round(finish(x, peak=.6, tail=.15) * 32767) / 32767
        x = finish_bell(number, original)
        write(target / f'enter/ding-{number:02}.wav', x)
        print(title, len(x)/RATE, 'seconds')
    # The old bicycle recording picked up nearby speech. Never reintroduce it.
    for number, title in [(14, 'Silver Cycle Bell'), (16, 'Soft Cycle Chime')]:
        x = finish_bell(number)
        write(target / f'enter/ding-{number:02}.wav', x)
        print(title, len(x)/RATE, 'seconds')
    path = target / 'pack.json'
    # Preserve the existing compact one-line groups used by release checks.
    text = path.read_text(encoding='utf-8')
    if '"ding-13"' not in text:
        text = text.replace('"version": "1.2.1"', '"version": "1.3.0"')
        for group in ['normal', 'enter']:
            old = f'"{group}/ding-12.wav"\n'
            additions = ',\n'.join(f'      "enter/ding-{n:02}.wav"' for n in range(13,17))
            text = text.replace(old, f'"{group}/ding-12.wav",\n{additions}\n', 1)
        text = text.replace('"ding-12": [ "enter/ding-12.wav" ]',
                            '"ding-12": [ "enter/ding-12.wav" ],\n' +
                            ',\n'.join(f'    "ding-{n:02}": [ "enter/ding-{n:02}.wav" ]' for n in range(13,17)))
        path.write_text(text, encoding='utf-8')


if __name__ == '__main__':
    # Royal Quiet De Luxe is now cut by curate-distinct-packs.py (stricter overlap rules).
    pack('corona', 'Freesound-SmithCorona', 'Smith Corona', 'escritor1', 455044,
         'Lively metal-and-paper taps from a Smith Corona typewriter.',
         ['typewriter', 'vintage', 'crisp'], 1, 24)
    pack('hhkb', 'Freesound-HHKBTopre', 'HHKB Topre 45g', 'grcekh', 546164,
         'Compact, rounded Topre keypresses recorded on an unmodified HHKB Professional Hybrid.',
         ['switch', 'keyboard', 'topre', 'thock'], 40, 62)
    pack('ibm', 'Freesound-IBMModelF', 'IBM Model F XT', 'Fractal_', 500430,
         'Distinctive bright buckling-spring clacks from an early-1980s IBM Model F XT.',
         ['switch', 'keyboard', 'vintage', 'clicky'], .5, 15)
    bells()
