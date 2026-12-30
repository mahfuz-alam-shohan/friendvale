"""Draws the sheet of Puffs.cs: 4 x 2 pictures of 256. Top row: two smokes, two flames. Bottom row: drop, mist, foam, glass. Colour is ready-mixed
with its cover (premultiplied); flames have next to no cover, so they only add light. python3 puffs.py <out.png>"""
import sys

import numpy as np
from PIL import Image

N = 256
rng = np.random.default_rng(12)
y, x = np.mgrid[0:N, 0:N] / (N - 1) * 2 - 1
r = np.hypot(x, y)
f = np.fft.fftfreq(N) * N
FX, FY = np.meshgrid(f, f)


def cloud(size):
    g = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-((FX * size) ** 2 + (FY * size) ** 2) * 2 * (np.pi / N) ** 2)).real
    return (g - g.mean()) / g.std()


def soft(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def smoke():
    big = cloud(24)
    n = .60 * big + .26 * cloud(10) + .09 * cloud(4)
    d = 1 - r + .20 * n
    a = soft(.08, .75, d) * soft(1., .72, r)
    # Lit from above: billows are lighter on their upper side.
    h = d + .32 * big + .10 * cloud(11)
    gy = np.gradient(h, axis=0) * N / 2
    light = np.clip(.78 + .15 * np.tanh(gy * .45) + .05 * n, .35, 1)
    return np.dstack([light * a] * 3 + [a])


def flame():
    # A tongue: wide below, torn and pointed above; white-yellow inside, orange, then red at the rim.
    up = (1 - y) / 2                                 # 0 at the foot, 1 at the tip
    bend = .16 * np.sin(up * 5 + rng.uniform(0, 6)) * up
    wide = .62 * np.sqrt(np.clip(up * 3.2, 0, 1)) * (1 - up) ** .62 + .02
    n = .5 * cloud(16) + .3 * cloud(7)
    d = 1 - np.abs(x - bend) / wide + .30 * n - .35 * up
    d = d * soft(0, .10, up) * soft(1, .9, r)
    hot = np.clip(d, 0, 1.2)
    rgb = np.dstack([soft(0, .35, hot), soft(.12, .85, hot) * .72, soft(.55, 1.25, hot) * .42])
    a = soft(0, .5, hot) * .16
    return np.dstack([rgb * .9, a])


def drop():
    a = soft(1, .25, np.hypot(x / .55, y))
    shine = .75 + .5 * soft(.5, 0, np.hypot(x + .15, y + .35))
    return np.dstack([np.clip(shine * .86, 0, 1) * a, np.clip(shine * .93, 0, 1) * a, np.clip(shine, 0, 1) * a, a * .55])


def mist():
    n = .4 * cloud(14) + .3 * cloud(5)
    a = soft(0, 1, 1 - r + .16 * n) * soft(1, .7, r)
    return np.dstack([a * .95, a * .98, a, a])


def foam():
    a = np.zeros((N, N)); c = np.zeros((N, N))
    for _ in range(26):
        q, w, s = rng.uniform(0, .55), rng.uniform(0, 6.3), rng.uniform(.16, .36)
        d = np.hypot(x - np.cos(w) * q, y - np.sin(w) * q) / s
        m = soft(1, .85, d)
        ball = .80 + .20 * soft(.9, 0, np.hypot(x - np.cos(w) * q + s * .3, y - np.sin(w) * q + s * .35) / s) - .16 * soft(.6, 1, d)
        c = c * (1 - m) + ball * m; a = np.maximum(a, m)
    return np.dstack([c * a, c * a, c * a, a])


def glass():
    ang = np.arctan2(y, x)
    k = np.array([.92, .66, .85, .6, .9, .72]); s = np.array([0, 1.1, 2.0, 3.1, 4.2, 5.2])
    edge = np.interp(ang % (2 * np.pi), np.r_[s, 2 * np.pi], np.r_[k, k[0]])
    a = soft(1, .93, r / edge)
    face = np.where(x * .8 + y > .1, .55, .95)
    rim = soft(.72, .92, r / edge)
    v = np.clip(face * .8 + .35 * rim, 0, 1)
    return np.dstack([v * .86 * a, v * .96 * a, v * .93 * a, a * .75])


o = np.vstack([np.hstack([smoke(), smoke(), flame(), flame()]), np.hstack([drop(), mist(), foam(), glass()])])
Image.fromarray(np.round(np.clip(o, 0, 1) * 255).astype("u1"), "RGBA").save(sys.argv[1], optimize=True)
