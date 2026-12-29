"""Build the distinct-switch catalog additions from verified CC0 recordings.

Requires numpy, scipy and ffmpeg. Run from the repo root after caching:

  .external/new-catalog/<sound id>.mp3   Freesound HQ previews listed in FREESOUND
  .external/catalog-expansion/royal.mp3  (Royal Quiet De Luxe, cached by curate-recorded-packs.py)
  .external/keysound/recordings/42151__stavsounds__mechanical-keyboards/*.ogg

Every pack keeps only keystrokes that are audibly different from each other:
a candidate whose aligned waveform correlates >= DISTINCT with an already
chosen keystroke (the same key struck twice) is skipped. Run
tools/audit-pack-duplicates.py afterwards to check against the whole catalog.
"""
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys

import numpy as np
from scipy import signal
from scipy.io import wavfile
from pack_art.manifest import preview_fields

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / '.external/new-catalog'
STAV = ROOT / '.external/keysound/recordings/42151__stavsounds__mechanical-keyboards'
PACKS = ROOT / 'assets/packs'
RATE = 44100
DISTINCT = 0.90
RETRIEVED = '2026-10-02'
RETRIEVED_EARLIER = {240839: '2026-09-07'}  # sources cached by older curation scripts

# folder, title, author, sound id, description, tags, search window seconds
FREESOUND = [
    ('Freesound-UnicompBucklingSpring', 'Unicomp Buckling Spring', 'SamsterBirdies', 489423,
     'Heavy, ringing buckling-spring clacks from a Unicomp Model M-style board.',
     ['switch', 'keyboard', 'clicky', 'vintage'], None),
    ('Freesound-WhiteFoxHakoViolet', 'WhiteFox Hako Violet', 'grcekh', 546167,
     'Smooth, muted tactile strokes from a WhiteFox with Hako Violet switches.',
     ['switch', 'keyboard', 'tactile', 'soft'], None),
    ('Freesound-MacBookPro2018', 'MacBook Pro 2018', 'khenshom', 565645,
     'Short, flat butterfly-switch taps from a 2018 MacBook Pro.',
     ['keyboard', 'laptop', 'quiet', 'soft'], None),
    ('Freesound-BrotherTypewriter', 'Brother Typewriter', 'mlekoman', 320571,
     'Snappy portable-typewriter strikes from a Brother machine.',
     ['typewriter', 'vintage', 'crisp'], None),
    ('Freesound-LeipzigTypewriter', 'Leipzig Typewriter', 'Garuda1982', 608136,
     'Weighty, close-miked type-bar hits from an old office typewriter.',
     ['typewriter', 'vintage', 'heavy'], None),
    ('Freesound-OfficeTypewriter', 'Old Office Typewriter', 'duck37fm', 452675,
     'Wooden, resonant clacks from a well-used manual typewriter.',
     ['typewriter', 'vintage', 'warm'], None),
    # Re-cut from the September source with the stricter rules; replaces overlapping strokes.
    ('Freesound-RoyalQuietDeLuxe', 'Royal Quiet De Luxe', 'videog', 240839,
     'Dry, rounded clacks from a Royal Quiet De Luxe manual typewriter.',
     ['typewriter', 'vintage', 'rounded'], None, ROOT / '.external/catalog-expansion/royal.mp3', 9000),
    # 2026-10-03 additions: switch families not covered elsewhere in the catalog.
    ('Freesound-KailhBoxJade', 'Kailh Box Jade', 'el_boss', 643558,
     'Thick, crisp click-bar snaps from Kailh Box Jade switches.',
     ['switch', 'keyboard', 'clicky', 'crisp'], None),
    ('Freesound-GateronBabyKangaroo', 'Gateron Baby Kangaroo', 'redpanda69', 686168,
     'Bouncy tactile taps from a NuPhy board with Gateron Baby Kangaroo switches.',
     ['switch', 'keyboard', 'tactile', 'bright'], None),
    ('Freesound-LogitechK811', 'Logitech K811', 'SoundsLikeFoley', 396304,
     'Soft, low scissor-key taps from a Logitech K811, studio recorded.',
     ['keyboard', 'quiet', 'soft', 'slim'], None),
    ('Freesound-TechnicsGatYellow', 'Technics Gat Yellow', 'zrrion', 665075,
     'Smooth, lubed linear strokes from a vintage Technics board with Gateron Yellows.',
     ['switch', 'keyboard', 'linear', 'thock'], None),
    ('Freesound-IBMElectric85', 'IBM Electric 85', 'zrrion', 586853,
     'Capacitive buckling-spring keys of an IBM Electric Typewriter Model 85, powered off.',
     ['typewriter', 'vintage', 'clicky'], None),
    ('Freesound-KeychronK7Pro', 'Keychron K7 Pro', 'bangcorrupt', 833612,
     'Short, tight low-profile Gateron Brown taps from a Keychron K7 Pro.',
     ['switch', 'keyboard', 'tactile', 'low-profile'], None),
    ('Freesound-Ikki68WSBrown', 'ikki68 Aurora', 'Reina0613', 709460,
     'Deep, muted strokes from a custom ikki68 with hand-lubed WS Brown switches.',
     ['switch', 'keyboard', 'tactile', 'thock'], None),
    ('Freesound-GloriousPanda', 'Glorious Panda', 'quasifandango', 581070,
     'Sharp, punchy tactile bumps from Glorious Panda switches.',
     ['switch', 'keyboard', 'tactile', 'punchy'], None),
]


