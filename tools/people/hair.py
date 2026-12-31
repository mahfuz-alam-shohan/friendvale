"""Dark hair in the ready-made sheets is blacker than any real hair, so in shade it is one flat dark shape. This lifts it to a real dark
brown or black, keeps every strand and parts them more clearly, and lets the strands shine a little unevenly. Run once after parts.py,
on sheets as parts.py wrote them:  python3 tools/people/hair.py <repo> [<sheets as they came>]"""
import sys, numpy as np, cv2
from PIL import Image
LIGHT = .2126, .7152, .0722
WANT = dict(f02=.017, f03=.034, f04=.020, m01=.010, m02=.012, m03=.034, m04=.016)      # how much light the hair gives back; real black hair .015 to .025, dark brown .03 to .05
DARK = dict(m01=.019, m03=.05, m04=.035)      # how dark hair is at most, beside darker or lighter skin
SHORT = dict(m01=1., m02=.8)      # short hair shows no long strands: parted more, it looks like dust
def lin(c): c = c / 255.; return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055) * 255
def blur(x, s, m=None):
    if m is None: return cv2.GaussianBlur(x, (0, 0), s)
    return cv2.GaussianBlur(x * m, (0, 0), s) / np.maximum(cv2.GaussianBlur(m, (0, 0), s), 1e-3)
def on_head(rgb, dark=.055):
    """Where the head's own sheet shows hair: large dark parts. Not eyes, nostrils, brows, lips."""
    l = blur(rgb @ LIGHT, 5); k = (l < dark).astype(np.uint8); n, lab, st, mid = cv2.connectedComponentsWithStats(k); S = len(l); m = np.zeros_like(l)
    for i in range(1, n):
        if st[i][4] > .004 * S * S: m[lab == i] = 1
    m[int(.86 * S):, int(.17 * S):int(.37 * S)] = 0    # the eye
    return np.clip(blur(m, 3), 0, 1) * np.clip((dark * 2.9 - l) / (dark * 1.45), 0, 1)
def strands(rgb, m, want, power=1.2):
    l = np.maximum(rgb @ LIGHT, .0008); seen = m * (l > .001); base = np.exp(blur(np.log(l), 9, seen + 1e-4)); part = np.clip(l / base, .2, 3.)
    mean = np.exp((np.log(l) * seen).sum() / max(seen.sum(), 1)); lift = max(1., want / mean)
    # Bigger lights and darks are drawn a little nearer to each other, single strands further apart.
    new = np.clip((base / mean) ** .8 * mean * lift * part ** power, 0, .30)
    hue = rgb / l[..., None]; hue = np.clip(hue, .3, 2.2) * .5 + np.array([1.38, .93, .62]) * .5      # never grey
    shine = np.clip(.10 + .05 * blur(np.log2(part), 1.5), .04, .17)      # more than this and the sun turns black hair grey
    return hue * new[..., None], shine
def head(src, dst, name):
    a = np.asarray(Image.open(f"{src}/{name}_color.jpg").convert("RGB")).astype(float); c = lin(a); m = on_head(c, DARK.get(name, .055)); out, shine = strands(c, m, WANT[name], SHORT.get(name, 1.2))
    Image.fromarray(np.uint8(srgb(c + (out - c) * m[..., None]).round())).save(f"{dst}/{name}_color.jpg", quality=93, subsampling=0)
    b = np.asarray(Image.open(f"{src}/{name}_surface.jpg").convert("RGB")).astype(float); k = cv2.resize(m, b.shape[1::-1]); s = cv2.resize(shine, b.shape[1::-1]) * 255
    print(name, "hair on the head sheet", round(m.mean(), 3), "shine was", round((b[..., 2] * k).sum() / k.sum() / 255, 2)); b[..., 2] += (s - b[..., 2]) * k
    Image.fromarray(np.uint8(b.round())).save(f"{dst}/{name}_surface.jpg", quality=93, subsampling=0)
def cards(src, dst, name):
    a = np.asarray(Image.open(f"{src}/{name}_hair.png").convert("RGBA")).astype(float); c = lin(a[..., :3]); m = (a[..., 3] > 60).astype(float); out, _ = strands(c, m, WANT[name])
    keep = blur(m, 2)[..., None] > .02; a[..., :3] = np.where(keep, srgb(out), a[..., :3]); Image.fromarray(np.uint8(a.round())).save(f"{dst}/{name}_hair.png", optimize=True)
if __name__ == "__main__":
    import os; dst = sys.argv[1] + "/Assets/_Friendvale/Art/People/Resources/People/Sheets"; src = sys.argv[2] if len(sys.argv) > 2 else dst
    for n in WANT:
        head(src, dst, n)
        if os.path.exists(f"{src}/{n}_hair.png") and n != "m04": cards(src, dst, n)      # his are the peak of a cap
