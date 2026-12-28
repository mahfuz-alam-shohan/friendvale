#!/usr/bin/env python3
"""Download free CC0 photo textures from Poly Haven for Friendvale.

Runs on GitHub's machine (the Unity check). For each material slot it picks a Poly Haven
texture by name, downloads the 1k colour, normal (OpenGL) and ambient-occlusion maps into
Assets/_Friendvale/Art/Textures/<slot>/, and writes docs/art-credits.md.
Slots that already have their files are skipped, so it only downloads once.

Usage: python3 -I tools/fetch_art.py <repo root>
"""
import json
import os
import sys
import urllib.request

API = "https://api.polyhaven.com"
UA = {"User-Agent": "friendvale-ci/1.0"}

# slot -> words to look for in Poly Haven texture ids, best first
SLOTS = {
    "Ground": ["aerial_grass_rock", "grass_path", "forrest_ground", "forest_ground", "grass"],
    "Path":   ["dirt_floor", "brown_mud", "dry_ground", "gravel", "dirt"],
    "Wall":   ["white_plaster", "painted_plaster", "plaster", "stucco"],
    "Roof":   ["roof_tiles", "clay_roof", "roof"],
    "Wood":   ["weathered_planks", "wood_planks", "plank", "wood"],
    "Bark":   ["bark_willow", "pine_bark", "bark_brown", "bark"],
    "Cobble": ["cobblestone_floor", "cobblestone", "cobble"],
    "Brick":  ["red_brick", "brick_wall", "brick"],
    "Road":   ["asphalt", "road"],
    "Stone":  ["castle_wall", "stone_wall", "rock_wall", "stone"],
    "Leaves": ["forest_leaves", "leaves", "hedge", "moss"],
    "Paving": ["paving_stones", "pavement", "concrete_pavers", "concrete_floor", "concrete"],
    "Rock":   ["rock_face", "rocky_terrain", "rock_boulder", "aerial_rocks", "rocks_ground", "rock"],
}
MAPS = {"albedo": ["Diffuse"], "normal": ["nor_gl"], "ao": ["AO"]}

# Skies (HDRI photos of the real sky), one per set time of day.
# slot -> (Poly Haven categories, one of which must match; words that earn extra points)
SKIES = {
    "Morning": (["morning-afternoon", "sunrise-sunset"], ["morning", "dawn", "partly cloudy"]),
    "Noon":    (["midday"], ["partly cloudy", "noon"]),
    "Evening": (["sunrise-sunset"], ["sunset", "partly cloudy"]),
    "Night":   (["night"], ["clear", "moon", "stars"]),
}
AVOID = ["indoor", "studio", "urban", "artificial light"]

# Chosen by eye, best first; the scoring above is only used if none of these exist any more.
SKY_PICKS = {
    "Morning": ["citrus_orchard_puresky", "autumn_field_puresky"],
    "Noon":    ["kloofendal_48d_partly_cloudy_puresky", "farm_field_puresky", "aristea_wreck_puresky"],
    "Evening": ["evening_road_01_puresky", "belfast_sunset_puresky"],
    "Night":   ["qwantani_night_puresky", "kloppenheim_02_puresky"],
}


def get_json(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
        return json.load(r)


def download(url, path):
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120) as r:
        data = r.read()
    with open(path, "wb") as f:
        f.write(data)
    return len(data)


def pick(assets, words, used):
    for w in words:
        for asset_id in sorted(assets):
            if w in asset_id and asset_id not in used:
                return asset_id
    return None


def sky_score(asset_id, info, cats, words):
    have = [c.lower() for c in info.get("categories", [])] + [t.lower() for t in info.get("tags", [])]
    if not any(c in have for c in cats):
        return None
    score = 0
    if "puresky" in asset_id:
        score += 100  # sky only, no buildings or trees below the horizon
    if "skies" in have:
        score += 40
    if "nature" in have:
        score += 10
    for w in words:
        if w in have or w.replace(" ", "_") in asset_id:
            score += 15
    for w in AVOID:
        if w in have:
            score -= 60
    return score