def decode(path):
    result = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-f', 'f32le',
                             '-ac', '1', '-ar', str(RATE), '-'], capture_output=True, check=True)
    x = np.frombuffer(result.stdout, dtype='<f4').astype(float)
    return signal.sosfilt(signal.butter(2, 90, 'highpass', fs=RATE, output='sos'), x)


def finish(x, peak=0.62, tail=.02):
    x = x - np.mean(x)
    x = x * peak / max(np.max(np.abs(x)), 1e-8)
    attack = min(len(x), int(.0015 * RATE))
    end = min(len(x), int(tail * RATE))
    x[:attack] *= np.linspace(0, 1, attack)
    x[-end:] *= np.linspace(1, 0, end)
    return x


def write(path, x):
    path.parent.mkdir(parents=True, exist_ok=True)
    wavfile.write(path, RATE, np.round(np.clip(x, -1, 1) * 32767).astype(np.int16))


def similarity(a, b):
    n = max(len(a), len(b))
    fa, fb = np.fft.rfft(a, 2 * n), np.fft.rfft(b, 2 * n)
    denom = np.linalg.norm(a) * np.linalg.norm(b)
    return float(np.max(np.abs(np.fft.irfft(fa * np.conj(fb)))) / denom) if denom else 0.0


def sustained(clip, limit=.03):
    """True when the clip stays above 30% of its peak for longer than a key attack."""
    env = np.convolve(np.abs(clip), np.ones(88) / 88, mode='same')
    return np.count_nonzero(env > env.max() * .3) / RATE > limit


