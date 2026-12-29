"""Rebuild the October 2026 collection from verified CC0 recordings.

Requires numpy, scipy and ffmpeg. Cache the URLs in SOURCES under
.external/october-catalog using the keys as filenames. Originals never ship.
Run from the repo root; generated PCM16 samples and exact excerpts ship instead.
"""
import hashlib
import importlib.util
import json
from pathlib import Path
import subprocess
import sys

import numpy as np
from scipy import signal
from pack_art.manifest import preview_fields

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / '.external/october-catalog'
PACKS = ROOT / 'assets/packs'
RATE = 44100
SOURCES = {
    'hermes.wav': 'https://bigsoundbank.com/UPLOAD/bwf-en/2838.wav',
    'hermes-space.wav': 'https://bigsoundbank.com/UPLOAD/bwf-en/2843.wav',
    'hermes-bell.wav': 'https://bigsoundbank.com/UPLOAD/bwf-en/2844.wav',
    'raspberry.wav': 'https://bigsoundbank.com/UPLOAD/bwf-en/1732.wav',
    'alps.mp3': 'https://cdn.freesound.org/previews/680/680714_3242494-hq.mp3',
    **{f'orbit-{i}.wav': f'https://opengameart.org/sites/default/files/typewriter{i}.wav' for i in range(1, 9)},
}
spec = importlib.util.spec_from_file_location('curation', Path(__file__).with_name('curate-recorded-packs.py'))
c = importlib.util.module_from_spec(spec)
spec.loader.exec_module(c)


def decode(filename):
    result = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(CACHE / filename),
                             '-f', 'f32le', '-ac', '1', '-ar', str(RATE), '-'],
                            capture_output=True, check=True)
    x = np.frombuffer(result.stdout, dtype='<f4').astype(float)
    return signal.sosfilt(signal.butter(2, 90, 'highpass', fs=RATE, output='sos'), x)


def source_note(filename, page, author):
    return (f'Recording by {author}\nSource page: {page}\nDownload: {SOURCES[filename]}\n'
            f'Source SHA256: {hashlib.sha256((CACHE / filename).read_bytes()).hexdigest()}\n'
            'Retrieved 2026-10-02. License: CC0 1.0\n'
            'https://creativecommons.org/publicdomain/zero/1.0/\n'
            + ('Public HQ MP3 preview, not the lossless original.\n' if filename.endswith('.mp3')
               else 'Original WAV recording.\n'))


def make_pack(folder, title, author, description, tags, filename, page, individual=False):
    target = PACKS / folder
    target.mkdir(parents=True, exist_ok=True)
    groups = {'normal': []}
    notes = []
    excerpts = []
    inputs = [f'orbit-{i}.wav' for i in range(1, 9)] if individual else [filename]
    for source in inputs:
        x = decode(source)
        notes.append(source_note(source, page, author))
        # Orbit files contain one recorded press/release gesture each; retain it.
        if individual:
            active = np.flatnonzero(np.abs(x) > np.max(np.abs(x)) * .035)
            a, b = max(0, int(active[0]) - 88), min(len(x), int(active[-1]) + 441)
            picks = [(0, a, b)]
        else:
            picks = c.candidates(x, start=.25, end=len(x) / RATE - .25)[:16]
            if len(picks) < 8:
                raise ValueError(f'Not enough clean strokes: {source}')
            picks.sort(key=lambda pick: pick[1])
        for _, a, b in picks:
            dest = f'normal/key-{len(groups["normal"]) + 1:02}.wav'
            stroke = x[a:b]
            if folder == 'BigSoundBank-RaspberryPi':
                # Retain the compact keyboard's plastic body while taming the brittle click.
                # Orbit keeps its original bright, longer press/release gesture.
                stroke = signal.sosfilt(signal.butter(2, 4500, fs=RATE, output='sos'), stroke)
            c.write(target / dest, c.finish(stroke, peak=.60))
            groups['normal'].append(dest)
            excerpts.append(f'{dest}: {source}, {a / RATE:.6f} to {b / RATE:.6f} seconds')
    if folder == 'BigSoundBank-HermesPrecisa305':
        for group, source, source_page in [
            ('space', 'hermes-space.wav', 'https://bigsoundbank.com/typewriter-space-s2843.html'),
            ('enter', 'hermes-bell.wav', 'https://bigsoundbank.com/typewriter-bell-s2844.html'),
        ]:
            x = decode(source)
            active = np.flatnonzero(np.abs(x) > np.max(np.abs(x)) * .025)
            a = max(0, int(active[0]) - 88)
            b = min(len(x), int(active[-1]) + 882, a + int((1.8 if group == 'enter' else .45) * RATE))
            dest = f'{group}/{group}.wav'
            c.write(target / dest, c.finish(x[a:b], peak=.55, tail=.08))
            groups[group] = [dest]
            notes.append(source_note(source, source_page, author))
            excerpts.append(f'{dest}: {source}, {a / RATE:.6f} to {b / RATE:.6f} seconds')
    metadata = dict(id=folder.lower(), name=title, author=author,
                    version='1.0.1' if folder == 'BigSoundBank-RaspberryPi' else '1.0.0',
                    description=description, license='CC0 1.0; see SOURCE.txt.',
                    **preview_fields(target), tags=tags, groups=groups,
                    keyOverrides={'Space': 'space', 'Enter': 'enter'} if 'space' in groups else {},
                    defaults=dict(volume=.7, pitchVariation=0, randomize=True))
    (target / 'pack.json').write_text(json.dumps(metadata, indent=2) + '\n', encoding='utf-8')
    (target / 'SOURCE.txt').write_text(title + '\n\n' + '\n'.join(notes)
        + '\nProcessing: mono 44.1 kHz PCM16, 90 Hz high-pass, isolated attacks, peak headroom, edge fades.\n'
        + ('Raspberry Pi voicing: second-order 4.5 kHz low-pass to emphasize the rounded plastic key body; original pitch and timing retained.\n'
           if folder == 'BigSoundBank-RaspberryPi' else '')
        + 'No pitch-shifted duplicates. Unidentified special keys use normal fallback.\n'
        + 'Artwork rendered from the original Blender models in tools/pack_art. See docs/PACK_ARTWORK.md.\n\n'
        + '\n'.join(excerpts) + '\n', encoding='utf-8')
    # Artwork is committed separately; rebuilding audio must preserve preview.png.
    print(title, {group: len(files) for group, files in groups.items()})


