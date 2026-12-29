"""Curate the second CC0 collection; source files are cached outside the shipped app."""
import importlib.util
import sys
sys.dont_write_bytecode = True
from pathlib import Path
import hashlib
import numpy as np
from scipy import signal
spec = importlib.util.spec_from_file_location('curation', Path(__file__).with_name('curate-recorded-packs.py'))
c = importlib.util.module_from_spec(spec)
spec.loader.exec_module(c)
c.pack('apple','Freesound-ApplePro','Apple Pro','BrodieSound',349377,
       'Light, hollow taps from a translucent Apple Pro keyboard.', ['keyboard','soft','desktop'], 1, 34)
c.pack('leopold','Freesound-LeopoldFC660M','Leopold FC660M','stu556',450281,
       'Rounded Cherry MX Brown taps on a compact Leopold FC660M, recorded with a Zoom H1.', ['switch','keyboard','tactile','rounded'], 3, 178)
target = c.PACKS / 'SoundType-EnterDing'
notes=[]
for number,name,title,author,sound_id,duration,cutoff in [
    (17,'handbell','Velvet Handbell','Faranta',448504,1.65,4200),
    (18,'glock','Glass Glockenspiel','hollandm',693344,1.45,6000),
    (19,'bowl','Quiet Singing Bowl','Monkay',48325,2.0,2600)]:
    original = c.decode(name)
    # Select the first strong attack rather than leading silence or handling noise.
    hop=220
    rms=np.sqrt(np.mean(original[:len(original)//hop*hop].reshape(-1,hop)**2,axis=1))
    start=max(0,int(np.flatnonzero(rms > rms.max()*.35)[0]*hop)-220)
    x=original[start:start+int(duration*c.RATE)].copy()
    x=signal.sosfilt(signal.butter(2,cutoff,fs=c.RATE,output='sos'),x)
    x*=np.exp(-np.arange(len(x))/c.RATE*2.0)
    # Smooth gain automation tames beats between partials without changing pitch.
    for _ in range(8):
        hop=1102
        levels=np.array([np.sqrt(np.mean(x[a:a+hop]**2)) for a in range(0,len(x),hop)])
        gains=np.ones(len(levels))
        peak=int(np.argmax(levels))
        for j in range(peak+1,len(levels)):
            allowed=levels[j-1]*gains[j-1]*1.04
            gains[j]=min(1,allowed/max(levels[j],1e-10))
        x*=np.interp(np.arange(len(x)),np.arange(len(levels))*hop+hop/2,gains)
    x=c.finish(x,peak=.48,tail=.18)
    c.write(target/f'enter/ding-{number:02}.wav', c.finish_bell(number, np.round(x * 32767) / 32767))
    notes.append(f'{title} (ding-{number:02}): https://freesound.org/people/{author}/sounds/{sound_id}/\nCC0 1.0; HQ MP3 preview, retrieved 2026-09-07. SHA256 {hashlib.sha256((c.CACHE/(name+".mp3")).read_bytes()).hexdigest()}\nSource excerpt {start/c.RATE:.6f}–{(start+len(x))/c.RATE:.6f}s. Mono PCM16 44100 Hz, 90 Hz high-pass, {cutoff} Hz low-pass, exponential decay, edge fades and peak headroom.\n')
    print(title, start/c.RATE, len(x)/c.RATE)
p=target/'pack.json';s=p.read_text()
if '"ding-17"' not in s:
    s=s.replace('"version": "1.3.0"','"version": "1.4.0"')
    s=s.replace('"enter/ding-16.wav"\n','"enter/ding-16.wav",\n'+',\n'.join(f'      "enter/ding-{i:02}.wav"' for i in range(17,20))+'\n')
    s=s.replace('"ding-16": [ "enter/ding-16.wav" ]','"ding-16": [ "enter/ding-16.wav" ],\n'+',\n'.join(f'    "ding-{i:02}": [ "enter/ding-{i:02}.wav" ]' for i in range(17,20)))
    p.write_text(s)
(target/'MUSICAL_BELLS_SOURCE.txt').write_text('\n'.join(notes)+'\nFaranta credits Zott820261006 and radwoc (Freesound pack 20825) for source recordings.\nhttps://creativecommons.org/publicdomain/zero/1.0/\n')
