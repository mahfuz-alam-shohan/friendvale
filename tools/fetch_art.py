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
}
MAPS = {"albedo": ["Diffuse"], "normal": ["nor_gl"], "ao": ["AO"]}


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


def main(root):
    tex_root = os.path.join(root, "Assets", "_Friendvale", "Art", "Textures")
    credits_path = os.path.join(root, "docs", "art-credits.md")
    os.makedirs(tex_root, exist_ok=True)

    todo = [s for s in SLOTS if not os.path.exists(os.path.join(tex_root, s, "albedo.jpg"))]
    if not todo:
        print("[art] All textures present, nothing to download")
        return 0

    assets = get_json(f"{API}/assets?t=textures")
    used, credits = set(), []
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

    existing = open(credits_path).read() if os.path.exists(credits_path) else (
        "# Art credits\n\nAll textures are CC0 (public domain) from Poly Haven. Credit is not required, but given gladly.\n\n"
        "| Slot | Texture | Author | Source |\n|---|---|---|---|\n")
    with open(credits_path, "w") as f:
        f.write(existing + "\n".join(credits) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else "."))
