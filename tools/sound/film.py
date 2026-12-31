#!/usr/bin/env python3
"""Mixes the sound of a film from the list the game's own sound code wrote (Code/Editor/Sound/SoundFilm.cs).

  python3 tools/sound/film.py walk-sound.txt out.wav [--lift dB] [--tap SECOND ...]

Needs numpy, scipy and ffmpeg.
"""
import argparse, os, subprocess, wave
from collections import defaultdict
import numpy as np

SR, FPS = 48000, 30
STEP = SR // FPS
art = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/_Friendvale/Art/Sound/Resources')
a = argparse.ArgumentParser(); a.add_argument('list'); a.add_argument('out'); a.add_argument('--lift', type=float, default=0); a.add_argument('--tap', type=float, nargs='*', default=[])
a = a.parse_args()
clips = {}
rng = np.random.default_rng(3)

def clip(name):
    if name not in clips:
        path = next(p for p in (f'{art}/{name}.ogg', f'{art}/{name}.wav', f'{art}/Music/{name}.ogg', f'{art}/Sound/{name}.wav') if os.path.exists(p))
        ch = 2 if '/Music/' in path else 1
        raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-ac', str(ch), '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
        clips[name] = np.frombuffer(raw, np.float32).astype(float).reshape(-1, ch)
    return clips[name]

def sides(x, pan):
    """One ear's worth of a mono sound goes to each side with equal power; stereo stays as it is."""
    if x.shape[1] == 2: return x
    t = (np.asarray(pan) + 1) * np.pi / 4
    return np.stack([x[:, 0] * np.cos(t), x[:, 0] * np.sin(t)], 1)

voices, starts, last = defaultdict(dict), [], 0
for line in open(a.list):
    kind, f, i, name, vol, pan, pitch = line.strip().split(';')
    f = int(f); last = max(last, f)
    if kind == 'voice': voices[int(i), name][f] = (float(vol), float(pan), float(pitch))
    else: starts.append((f, int(i), name, float(vol), float(pan), float(pitch)))
out = np.zeros(((last + 1) * STEP + SR * 3, 2))

def once(at, name, vol, pan, pitch):
    x = clip(name); n = int(len(x) / pitch)
    y = np.interp(np.arange(n) * pitch, np.arange(len(x)), x[:, 0])[:, None]
    y = sides(y, np.full(n, pan)) * vol
    n = min(n, len(out) - at); out[at:at + n] += y[:n]

begun = defaultdict(list)
for f, i, name, vol, pan, pitch in starts:
    if (i, name) in voices: begun[i, name].append(f)
    else: once(f * STEP, name, vol, pan, pitch); print(f'{f / FPS:6.2f}  {name} {vol:.2f}')
for t in a.tap: once(int(t * SR), 'tap_1', 0.8, 0, 1)
for (i, name), frames in voices.items():
    x = clip(name)
    at = 0. if begun[i, name] else rng.uniform(0, len(x))
    before = None
    for f in sorted(frames):
        vol, pan, pitch = frames[f]
        if f in begun[i, name] or before is None and begun[i, name]: at = 0.
        v0, p0 = (frames[f - 1][:2] if f - 1 in frames and f not in begun[i, name] else (0., pan))
        pos = (at + np.arange(STEP) * pitch); at += STEP * pitch; before = f
        whole = pos.astype(int); part = (pos - whole)[:, None]
        if name.startswith(('songbird', 'chimes', 'Say/', 'Sound/songbird', 'Sound/chimes')):
            y = np.where((whole < len(x) - 1)[:, None], x[np.minimum(whole, len(x) - 1)] * (1 - part) + x[np.minimum(whole + 1, len(x) - 1)] * part, 0)
        else: y = x[whole % len(x)] * (1 - part) + x[(whole + 1) % len(x)] * part
        ramp = np.linspace(0, 1, STEP, endpoint=False)
        out[f * STEP:(f + 1) * STEP] += sides(y, p0 + (pan - p0) * ramp) * (v0 + (vol - v0) * ramp)[:, None]
    fs = sorted(frames); vs = [frames[f][0] for f in fs]
    print(f'{fs[0] / FPS:6.2f} to {fs[-1] / FPS:6.2f}  voice {i} {name}  loudest {max(vs):.3f}')
out = out[:(last + 1) * STEP] * 10 ** (a.lift / 20)
print('peak', round(20 * np.log10(np.abs(out).max()), 1), 'dB')
out = np.clip(out, -1, 1)
with wave.open(a.out, 'wb') as w:
    w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((out * 32767).round().astype('<i2').tobytes())
