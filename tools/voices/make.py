"""Speaks the lines of lines.py with Kokoro (free, offline, Apache 2.0) and makes them ready for the game.

  python make.py <folder with kokoro.onnx and voices.bin> <out folder> [part/parts] [only situation]

Writes <speaker>/<situation>_<n>.wav at 24 kHz. pack.py then makes the game's files from them. Kokoro talks nicely but can't shout, so a
shout is asked for quicker and higher and pressed hard, the way a raised voice sounds."""
import sys, os, zlib
import numpy as np, soundfile as sf
from scipy.signal import resample_poly, butter, sosfilt
from kokoro_onnx import Kokoro
from lines import LINES

RATE = 24000
# name in the game: (voice, language, pace)
SPEAKERS = {"m1": ("am_michael", "en-us", 1.0), "m2": ("am_fenrir", "en-us", 1.0), "m3": ("bm_george", "en-gb", 1.06),
            "f1": ("af_heart", "en-us", 1.0), "f2": ("bf_emma", "en-gb", 1.04), "f3": ("af_bella", "en-us", 1.0)}
#        pace, higher by (half tones), pressed, loudness (dB)
MOODS = {"": (1.02, 0, 0, -20), "?": (1.04, 1.0, .1, -19), "!": (1.10, 1.2, .5, -17.5), "!!": (1.18, 2.4, 1, -16), "~": (.90, -.5, 0, -23)}
SELDOM = ("chat_1", "chat_2", "chat_3", "phone")     # every third speaker says each of these, of the others every second


def mood(line):
    for m in ("!!", "!", "~", "?"):
        if line.startswith(m): return m, line[len(m):]
    return "", line


def lines_of(who, what):
    """(number, line) for everything this speaker says in a situation."""
    k, every = list(SPEAKERS).index(who), 3 if what in SELDOM else 2
    all_ = LINES[what].split("\n")
    # the second half of the speakers starts one later, so the three of one sex between them say every line
    return [(i, l) for i, l in enumerate(all_) if (i + k + (k // 3 if every == 2 else 0)) % every == 0]


def ready(x, m):
    pace, up, press, loud = MOODS[m]
    if up:
        f = 2 ** (up / 12)
        x = resample_poly(x, 1000, int(round(1000 * f)))
    x = sosfilt(butter(2, 90, "high", fs=RATE, output="sos"), x)
    if press:
        # more of what carries over a street, and an even, strained level
        x = x + press * .9 * sosfilt(butter(2, [1500, 4200], "band", fs=RATE, output="sos"), x)
        env = np.sqrt(np.convolve(x * x, np.ones(480) / 480, "same") + 1e-7)
        x = x * (env.max() / np.maximum(env, env.max() * .06)) ** (.35 * press)
        x = np.tanh(x / (np.abs(x).max() + 1e-6) * (1 + 1.8 * press))
    env = np.convolve(np.abs(x), np.ones(240) / 240, "same")
    on = np.nonzero(env > env.max() * .03)[0]
    x = x[max(0, on[0] - 480): on[-1] + 1900].copy()
    n = 240; x[:n] *= np.linspace(0, 1, n); x[-1200:] *= np.linspace(1, 0, 1200)
    loudest = np.sort(np.abs(x))[-int(len(x) * .4):]
    x *= 10 ** (loud / 20) / np.sqrt(np.mean(loudest ** 2))
    top = np.abs(x).max()
    return x * min(1, .97 / top)


if __name__ == "__main__":
    models, out = sys.argv[1:3]
    part, parts = map(int, (sys.argv[3] if len(sys.argv) > 3 else "0/1").split("/"))
    only = sys.argv[4] if len(sys.argv) > 4 else None
    k = Kokoro(os.path.join(models, "kokoro.onnx"), os.path.join(models, "voices.bin"))
    jobs = [(w, s, i, l) for w in SPEAKERS for s in LINES if only in (None, s) for i, l in lines_of(w, s)][part::parts]
    for w, s, i, l in jobs:
        m, text = mood(l)
        to = os.path.join(out, w, f"{s}_{i:02d}.wav")
        if os.path.exists(to): continue
        voice, lang, pace = SPEAKERS[w]
        p, up, _, _ = MOODS[m]
        x, r = k.create(text, voice=voice, speed=pace * p / 2 ** (up / 12), lang=lang)
        os.makedirs(os.path.dirname(to), exist_ok=True)
        sf.write(to, ready(np.asarray(x, float), m), RATE)
    print("done", len(jobs))
