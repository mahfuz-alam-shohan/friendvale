"""Makes the four grounds of the wild land in one 2 x 2 sheet of 1024 px: lawn, meadow, forest floor, stony.
Shadows between blades and stones are already in the colour. Source photos: CC0 (docs/art-credits.md).

    python3 tools/art/pack_land.py <folder with the CC0 texture sets> <out folder> <Art/Building folder>
"""
import sys
import numpy as np
from PIL import Image

src, out, building = sys.argv[1:4]
S = 1024
LANES = .2
lin = lambda a: np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
srgb = lambda a: np.where(a <= .0031308, a * 12.92, 1.055 * np.clip(a, 0, 1) ** (1 / 2.4) - .055)


def load(d, f="albedo", mode="RGB"):
    return np.asarray(Image.open(f"{src}/{d}/{f}.jpg").convert(mode).resize((S, S), Image.LANCZOS)).astype(float) / 255


def ground(d, mean, keep, contrast=1.0, flatten=0.0):
    a = lin(load(d)) * (.4 + .6 * load(d, "ao", "L"))[..., None]
    if flatten:  # big blotches would show as repeats on open land
        from scipy.ndimage import gaussian_filter
        big = np.dstack([gaussian_filter(a[..., i], 90, mode="wrap") for i in range(3)])
        a = a * (a.mean((0, 1)) / big) ** flatten
    m = a.mean((0, 1)); t = lin(np.array(mean) / 255)
    g = a @ [.2126, .7152, .0722]; soft = t * (g / g.mean())[..., None]; own = a * (t / m)
    a = soft * (1 - keep) + own * keep
    return t + (a - t) * contrast


# The lawn is the very layer the streets' verges use, so both meet without a line. Layer 16 of a 4 x 5 sheet.
sheet = Image.open(building + "/buildings_albedo.jpg"); w = sheet.width // 4; h = sheet.height // 5
lawn = np.asarray(sheet.crop((0, 4 * h, w, 5 * h)).resize((S, S), Image.LANCZOS)).astype(float) / 255
# The mower's lanes, two metres wide, the blades laid away and back: in the picture, so they cost the phone nothing and melt away far off by themselves.
lane = np.clip(np.abs((np.arange(S) + .5) / S - .5) * 7 - 1.25, 0, 1) - .5
lawn = srgb(lin(lawn) * (1 + lane * LANES)[None, :, None])
meadow = ground("Grass004", (79, 112, 33), .40, .9, .75)
wood = ground("winter_leaves", (112, 92, 62), .8, 1.0, .8) * .62 + ground("forrest_ground_01", (82, 104, 36), .7, 1.0, .8) * .38
stone = ground("gravel_ground_01", (134, 128, 112), .5, 1.1, .8) * .7 + ground("rocky_terrain_02", (110, 112, 72), .7, 1, .8) * .3
layers = [lawn, srgb(meadow), srgb(wood), srgb(stone)]
W = Image.new("RGB", (2 * S, 2 * S))
for i, a in enumerate(layers):
    im = Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")); W.paste(im, (i % 2 * S, i // 2 * S)); print(i, np.round(srgb(lin(np.asarray(im) / 255.).mean((0, 1))) * 255))
W.save(out + "/land.jpg", quality=93, subsampling=0)
