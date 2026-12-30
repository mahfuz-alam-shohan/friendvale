"""What car paint, chrome and windows mirror, worked out ahead: python3 tools/cars/mirror.py
Reads tools/cars/ready/street.png (one row of trees and houses all round), writes Resources/Cars/mirror.bytes: a cube picture, 128 dots a side, 8 sizes, 4 bytes a dot,
size after size and in each the sides +x -x +y -y +z -z, rows from the top. Smaller sizes are what duller surfaces see.
rgb, as seen: how much of the light from the sides comes back (0 to 2.3); a: above the middle how much sky, below it how much ground. So one picture serves every time of day."""
import os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__)); CARS = HERE + "/../../Assets/_Friendvale/Art/Cars/Resources/Cars/"
SIDE = 128


def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def main():
    im = np.asarray(Image.open(HERE + "/ready/street.png").convert("RGBA")).astype(float) / 255
    im = np.concatenate([np.where(im[..., :3] <= .04045, im[..., :3] / 12.92, ((im[..., :3] + .055) / 1.055) ** 2.4), im[..., 3:]], 2)[::-1]      # light, first row at the foot
    sizes = [im]
    while min(sizes[-1].shape[:2]) > 1: p = sizes[-1]; sizes.append((p[::2, ::2] + p[1::2, ::2] + p[::2, 1::2] + p[1::2, 1::2]) / 4)

    def read(size, u, v):
        p = sizes[size]; h, w = p.shape[:2]; x, y = u * w - .5, np.clip(v * h - .5, 0, h - 1)
        x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int); fx, fy = (x - x0)[..., None], (y - y0)[..., None]; y1 = np.minimum(y0 + 1, h - 1)
        return (p[y0, x0 % w] * (1 - fx) + p[y0, (x0 + 1) % w] * fx) * (1 - fy) + (p[y1, x0 % w] * (1 - fx) + p[y1, (x0 + 1) % w] * fx) * fy

    out = b""
    n = SIDE; m = 0
    while n >= 1:
        blur = min(m / .6, 6.); smooth = 1 - blur / 6; many = max(1, 8 >> m)          # several looks a dot, or the edge of the road shows steps
        k = (np.arange(n * many) + .5) / (n * many) * 2 - 1; s, t = np.meshgrid(k, k); one = np.ones_like(s)
        for x, y, z in ((one, -t, -s), (-one, -t, s), (s, one, t), (s, -one, -t), (s, -t, one), (-s, -t, -one)):
            l = np.sqrt(x * x + y * y + z * z); x, y, z = x / l, y / l, z / l
            u, v = np.arctan2(x, z) / (2 * np.pi) + .5, np.clip(y * 1.6 + .5, 0, 1)
            a, f = int(blur), blur - int(blur); row = read(a, u, v) * (1 - f) + read(min(a + 1, 6), u, v) * f
            high, deep, cover = step(0, .6, y), step(.02, -.26 + .2 * smooth, y), np.where(y < -.05, 1, row[..., 3])
            side = (2.3 * (1 - high) * (1 - cover))[..., None] + row[..., :3] * ((1 - deep) * cover)[..., None]
            both = np.dstack([side, high * (1 - cover), deep * cover]).reshape(n, many, n, many, 5).mean((1, 3))
            c = np.clip(both[..., :3] / 2.3, 0, 1); c = np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
            out += np.dstack([np.rint(c * 255), 128 + np.rint(127 * (both[..., 3] - both[..., 4]))]).clip(0, 255).astype(np.uint8).tobytes()
        n //= 2; m += 1
    open(CARS + "mirror.bytes", "wb").write(out)
    print(len(out), "bytes")
    p = np.frombuffer(out, np.uint8)[:6 * SIDE * SIDE * 4].reshape(6, SIDE, SIDE, 4)
    Image.fromarray(np.concatenate([np.concatenate(list(p[..., :3]), 1), np.concatenate(list(np.repeat(p[..., 3:], 3, 3)), 1)])).save("/tmp/mirror.png")


if __name__ == "__main__": main()