def fetch_skies(root, credits):
    sky_root = os.path.join(root, "Assets", "_Friendvale", "Art", "Sky")
    assets = get_json(f"{API}/assets?t=hdris")
    used = set()
    for slot in SKIES:
        best = next((a for a in SKY_PICKS[slot] if a in assets and a not in used), None)
        if best is None:
            cats, words = SKIES[slot]
            best_score = None
            for asset_id in sorted(assets):
                if asset_id in used:
                    continue
                sc = sky_score(asset_id, assets[asset_id], cats, words)
                if sc is not None and (best_score is None or sc > best_score):
                    best, best_score = asset_id, sc
        if best is None:
            print(f"[art] sky {slot}: nothing found", file=sys.stderr)
            return 1
        used.add(best)
        out = os.path.join(sky_root, slot)
        id_file = os.path.join(out, "sky.txt")
        if os.path.exists(os.path.join(out, "sky.hdr")) and os.path.exists(id_file) and open(id_file).read().strip() == best:
            continue
        files = get_json(f"{API}/files/{best}")
        hdri = files.get("hdri", {})
        res = hdri.get("2k") or hdri.get("1k")
        url = res["hdr"]["url"]
        os.makedirs(out, exist_ok=True)
        size = download(url, os.path.join(out, "sky.hdr"))
        with open(id_file, "w") as f:
            f.write(best + "\n")
        print(f"[art] sky {slot}: {best} {size // 1024} KB")
        info = assets[best]
        authors = ", ".join(info.get("authors", {}).keys()) or "Poly Haven"
        credits.append(f"| Sky {slot} | {info.get('name', best)} | {authors} | https://polyhaven.com/a/{best} |")
    return 0


def main(root):
    tex_root = os.path.join(root, "Assets", "_Friendvale", "Art", "Textures")
    credits_path = os.path.join(root, "docs", "art-credits.md")
    os.makedirs(tex_root, exist_ok=True)

    credits = []
    if fetch_skies(root, credits) != 0:
        return 1

    todo = [s for s in SLOTS if not os.path.exists(os.path.join(tex_root, s, "albedo.jpg"))]
    assets = get_json(f"{API}/assets?t=textures") if todo else {}
    used = set()
    for slot in SLOTS:
        if slot not in todo:
            continue
        asset_id = pick(assets, SLOTS[slot], used)
        if asset_id is None:
            print(f"[art] {slot}: no matching texture found", file=sys.stderr)
            return 1
        used.add(asset_id)
        files = get_json(f"{API}/files/{asset_id}")
        out = os.path.join(tex_root, slot)
        os.makedirs(out, exist_ok=True)
        for name, keys in MAPS.items():
            entry = next((files[k] for k in keys if k in files), None)
            if entry is None:
                print(f"[art] {slot}: {asset_id} has no {name} map, skipped")
                continue
            res = entry.get("1k") or entry.get("2k")
            url = res["jpg"]["url"]
            size = download(url, os.path.join(out, f"{name}.jpg"))
            print(f"[art] {slot}: {asset_id} {name} {size // 1024} KB")
        info = assets[asset_id]
        authors = ", ".join(info.get("authors", {}).keys()) or "Poly Haven"
        credits.append(f"| {slot} | {info.get('name', asset_id)} | {authors} | https://polyhaven.com/a/{asset_id} |")

    if not credits:
        print("[art] Nothing new to download")
        return 0
    replaced = {row.split("|")[1].strip() for row in credits}
    existing = open(credits_path).read() if os.path.exists(credits_path) else (
        "# Art credits\n\nAll textures are CC0 (public domain) from Poly Haven. Credit is not required, but given gladly.\n\n"
        "| Slot | Texture | Author | Source |\n|---|---|---|---|\n")
    kept = [line for line in existing.splitlines()
            if not (line.startswith("| ") and line.split("|")[1].strip() in replaced)]
    with open(credits_path, "w") as f:
        f.write("\n".join(kept).rstrip("\n") + "\n" + "\n".join(credits) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else "."))
