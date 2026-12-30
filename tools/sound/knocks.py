#!/usr/bin/env python3
"""Makes the knocks: cars bumping into things, and bins, signs, cones and balls being hit (docs/sound.md).

  python3 tools/sound/knocks.py

Made from nothing: struck modes (each a tone that fades) and bursts of noise. Needs numpy and scipy. The same every time.
"""
import os
import wave

import numpy as np
from scipy import signal

SR = 48000
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/_Friendvale/Art/Sound/Resources/Sound')
rng = np.random.default_rng(11)


def band(x, lo, hi):
    return signal.sosfilt(signal.butter(2, (lo, hi), 'band', fs=SR, output='sos'), x)


def struck(n, modes, bite=0.0005):
    """(Hz, seconds to fade, loudness) each."""
    t = np.arange(n) / SR
    return sum(a * np.sin(2 * np.pi * f * t + rng.uniform(0, 0.8)) * np.exp(-t / d) for f, d, a in modes) * (1 - np.exp(-t / bite))


def hiss(n, lo, hi, fade):
    return band(rng.normal(size=n), lo, hi) * np.exp(-np.arange(n) / SR / fade)


def put(y, x, at, loud=1.0):
    i = int(at * SR)
    n = min(len(x), len(y) - i)
    y[i:i + n] += x[:n] * loud


def save(name, y, peak):
    m = int(0.04 * SR)
    y = y.copy()
    y[-m:] *= np.linspace(1, 0, m) ** 2
    y = np.tanh(y / np.abs(y).max() * 1.5)
    y *= peak / np.abs(y).max()
    data = (y * 32767).round().astype('<i2')
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(data.tobytes())


def crash(name, hard, n=0.9):
    """A car's body: the deep thump of its weight, sheet metal and bumper giving way, then bits that rattle."""
    y = np.zeros(int(n * SR))
    k = len(y)
    put(y, struck(k, [(52, .09, 1.0), (83, .07, .8), (131, .05, .5)], .002), 0)
    put(y, struck(k, [(f * rng.uniform(.97, 1.03), rng.uniform(.03, .08), a) for f, a in ((240, .34), (377, .26), (561, .2), (842, .13), (1310, .08), (2080, .05))]), .003)
    put(y, hiss(k, 180, 2400, .05), 0, .55 * hard)
    at = .012
    while at < .16 * hard:                                  # plastic and sheet crumple in many small steps
        m = int(.03 * SR)
        put(y, hiss(m, rng.uniform(400, 900), rng.uniform(1800, 4200), rng.uniform(.004, .012)), at, rng.uniform(.2, .6) * (1 - at / (.2 * hard)))
        at += rng.exponential(.009)
    for at in np.sort(rng.uniform(.1, .45, int(5 * hard))):  # what is loose settles again
        m = int(.09 * SR)
        put(y, struck(m, [(rng.uniform(700, 1500), .012, .1), (rng.uniform(2000, 3600), .007, .06)]), at, 1 - at)
    save(name, y, .8)


if __name__ == '__main__':
    crash('crash_1', 1.0)
    crash('crash_2', 1.5)
    n = int(.8 * SR)
    # A bin or a signpost: thin steel, a few clear tones that die quickly, and a second, softer touch.
    y = struck(n, [(196, .10, .5), (318, .13, .5), (547, .11, .42), (903, .09, .3), (1466, .06, .2), (2370, .04, .12), (3890, .02, .07)])
    put(y, hiss(n, 700, 6000, .006), 0, .5)
    put(y, struck(int(.4 * SR), [(322, .07, .2), (912, .05, .14), (1490, .03, .09)]), .17)
    save('knock_metal', y, .6)
    y = struck(n, [(142, .03, .8), (268, .028, .6), (431, .02, .45), (760, .012, .25), (1240, .007, .12)])
    put(y, hiss(n, 300, 3000, .008), 0, .5)
    save('knock_wood', y[:int(.35 * SR)], .6)
    # A cone: soft plastic, hollow and dull.
    y = struck(n, [(118, .03, .9), (205, .024, .7), (340, .014, .35), (620, .007, .15)], .0015)
    put(y, hiss(n, 200, 1500, .014), 0, .5)
    save('knock_soft', y[:int(.3 * SR)], .5)
    # A football: a round low note that falls a little, and the slap of the skin.
    t = np.arange(int(.35 * SR)) / SR
    y = np.sin(2 * np.pi * (165 * t + 45 * .02 * (1 - np.exp(-t / .02)))) * np.exp(-t / .045) + .35 * np.sin(2 * np.pi * 372 * t) * np.exp(-t / .02)
    put(y, hiss(len(y), 500, 3500, .005), 0, .55)
    save('knock_ball', y, .5)
