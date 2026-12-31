#!/usr/bin/env python3
"""Puts written and recorded talks of two into the game (Code/Runtime/Townsfolk/Dialogue.cs): makes the lines of one talk equally loud, packs
them as ogg in Art/Sound/Resources/Say/talks_<language>, and writes Data/Townsfolk/Resources/Townsfolk/talks_<language>.txt.

  python3 tools/voices/talks.py <folder with the recordings: <language>/<talk>_01.wav ...> [language ...]

The words, pauses and moves are in tools/voices/talks/<language>.txt; a talk without recordings is left out. Needs numpy, soundfile, ffmpeg."""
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


def main(folder, codes):
    for code in codes:
        to = os.path.join(base, "Art/Sound/Resources/Say/talks_" + code)
        os.makedirs(to, exist_ok=True); meta(to, FOLDER)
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
            clip = f"{name}_{n:02}"
            x, r = sf.read(os.path.join(folder, code, clip + ".wav"))
            x = level(x if x.ndim == 1 else x.mean(1), r)
            out = os.path.join(to, clip + ".ogg")
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(r), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact",
                            "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "6", out], input=x.astype("<f4").tobytes(), check=True)
            meta(out); kept.add(clip + ".ogg")
            rows.append(f"{who} {pause} {len(x) / r:.2f} {move} {loudness(x, r)} {words}")
        for f in os.listdir(to):
            if f.endswith(".ogg") and f not in kept:
                os.remove(os.path.join(to, f)); os.remove(os.path.join(to, f + ".meta"))
        table = os.path.join(base, f"Data/Townsfolk/Resources/Townsfolk/talks_{code}.txt")
        open(table, "w", encoding="utf-8").write("\n".join(rows) + "\n")
        meta(table)
        print(code, len(kept), "lines")


main(sys.argv[1], sys.argv[2:] or ["en", "bn"])
