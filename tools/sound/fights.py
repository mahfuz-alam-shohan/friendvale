#!/usr/bin/env python3
"""Makes the sounds of a fist fight: three thuds of a fist on a jacket, and the wet slap of mayonnaise (docs/sound.md).

  python3 tools/sound/fights.py

Made from nothing with the tools of knocks.py. The same every time.
"""
import numpy as np
from scipy import signal

from knocks import SR, hiss, put, save, struck, band

rng = np.random.default_rng(29)


def punch(name, low, snap, n=0.32):
    """A body gives: a short low note that falls, cloth rubbing over it, a dull slap on top and no ring at all."""
    t = np.arange(int(n * SR)) / SR
    y = np.sin(2 * np.pi * (low * t + low * .9 * .018 * (1 - np.exp(-t / .018)))) * np.exp(-t / .055) * (1 - np.exp(-t / .0015))
    y += .5 * struck(len(t), [(low * 2.3, .025, .6), (low * 3.9, .014, .4)], .001)
    put(y, hiss(len(t), 260, 1500, .016), 0, .9)
    put(y, hiss(len(t), 1200, 4200, .006), .001, snap)
    put(y, hiss(len(t), 500, 2600, .035), .02, .16)            # the sleeve
    save(name, y, .7)


def bubble(f, up, fade):
    """A little pocket of air: a tone that climbs as it closes."""
    n = int(fade * 6 * SR)
    t = np.arange(n) / SR
    return np.sin(2 * np.pi * (f * t + f * up * t * t / (2 * fade * 6))) * np.exp(-t / fade) * (1 - np.exp(-t / .001))


def splat(name, seed, n=0.62):
    """Thick and wet: a flat slap, then a squelch whose vowel opens and shuts, then a few drops falling."""
    global rng
    rng = np.random.default_rng(seed)
    y = np.zeros(int(n * SR))
    put(y, hiss(len(y), 200, 2600, .012), 0, 1.0)
    put(y, struck(len(y), [(120, .03, .6), (190, .022, .4)], .001), 0)
    m = int(.3 * SR)
    t = np.arange(m) / SR
    # The squelch: noise let through in fast, uneven gulps, by a throat that moves.
    gulps = np.interp(t, np.sort(rng.uniform(0, .3, 26)), rng.uniform(0, 1, 26) ** 2)
    raw = rng.normal(size=m)
    out = np.zeros(m)
    step = 480
    for i in range(0, m, step):
        k = min(m, i + step * 2)
        w = np.hanning(step * 2)[:k - i]
        c = 520 + 900 * np.sin(np.pi * min(1, i / m * 1.3)) ** 2 + rng.uniform(-90, 90)
        out[i:k] += band(raw[max(0, i - 400):k], c * .8, c * 1.25)[-(k - i):] * w
    put(y, out * gulps * np.exp(-t / .13), .018, 2.2)
    for at in np.sort(rng.uniform(.03, .28, 11)): put(y, bubble(rng.uniform(380, 1100), rng.uniform(.5, 1.6), rng.uniform(.006, .016)), at, rng.uniform(.15, .42))
    for at in rng.uniform(.3, .52, 3): put(y, bubble(rng.uniform(700, 1500), .8, .007), at, rng.uniform(.08, .18))
    save(name, signal.sosfilt(signal.butter(1, 6500, 'low', fs=SR, output='sos'), y), .62)


if __name__ == '__main__':
    punch('punch_1', 74, .5)
    punch('punch_2', 88, .75)
    punch('punch_3', 63, .35, .36)
    for i in range(3): splat(f'mayo_splat_{i + 1}', 5 + i)
