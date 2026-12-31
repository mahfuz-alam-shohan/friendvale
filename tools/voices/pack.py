"""Puts the recordings into the game: small ogg files in Art/Sound/Resources/Say and one row each in speech.txt (length, and how loud from
moment to moment for the jaw).  python pack.py <recordings> <repo> [list of recordings to leave out]"""
import sys, os, glob, subprocess, hashlib
from concurrent.futures import ThreadPoolExecutor
import numpy as np, soundfile as sf

say, repo = sys.argv[1:3]
skip = set(open(sys.argv[3]).read().split()) if len(sys.argv) > 3 else set()
base = os.path.join(repo, "Assets/_Friendvale")
to, table = os.path.join(base, "Art/Sound/Resources/Say"), os.path.join(base, "Data/Townsfolk/Resources/Townsfolk/speech.txt")
os.makedirs(to, exist_ok=True)


def meta(path, more):
    if os.path.exists(path + ".meta"): return
    guid = hashlib.md5(("friendvale say " + os.path.relpath(path, repo)).encode()).hexdigest()
    open(path + ".meta", "w").write(f"fileFormatVersion: 2\nguid: {guid}\n{more}")


FOLDER = "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n"
names = sorted(os.path.relpath(f, say)[:-4] for f in glob.glob(os.path.join(say, "??", "*.wav")))
names = [n for n in names if n not in skip]
old = {os.path.relpath(f, to)[:-4] for f in glob.glob(os.path.join(to, "??", "*.ogg"))}
for n in old - set(names):
    for e in (".ogg", ".ogg.meta"): os.remove(os.path.join(to, n + e))
meta(to, FOLDER)
for w in {n[:2] for n in names}:
    os.makedirs(os.path.join(to, w), exist_ok=True); meta(os.path.join(to, w), FOLDER)


def one(n):
    src, dst = os.path.join(say, n + ".wav"), os.path.join(to, n + ".ogg")
    if not os.path.exists(dst) or os.path.getmtime(dst) < os.path.getmtime(src):
        # as Unity packs them again, these stay a good deal better than what the phone gets
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", src, "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "6", dst], check=True)
    meta(dst, "")
    x, r = sf.read(src)
    step = r // 25
    x = np.pad(x, (0, -len(x) % step)).reshape(-1, step)
    loud = np.sqrt((x ** 2).mean(1))
    loud = np.clip(loud / (np.percentile(loud, 92) + 1e-6), 0, 1) ** .8
    loud[loud < .12] = 0
    return f"{n} {x.size / r:.2f} " + "".join(chr(65 + int(round(v * 25))) for v in loud)


with ThreadPoolExecutor(4) as pool: rows = list(pool.map(one, names))
open(table, "w").write("\n".join(rows) + "\n")
print(len(rows), "recordings,", round(sum(float(r.split()[1]) for r in rows) / 60, 1), "minutes,", round(sum(os.path.getsize(os.path.join(to, n + ".ogg")) for n in names) / 1e6, 1), "MB in the repository")