def strokes(x, window=None):
    """Isolated attacks ranked by how cleanly they decay before the next one."""
    hop = 220
    rms = np.sqrt(np.mean(x[:len(x) // hop * hop].reshape(-1, hop) ** 2, axis=1))
    peaks, _ = signal.find_peaks(rms, height=max(np.max(rms) * .08, .002),
                                 prominence=max(np.max(rms) * .05, .001), distance=18)
    lo, hi = window or (0, len(x) / RATE)
    found = []
    for p in peaks:
        if not lo <= p * hop / RATE <= hi:
            continue
        onset = p
        while onset > 0 and p - onset < 10 and rms[onset - 1] > rms[p] * .12:
            onset -= 1
        a = max(0, onset * hop - int(.002 * RATE))
        later = peaks[peaks > p]
        b = min(len(x), a + int(.2 * RATE))
        if len(later):
            b = min(b, int((later[0] - 3) * hop))
        if b - a < int(.07 * RATE):
            continue
        tail = np.sqrt(np.mean(x[b - 440:b] ** 2))
        if sustained(x[a:b]):
            continue  # carriage returns, ratchets and bells, not keystrokes
        found.append((rms[p] / (tail + .002), a, b))
    return sorted(found, reverse=True)


def attack_ms(clip):
    """Time from the first sound above -30 dB to the main hit, as the app plays it."""
    peak = np.max(np.abs(clip))
    first = np.flatnonzero(np.abs(clip) >= peak * .03)[0]
    return (np.flatnonzero(np.abs(clip) >= peak * .1)[0] - first) / RATE * 1000


def body_db(clip):
    """Loudness of the first 30 ms relative to the peak: every sample ships peak-normalized,
    so this is how loud the key sounds next to the others."""
    peak = np.max(np.abs(clip))
    onset = np.flatnonzero(np.abs(clip) >= peak * .1)[0]
    return 20 * np.log10(np.sqrt(np.mean(clip[onset:onset + int(.03 * RATE)] ** 2)) / peak + 1e-9)


def main_hit_first(clip):
    """Reject clips where another keystroke lands before the loudest hit (overlapping typing)."""
    env = np.convolve(np.abs(clip), np.ones(88) / 88, mode='same')
    peaks, _ = signal.find_peaks(env, height=env.max() * .45, distance=int(.02 * RATE))
    return peaks.size > 0 and peaks[0] >= int(np.argmax(env)) - int(.004 * RATE)


def crackles(clip):
    """Count sharp sample-to-sample spikes after the attack (same test as audit-pack-quality.py)."""
    peak = np.max(np.abs(clip))
    body = clip[np.flatnonzero(np.abs(clip) >= peak * .1)[0] + int(.025 * RATE):]
    if body.size <= 256:
        return 0
    d2 = np.abs(np.diff(body, 2))
    env = np.convolve(np.abs(body), np.ones(64) / 64, mode='same')[1:-1] + peak * .002
    return int(np.sum((d2 / env > 6.0) & (d2 > peak * .05)))


def playable(items):
    """Drop keys that feel late (>25 ms to the hit), crackle, or sit >8 dB off the rest."""
    items = [item for item in items if attack_ms(item[-1]) <= 25 and crackles(item[-1]) <= 3]
    median = np.median([body_db(item[-1]) for item in items])
    return [item for item in items if abs(body_db(item[-1]) - median) <= 8]


def next_key_bleeds(clip):
    """True when the level climbs again after the decay: the next keystroke is starting."""
    peak = np.max(np.abs(clip))
    onset = np.flatnonzero(np.abs(clip) >= peak * .1)[0]
    w = 441
    env = np.array([20 * np.log10(np.sqrt(np.mean(clip[i:i + w] ** 2)) / peak + 1e-9)
                    for i in range(onset, len(clip) - w, w)])
    if len(env) <= 4:
        return False
    tail = env[2:]
    return tail.max() - env[2:-1].min() > 8 and tail.argmax() > tail.argmin() and tail.max() > -24


def pick_distinct(segments, limit=16):
    chosen = []
    for item in playable(segments):
        clip = item[-1]
        if all(similarity(clip, other[-1]) < DISTINCT for other in chosen):
            chosen.append(item)
        if len(chosen) == limit:
            break
    return chosen


def write_pack(folder, title, author, description, tags, clips, source_text):
    target = PACKS / folder
    for stale in (target / 'normal').glob('*.wav'):
        stale.unlink()
    files = []
    for i, clip in enumerate(clips, 1):
        name = f'normal/key-{i:02}.wav'
        write(target / name, finish(clip))
        files.append(name)
    meta = dict(id=folder.lower(), name=title, author=author, version='1.0.0',
                description=description, license='CC0 1.0; see SOURCE.txt.',
                **preview_fields(target), tags=tags, groups={'normal': files},
                keyOverrides={}, defaults=dict(volume=.7, pitchVariation=0, randomize=True))
    (target / 'pack.json').write_text(json.dumps(meta, indent=2) + '\n', encoding='utf-8')
    (target / 'SOURCE.txt').write_text(source_text, encoding='utf-8')
    print(f'{title}: {len(files)} distinct samples')


def freesound_pack(folder, title, author, sound_id, description, tags, window, source=None, lowpass=None):
    source = source or CACHE / f'{sound_id}.mp3'
    x = decode(source)
    if lowpass:  # tames fizzy high end on bright, scratchy recordings
        x = signal.sosfiltfilt(signal.butter(2, lowpass, fs=RATE, output='sos'), x)
    ranked = [(s, a, b, x[a:b]) for s, a, b in strokes(x, window) if main_hit_first(x[a:b])]
    ranked = [r for r in ranked if not next_key_bleeds(r[3])]
    while True:  # keep every chosen key within 8 dB of the final pack's median level
        picks = pick_distinct(ranked)
        median = np.median([body_db(p[3]) for p in picks])
        outliers = {p[1] for p in picks if abs(body_db(p[3]) - median) > 8}
        if not outliers:
            break
        ranked = [r for r in ranked if r[1] not in outliers]
    if len(picks) < 10:
        raise ValueError(f'Only {len(picks)} distinct isolated keys in {sound_id}')
    picks.sort(key=lambda p: p[1])
    ranges = '\n'.join(f'normal/key-{i:02}.wav: {a / RATE:.6f} to {b / RATE:.6f} seconds'
                       for i, (_, a, b, _) in enumerate(picks, 1))
    url = f'https://freesound.org/people/{author}/sounds/{sound_id}/'
    text = (f'{title}\nRecording by {author}\nSource page: {url}\nLicense: CC0 1.0\n'
            'https://creativecommons.org/publicdomain/zero/1.0/\n'
            f'Freesound HQ MP3 preview retrieved {RETRIEVED_EARLIER.get(sound_id, RETRIEVED)}, not the lossless original.\n'
            f'Source SHA256: {hashlib.sha256(source.read_bytes()).hexdigest()}\n'
            'Converted to mono 44.1 kHz PCM16; 90 Hz high-pass; isolated attacks with '
            + (f'{lowpass} Hz low-pass to soften harsh high end; ' if lowpass else '') +
            'peak headroom and short edge fades. Keystrokes that matched an already '
            f'chosen one (correlation >= {DISTINCT}) were rejected, so every sample differs.\n'
            'Special keys fall back to normal: the source has no verified per-key labels.\n\n'
            + ranges + '\n')
    write_pack(folder, title, author, description, tags, [p[3] for p in picks], text)


def stav_pack(kind, title, description, tags):
    files = sorted(STAV.glob(f'*keyboard_{kind}_*.ogg'),
                   key=lambda p: int(re.search(r'_(\d+)\.ogg$', p.name).group(1)))
    clips = []
    for path in files:
        x = decode(path)
        active = np.flatnonzero(np.abs(x) > np.max(np.abs(x)) * .03)
        a, b = max(0, int(active[0]) - 88), min(len(x), int(active[-1]) + int(.03 * RATE))
        clips.append((0, path, x[a:b]))
    picks = pick_distinct(clips, limit=len(clips))
    lines = [f'normal/key-{i:02}.wav: {p[1].name} (https://freesound.org/s/{p[1].name.split("__")[0]}/)'
             for i, p in enumerate(picks, 1)]
    text = (f'{title}\nRecordings by StavSounds\n'
            'Source pack: https://freesound.org/people/StavSounds/packs/42151/\n'
            'License: CC0 1.0\nhttps://creativecommons.org/publicdomain/zero/1.0/\n'
            'Each sample is one separately uploaded keypress, trimmed to its active '
            'region, mono 44.1 kHz PCM16 with a 90 Hz high-pass, headroom and edge fades.\n'
            f'Source SHA256 values are listed per file below.\n\n'
            + '\n'.join(f'{line}\n  sha256 {hashlib.sha256(p[1].read_bytes()).hexdigest()}'
                        for line, p in zip(lines, picks)) + '\n')
    write_pack(f'Freesound-Stav{kind.title()}', title, 'StavSounds', description, tags,
               [p[2] for p in picks], text)


if __name__ == '__main__':
    stav_pack('clicky', 'StavSounds Clicky',
              'Bright, snappy clicky-switch presses, each one a separate recording.',
              ['switch', 'keyboard', 'clicky', 'crisp'])
    stav_pack('tactile', 'StavSounds Tactile',
              'Rounded tactile-switch bumps, each one a separate recording.',
              ['switch', 'keyboard', 'tactile', 'thock'])
    for spec in FREESOUND:
        try:
            freesound_pack(*spec)
        except ValueError as error:  # too few clean, distinct keys: leave the pack out
            print(f'SKIPPED {spec[1]}: {error}')
