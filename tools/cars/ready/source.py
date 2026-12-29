"""Reads a ready-made car (one .glb file) into plain arrays. x runs to the car's left, y up, z forward, metres."""
import io
import json
import struct

import numpy as np
from PIL import Image

KIND = {5121: "u1", 5123: "u2", 5125: "u4", 5126: "f4"}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


class Car:
    """parts[node] = list of dict(material, V, N, U, T); mats[name] = the maker's material; at[node] = 4x4 place."""
    def __init__(s, path):
        b = open(path, "rb").read()
        whole = struct.unpack("<I", b[8:12])[0]
        if len(b) < whole:
            raise SystemExit(f"{path} is cut short")
        n = struct.unpack("<I", b[12:16])[0]
        j = s.j = json.loads(b[20:20 + n])
        s.bin = b[28 + n:]
        s.credit = j["asset"].get("copyright", "")
        s.images = {}
        s.mats = {m["name"]: m for m in j["materials"]}
        s.parts, s.at = {}, {}
        for node in j["nodes"]:
            M = np.eye(4)
            x, y, z, w = node.get("rotation", (0, 0, 0, 1))
            M[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
            M[:3, 3] = node.get("translation", (0, 0, 0))
            s.at[node["name"]] = M
            if "mesh" not in node:
                continue
            out = []
            for p in j["meshes"][node["mesh"]]["primitives"]:
                a = p["attributes"]
                V, N = s.read(a["POSITION"]), s.read(a["NORMAL"])
                U = s.read(a["TEXCOORD_0"]) if "TEXCOORD_0" in a else np.zeros((len(V), 2))
                out.append(dict(material=j["materials"][p["material"]]["name"], V=V, N=N, U=U, T=s.read(p["indices"]).reshape(-1, 3).astype(int)))
            s.parts[node["name"]] = out

    def read(s, i):
        a = s.j["accessors"][i]
        v = s.j["bufferViews"][a["bufferView"]]
        t, w = np.dtype(KIND[a["componentType"]]), WIDE[a["type"]]
        step = v.get("byteStride", t.itemsize * w)
        raw = np.frombuffer(s.bin, "u1", offset=v.get("byteOffset", 0) + a.get("byteOffset", 0), count=step * (a["count"] - 1) + t.itemsize * w)
        raw = np.lib.stride_tricks.as_strided(raw, (a["count"], t.itemsize * w), (step, 1))
        d = np.ascontiguousarray(raw).view(t).reshape(a["count"], w)
        if a.get("normalized"):
            d = d / np.iinfo(t).max
        return d.astype(float) if w > 1 else d[:, 0]

    def picture(s, texture):
        i = s.j["textures"][texture]["source"]
        if i not in s.images:
            v = s.j["bufferViews"][s.j["images"][i]["bufferView"]]
            o = v.get("byteOffset", 0)
            s.images[i] = np.asarray(Image.open(io.BytesIO(s.bin[o:o + v["byteLength"]])).convert("RGBA"), np.float32) / 255
        return s.images[i]

    def soup(s, node, keep=None, drop=(), place=False):
        """One mesh from many materials: V, N, U, T, and per triangle the material's name."""
        V, N, U, T, M, k = [], [], [], [], [], 0
        A = s.at[node] if place else np.eye(4)
        for p in s.parts[node]:
            if (keep is not None and p["material"] not in keep) or p["material"] in drop:
                continue
            V.append(p["V"] @ A[:3, :3].T + A[:3, 3]); N.append(p["N"] @ A[:3, :3].T); U.append(p["U"]); T.append(p["T"] + k)
            M += [p["material"]] * len(p["T"])
            k += len(p["V"])
        return np.concatenate(V), np.concatenate(N), np.concatenate(U), np.concatenate(T), np.array(M)
