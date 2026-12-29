"""Read mono samples at the playback rate for SoundType catalog audits."""
import subprocess
import wave

import numpy as np

RATE = 44100


def read_audio(path):
    # Most bundled files are already PCM16 at playback rate.
    if path.suffix.lower() == '.wav':
        try:
            with wave.open(str(path), 'rb') as wav:
                if wav.getframerate() == RATE and wav.getsampwidth() == 2:
                    data = np.frombuffer(wav.readframes(wav.getnframes()), dtype='<i2')
                    return data.reshape(-1, wav.getnchannels()).mean(axis=1) / 32768
        except (EOFError, wave.Error):
            pass  # Let ffmpeg handle other WAV encodings.
    out = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-f', 'f32le',
                          '-ac', '1', '-ar', str(RATE), '-'], capture_output=True, check=True)
    return np.frombuffer(out.stdout, dtype='<f4').astype(np.float64)
