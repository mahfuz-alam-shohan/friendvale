"""Draws the picture of the fountain's water (Water.shader): four plain numbers, no colours, all of them repeat. Red and green: which way a rippled
surface leans. Blue: thin threads of falling water. Alpha: broad ones, and foam. python3 water.py <out.png>"""
import sys

import numpy as np
from PIL import Image

N = 256
rng = np.random.default_rng(7)
f = np.fft.fftfreq(N) * N
FX, FY = np.meshgrid(f, f)


def cloud(wide, high):
    g = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-((FX * wide) ** 2 + (FY * high) ** 2) * 2 * (np.pi / N) ** 2)).real
    return (g - g.mean()) / g.std()


def soft(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


h = cloud(9, 9) + .3 * cloud(4.5, 4.5)
gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)), (np.roll(h, -1, 0) - np.roll(h, 1, 0))
most = np.percentile(np.hypot(gx, gy), 99)
thin = soft(-.3, 1.9, cloud(1.3, 13) + .5 * cloud(1, 4))
broad = soft(-.9, 1.7, cloud(4.5, 22) + .6 * cloud(2.2, 6))
out = np.stack([.5 + .5 * np.clip(gx / most, -1, 1), .5 + .5 * np.clip(gy / most, -1, 1), thin, broad], 2)
Image.fromarray((out * 255).round().astype(np.uint8), 'RGBA').save(sys.argv[1], optimize=True)
