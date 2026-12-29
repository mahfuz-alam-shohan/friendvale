"""What years do to a town, in one small sheet the whole town shares (Building.shader lays it over the world, 8 m a repeat):
red: soft blotches; green: rain marks running down; blue: cracks; alpha: fallen leaves (how bright a leaf is; 0 = none).
Made here from numbers only, no photo.

    python3 tools/art/wear.py <out folder>
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

S = 1024


def noise(kx, ky, seed):
    """Smooth noise that repeats, kx by ky hills."""
    r = np.random.default_rng(seed).random((ky, kx)); g = np.tile(r, (3, 3)); im = Image.fromarray((g * 255).astype("u1")).resize((3 * S, 3 * S), Image.BICUBIC).crop((S, S, 2 * S, 2 * S))
    return np.asarray(im, float) / 255


def level(a, lo=1, hi=99):
    p, q = np.percentile(a, (lo, hi)); return np.clip((a - p) / (q - p), 0, 1)


def blotches():
    return level(.42 * noise(3, 3, 1) + .26 * noise(7, 7, 2) + .17 * noise(19, 19, 3) + .10 * noise(53, 53, 4) + .05 * noise(160, 160, 5))


def rain():
    """Streaks: narrow across, long down, each starting somewhere and fading out below."""
    a = level(.5 * noise(60, 3, 11) + .35 * noise(150, 4, 12) + .15 * noise(320, 9, 13)); return np.clip((a - .48) * 2.1, 0, 1) * (.55 + .45 * level(noise(6, 2, 14)))


def cracks():
    """Thin lines between uneven fields, most of them faded away, so that only some run on."""
    r = np.random.default_rng(21); pts = r.random((26, 2)) * S; yy, xx = np.mgrid[0:S, 0:S].astype(float)
    xx = xx + 46 * (noise(9, 9, 22) - .5) + 16 * (noise(40, 40, 23) - .5); yy = yy + 46 * (noise(9, 9, 24) - .5) + 16 * (noise(40, 40, 25) - .5); d1 = np.full((S, S), 1e9); d2 = d1.copy()
    for x, y in pts:
        dx = np.abs(xx - x) % S; dy = np.abs(yy - y) % S; d = np.hypot(np.minimum(dx, S - dx), np.minimum(dy, S - dy)); near = d < d1; d2 = np.where(near, d1, np.minimum(d2, d)); d1 = np.where(near, d, d1)
    line = np.clip(1.25 - (d2 - d1) / 2.6, 0, 1); keep = np.clip((level(noise(6, 6, 26)) - .52) * 5, 0, 1); return line * keep


def leaves(n=430):
    r = np.random.default_rng(31); K = 2; im = Image.new("L", (S * K, S * K), 0); d = ImageDraw.Draw(im); drift = level(noise(5, 5, 32))
    while n > 0:
        x, y = r.random(2) * S
        if r.random() > drift[int(y), int(x)] ** 2.2: continue
        n -= 1; L = r.uniform(2.6, 4.6); w = L * r.uniform(.42, .72); a = r.random() * math.tau; tone = int(r.uniform(105, 255))
        shape = [(L * math.cos(t), w * math.sin(t) * (1 - .35 * math.cos(t)) * (1 + .22 * math.cos(5 * t))) for t in np.linspace(0, math.tau, 18, endpoint=False)]
        for ox in (-S, 0, S):
            for oy in (-S, 0, S):
                if -20 < x + ox < S + 20 and -20 < y + oy < S + 20: d.polygon([((x + ox + px * math.cos(a) - py * math.sin(a)) * K, (y + oy + px * math.sin(a) + py * math.cos(a)) * K) for px, py in shape], fill=tone)
    return np.asarray(im.resize((S, S), Image.LANCZOS), float) / 255


if __name__ == "__main__":
    a = np.dstack([blotches(), rain(), cracks(), leaves()]); Image.fromarray((a.clip(0, 1) * 255 + .5).astype("u1"), "RGBA").save(sys.argv[1] + "/wear.png", optimize=True); print("means", a.mean((0, 1)).round(3))
