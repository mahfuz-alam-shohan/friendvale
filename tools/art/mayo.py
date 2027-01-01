"""Makes the mayonnaise's sheet: four shapes, 2 x 2. usage: mayo.py <repo>
Red and green: which way the surface leans; blue: how thick it lies; alpha: where it is, soft over three dots at the edge.
Nothing is copied from anywhere: drops and fingers are thrown by dice, melted together, and given a round thick edge."""
import sys, numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt as far, gaussian_filter as soft
S, K = 256, 3          # one shape, drawn three times as big
def field(drops, n):
    """drops: x, y, radius. How deep inside the melted shape every dot lies, in shape widths."""
    y, x = (np.mgrid[:n, :n] + .5) / n * 2 - 1; f = np.zeros((n, n))
    for a, b, r in drops: f += np.exp(-3.2 * ((x - a) ** 2 + (y - b) ** 2) / r ** 2)
    return f > np.exp(-3.2)
def fingers(d, many, lo, hi, core):
    out = [(0, 0, core)] + [(core * .6 * np.cos(a), core * .6 * np.sin(a), core * d.uniform(.5, .8)) for a in d.uniform(0, 6.28, 6)]
    for a in np.linspace(0, 2 * np.pi, many, endpoint=False) + d.uniform(-.42, .42, many):
        reach = lo + (hi - lo) * d.random() ** 1.7; w = d.uniform(.05, .15) * (1.25 - .5 * reach); bow = d.uniform(-.35, .35)
        for t in np.arange(core * .5, reach, .03): u = t / reach; q = a + bow * (u - .4); out.append((np.cos(q) * t, np.sin(q) * t, w * (1.75 - 1.05 * u ** .7)))
        q = a + bow * .6; out.append((np.cos(q) * reach, np.sin(q) * reach, w * d.uniform(.8, 1.12)))                       # the drop at its end
    for a in d.uniform(0, 6.28, 13): t = d.uniform(core * 1.5, .9); out.append((np.cos(a) * t, np.sin(a) * t, d.choice([.022, .03, .045, .065]) * d.uniform(.8, 1.2)))       # some that flew on
    return out
def shape(seed, kind):
    d = np.random.default_rng(seed); n = S * K
    if kind == "drop": drops = [(-.05, 0, .62), (.24, .2, .46), (-.3, .12, .42), (.05, -.3, .44)]
    elif kind == "pool": drops = [(0, 0, .5)] + [(d.uniform(.3, .52) * np.cos(a), d.uniform(.3, .52) * np.sin(a), d.uniform(.17, .34)) for a in np.linspace(0, 6.28, 9)[:-1]] + [(.8 * np.cos(a), .8 * np.sin(a), d.uniform(.04, .07)) for a in d.uniform(0, 6.28, 4)]
    else: drops = fingers(d, *kind)
    on = field(drops, n); deep = far(on) / n * 2; out = far(~on) / n * 2
    # Thick stuff: a steep round edge, then a slow hill, with the soft folds of something that was squeezed out.
    edge = np.sqrt(np.clip(1 - (1 - np.clip(deep / .10, 0, 1)) ** 2, 0, 1)); hill = soft(np.clip(deep / .5, 0, 1) ** .8, n * .035)
    y, x = np.mgrid[:n, :n] / n * 2 - 1; turn = np.arctan2(y, x); r = np.hypot(x, y)
    # One long squeeze from the bottle, wound up: a ridge that runs round and in.
    wave = 1.1 * soft(d.normal(0, 1, (n, n)), n * .09) * n * .2; fold = np.abs(np.sin((turn + r * {"pool": 17., "drop": 9.}.get(kind, 13.)) * .5 + wave)) ** .7
    h = .075 * edge + (.10 if kind != "drop" else .26) * hill + (.055 if kind == "pool" else .03 if kind == "drop" else .02) * soft(fold, n * .011) * np.clip(deep / .13, 0, 1) + .4 * soft(d.normal(0, 1, (n, n)), n * .03) * np.clip(deep / .1, 0, 1)
    h = soft(h, n * .006); gy, gx = np.gradient(h, 2 / n); N = np.stack([-gx, gy, np.ones_like(h)], -1); N /= np.linalg.norm(N, axis=-1, keepdims=True)
    small = lambda a: a.reshape(S, K, S, K, *a.shape[2:]).mean((1, 3))
    A = np.clip(.5 + (deep - out) * S / 2 / 2.2, 0, 1); b = 3 / S; m = lambda a: small(a)
    N, H, A = m(N), m(np.clip(h / .22, 0, 1)), m(A); rim = np.minimum.reduce([np.arange(S), np.arange(S)[::-1]]); e = np.clip(np.minimum(rim[:, None], rim[None]) / 4, 0, 1)
    return np.concatenate([N[..., :2] * .5 + .5, H[..., None], (A * e)[..., None]], -1)
def sheet():
    a, b, c, d = shape(3, (13, .40, .86, .36)), shape(12, (10, .46, .90, .29)), shape(21, "pool"), shape(5, "drop")
    return np.concatenate([np.concatenate([a, b], 1), np.concatenate([c, d], 1)], 0)
if __name__ == "__main__":
    im = Image.fromarray((sheet() * 255 + .5).astype(np.uint8), "RGBA"); im.save(sys.argv[1] + "/Assets/_Friendvale/Art/Effects/Resources/Effects/mayo.png", optimize=True)
