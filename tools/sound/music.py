#!/usr/bin/env python3
"""Makes the music, the songbird and the porch chimes ready for the game (see docs/sound.md).

  python3 tools/sound/music.py SOURCES

SOURCES is the folder with the owner's files, named as below. Needs numpy, scipy and ffmpeg.
"""
import os, subprocess, sys, wave
import numpy as np
from scipy import signal

SR = 48000
src = sys.argv[1]
art = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/_Friendvale/Art/Sound')

def load(name, channels):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(src, name + '.mp3'), '-ac', str(channels), '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(float).reshape(-1, channels)

def loudness(x):
    """Integrated loudness in LUFS (ITU-R BS.1770)."""
    k = signal.lfilter([1.53512485958697, -2.69169618940638, 1.19839281085285], [1, -1.69065929318241, 0.73248077421585], x, axis=0)
    k = signal.lfilter([1, -2, 1], [1, -1.99004745483398, 0.99007225036621], k, axis=0)
    step = SR // 10
    power = np.add.reduceat((k ** 2).sum(1), np.arange(0, len(k) - 4 * step, step))
    blocks = np.convolve(power[:-1], np.ones(4), 'valid') / (4 * step)
    db = lambda p: -0.691 + 10 * np.log10(p + 1e-20)
    blocks = blocks[db(blocks) > -70]
    return db(blocks[db(blocks) > db(blocks.mean()) - 10].mean())

def ends(x, rise, fall):
    x = x.copy(); a, b = int(rise * SR), int(fall * SR)
    x[:a] *= (0.5 - 0.5 * np.cos(np.pi * np.arange(a) / a))[:, None]
    x[-b:] *= (0.5 + 0.5 * np.cos(np.pi * np.arange(b) / b))[:, None]
    return x

def ogg(folder, name, x, quality):
    peak = np.abs(x).max()
    assert peak < 1, name
    os.makedirs(os.path.join(art, folder), exist_ok=True)
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', str(x.shape[1]), '-i', '-', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact',
                    '-c:a', 'libvorbis', '-q:a', str(quality), os.path.join(art, folder, name + '.ogg')], input=x.astype('<f4').tobytes(), check=True)
    print(f'{folder}/{name}: {len(x) / SR:.1f} s, {loudness(x):.1f} LUFS, peak {20 * np.log10(peak):.1f} dB')

def wav(name, x, peak):
    x = x[:, 0] * peak / np.abs(x).max()
    with wave.open(os.path.join(art, 'Resources/Sound', name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).round().astype('<i2').tobytes())
    print(f'Resources/Sound/{name}: {len(x) / SR:.1f} s, mean {10 * np.log10((x ** 2).mean()):.1f} dB')

def level(x, lufs): return x * 10 ** ((lufs - loudness(x)) / 20)
def cut(x, a, b): return x[int(a * SR):int(b * SR)]

# Music: all equally loud, so the game's numbers mean the same for each.
LUFS = -18
song = load('Take the long way home', 2)
# The song's last ringing seconds lie under its own first ones, so going round is the end dying away while it softly begins again.
tail = int(2.4 * SR)
head, rest = song[:-tail].copy(), song[-tail:]
rise = int(1.2 * SR)
head[:rise] *= (0.4 + 0.6 * (0.5 - 0.5 * np.cos(np.pi * np.arange(rise) / rise)))[:, None]
soft = int(0.05 * SR)
rest = rest.copy(); rest[-soft:] *= np.linspace(1, 0, soft)[:, None]
head[:tail] += rest
ogg('Resources/Music', 'take_the_long_way_home', level(head, LUFS), 7)
for name in ('Sunny town', 'Woods in the morning', 'Quiet night'):
    ogg('Resources/Music', name.lower().replace(' ', '_'), level(ends(load(name, 2), 0.03, 1.5), LUFS), 7)

# The songbird: its three calls, one file each, with the rumble far below its voice taken away.
def above(x, hz): return signal.sosfiltfilt(signal.butter(4, hz, 'high', fs=SR, output='sos'), x, axis=0)
bird = above(load('Songbird at dawn', 1), 900)
for i, (a, b) in enumerate(((6.15, 9.0), (13.95, 17.6), (23.15, 25.0))):
    wav(f'songbird_{i + 1}', ends(cut(bird, a, b), 0.06, 0.12), 0.7)
chimes = above(load('Porch chimes', 1), 250)
wav('chimes_1', ends(cut(chimes, 7.5, 20.0), 0.08, 2.5), 0.6)
wav('chimes_2', ends(cut(chimes, 0.0, 4.6), 0.03, 1.8), 0.35)

# For the river and the sea, later: lifted, and made to go round. Not in the app, because no Resources folder holds them.
for name, lufs in (('Stream', -26), ('Sea waves', -24)):
    x = above(load(name, 1), 35)
    n = int((1.5 if name == 'Stream' else 3) * SR); t = np.linspace(0, np.pi / 2, n)[:, None]
    x = np.concatenate([x[-n:] * np.cos(t) + x[:n] * np.sin(t), x[n:-n]])
    ogg('Later', name.lower().replace(' ', '_'), level(x, lufs), 6)