def hermes_overlay():
    target = PACKS / 'SoundType-EnterDing'
    x = decode('hermes-bell.wav')
    hop = 220
    levels = np.sqrt(np.mean(x[:len(x) // hop * hop].reshape(-1, hop) ** 2, axis=1))
    a = max(0, int(np.flatnonzero(levels > levels.max() * .35)[0] * hop) - 88)
    b = min(len(x), a + int(1.8 * RATE))
    x = signal.sosfilt(signal.butter(2, 7500, fs=RATE, output='sos'), x[a:b])
    x *= np.exp(-np.arange(len(x)) / RATE * 1.8)
    # Smooth gain limits beats between ringing partials; preserve the bell pitch.
    hop = 1102
    for _ in range(8):
        levels = np.array([np.sqrt(np.mean(x[start:start + hop] ** 2)) for start in range(0, len(x), hop)])
        gains = np.ones(len(levels))
        for i in range(int(np.argmax(levels)) + 1, len(levels)):
            gains[i] = min(1, levels[i - 1] * gains[i - 1] * 1.04 / max(levels[i], 1e-10))
        x *= np.interp(np.arange(len(x)), np.arange(len(levels)) * hop + hop / 2, gains)
    original = np.round(c.finish(x, peak=.55, tail=.15) * 32767) / 32767
    c.write(target / 'enter/ding-20.wav', c.finish_bell(20, original))
    # Preserve compact group formatting used by existing release checks.
    path = target / 'pack.json'
    text = path.read_text(encoding='utf-8')
    if '"ding-20"' not in text:
        text = text.replace('"version": "1.4.0"', '"version": "1.5.0"')
        text = text.replace('"enter/ding-19.wav"\n', '"enter/ding-19.wav",\n      "enter/ding-20.wav"\n')
        text = text.replace('"ding-19": [ "enter/ding-19.wav" ]',
                            '"ding-19": [ "enter/ding-19.wav" ],\n    "ding-20": [ "enter/ding-20.wav" ]')
        path.write_text(text, encoding='utf-8')
    (target / 'HERMES_BELL_SOURCE.txt').write_text('Hermes Margin Bell (ding-20)\n\n'
        + source_note('hermes-bell.wav', 'https://bigsoundbank.com/typewriter-bell-s2844.html', 'Joseph SARDIN')
        + f'Excerpt: {a / RATE:.6f} to {b / RATE:.6f} seconds.\n'
        + 'Mono 44.1 kHz PCM16; 90 Hz high-pass, 7.5 kHz low-pass, exponential decay, smooth gain envelope, edge fades.\n',
        encoding='utf-8')
    print('Hermes Margin Bell: ding-20')


if __name__ == '__main__':
    make_pack('BigSoundBank-HermesPrecisa305', 'Hermes Precisa 305', 'Joseph SARDIN',
              'Crisp manual typewriter clacks with a recorded spacebar and authentic margin bell.',
              ['typewriter', 'vintage', 'crisp'], 'hermes.wav',
              'https://bigsoundbank.com/typewriter-5-s2838.html')
    make_pack('OpenGameArt-OrbitTypewriter', 'Orbit Typewriter', 'Cassie-OrbitGames',
              'Eight close, textured typewriter taps recorded for an indie game.',
              ['typewriter', 'vintage', 'textured'], 'orbit-1.wav',
              'https://opengameart.org/content/typewriter-sounds', individual=True)
    make_pack('Freesound-AppleALPSOrange', 'Apple ALPS Orange', 'robni7',
              'Bright tactile clacks from a 1987 Apple M0118 with ALPS SKCM Orange switches.',
              ['switch', 'keyboard', 'vintage', 'tactile', 'alps'], 'alps.mp3',
              'https://freesound.org/people/robni7/sounds/680714/')
    make_pack('BigSoundBank-RaspberryPi', 'Raspberry Pi Keyboard', 'Joseph SARDIN',
              'Short, rounded plastic-key taps from a Raspberry Pi keyboard, with a softened high-end click.',
              ['keyboard', 'compact', 'rounded', 'soft'], 'raspberry.wav',
              'https://bigsoundbank.com/slow-raspberry-keyboard-s1732.html')
    hermes_overlay()
