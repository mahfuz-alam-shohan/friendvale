#!/usr/bin/env python3
"""Puts what is written and recorded for the street into the game: talks and telephone calls (Dialogue.cs) and what single people say (Speech.cs).
Makes the lines about equally loud, packs them as ogg in Art/Sound/Resources/Say/talks_<language> and street_<language>, and writes the tables
of the same names in Data/Townsfolk/Resources/Townsfolk.

  python3 tools/voices/talks.py <folder with the recordings: <language>/<talk>_01.wav, <language>/<voice>_<situation>_00.wav ...> [language ...]

The words are in tools/voices/talks/<language>.txt and tools/voices/street/<language>.txt; what has no recording is left out. Needs numpy, soundfile, ffmpeg."""
import hashlib, os, subprocess, sys
import numpy as np, soundfile as sf

repo = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../..")
base = os.path.join(repo, "Assets/_Friendvale")
FOLDER = "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n"
AIM, KEEP, MOST = -15., .5, .89      # loudness in dB, how much of a line's own difference stays, peak


def meta(path, more=""):
    if os.path.exists(path + ".meta"): return
    guid = hashlib.md5(("friendvale say " + os.path.relpath(path, repo)).encode()).hexdigest()
    open(path + ".meta", "w").write(f"fileFormatVersion: 2\nguid: {guid}\n{more}")


def level(x, r):
    n = r // 20
    rms = np.sqrt((x[:len(x) // n * n].reshape(-1, n) ** 2).mean(1))
    db = 20 * np.log10(np.percentile(rms, 95) + 1e-9)
    y = x * 10 ** ((AIM + (np.clip(db, AIM - 6, AIM + 6) - AIM) * KEEP - db) / 20)
    # a soft limit: what goes over is turned down for a moment, not cut
    over = np.maximum(1, np.abs(y) / MOST)
    w = r // 200
    from scipy.ndimage import maximum_filter1d, uniform_filter1d
    return y / uniform_filter1d(maximum_filter1d(over, 2 * w + 1), 2 * w + 1)


def loudness(x, r):
    step = r // 25
    l = np.sqrt((np.pad(x, (0, -len(x) % step)).reshape(-1, step) ** 2).mean(1))
    l = np.clip(l / (np.percentile(l, 92) + 1e-6), 0, 1) ** .8
    l[l < .12] = 0
    return "".join(chr(65 + int(round(v * 25))) for v in l)


def outdoors(x, r):
    """Takes the studio out of a voice: less of the chest that only a near microphone hears, a little less air, and two faint, dull answers from the houses."""
    from scipy.signal import butter, sosfilt
    x = sosfilt(butter(2, 130, "high", fs=r, output="sos"), x)
    x = 0.75 * x + 0.25 * sosfilt(butter(1, 5000, "low", fs=r, output="sos"), x)
    dull = sosfilt(butter(2, [250, 2400], "band", fs=r, output="sos"), x)
    y = x.copy()
    for wait, loud in (0.043, 0.11), (0.097, 0.07):
        n = int(wait * r)
        if n < len(x): y[n:] += loud * dull[:-n]
    return y


def clip(wav, to, name):
    """One recording into the game; its seconds and loudness."""
    x, r = sf.read(wav)
    x = level(outdoors(x if x.ndim == 1 else x.mean(1), r), r)
    out = os.path.join(to, name + ".ogg")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(r), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact",
                    "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "6", out], input=x.astype("<f4").tobytes(), check=True)
    meta(out)
    return f"{len(x) / r:.2f}", loudness(x, r)


def begin(kind):
    to = os.path.join(base, "Art/Sound/Resources/Say", kind)
    os.makedirs(to, exist_ok=True); meta(to, FOLDER)
    return to


def finish(kind, to, rows, kept):
    for f in os.listdir(to):
        if f.endswith(".ogg") and f[:-4] not in kept:
            os.remove(os.path.join(to, f)); os.remove(os.path.join(to, f + ".meta"))
    table = os.path.join(base, f"Data/Townsfolk/Resources/Townsfolk/{kind}.txt")
    open(table, "w", encoding="utf-8").write("\n".join(rows) + "\n")
    meta(table)
    print(kind, len(kept), "lines")


def street(folder, code):
    kind = "street_" + code
    to, rows, kept, many = begin(kind), [], set(), {}
    for row in open(os.path.join(repo, "tools/voices/street", code + ".txt"), encoding="utf-8"):
        row = row.strip()
        if not row or row[0] == "#": continue
        who, what, words = row.split(" ", 2)
        n = many.get((who, what), 0); many[who, what] = n + 1
        wav = os.path.join(folder, code, f"{who}_{what}_{n:02}.wav")
        if not os.path.exists(wav): continue
        seconds, loud = clip(wav, to, f"{who}_{what}_{n:02}")
        kept.add(f"{who}_{what}_{n:02}"); rows.append(f"{who}/{what}_{n:02} {seconds} {loud} {words}")
    finish(kind, to, rows, kept)


def main(folder, codes):
    for code in codes:
        street(folder, code)
        kind = "talks_" + code
        to = begin(kind)
        rows, name, n, kept = [], None, 0, set()
        for row in open(os.path.join(repo, "tools/voices/talks", code + ".txt"), encoding="utf-8"):
            row = row.strip()
            if not row or row[0] == "#": continue
            if row[0] == "=":
                name, n = row.split()[1], 0
                there = os.path.exists(os.path.join(folder, code, name + "_01.wav"))
                if there: rows.append(row)
                continue
            if not there: continue
            n += 1
            who, pause, move, words = row.split(" ", 3)
            seconds, loud = clip(os.path.join(folder, code, f"{name}_{n:02}.wav"), to, f"{name}_{n:02}")
            kept.add(f"{name}_{n:02}")
            rows.append(f"{who} {pause} {seconds} {move} {loud} {words}")
        finish(kind, to, rows, kept)


main(sys.argv[1], sys.argv[2:] or ["en", "bn"])
