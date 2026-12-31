"""Adds Bangla to the finished sheet (sheet.png + sheet.json): a shelf at its foot with every shape the game's Bangla words need, and for every
word which shapes stand where. Bangla letters join and move round each other, which takes a shaping library; the phone only looks words up.
Run last, after sheet.js and more_icons.py, and again whenever a Bangla text changes:

  python tools/menu/bangla.py <folder with anek-bangla-bengali-500, 600 and 800-normal.woff2> needs numpy, pillow, scipy, fonttools, brotli, uharfbuzz

The font is Anek Bangla (SIL Open Font License 1.1), from the npm package @fontsource/anek-bangla."""
import io, json, os, re, sys
import numpy as np
from PIL import Image, ImageDraw
from fontTools.ttLib import TTFont
from fontTools.pens.recordingPen import DecomposingRecordingPen
from scipy.ndimage import distance_transform_edt
import uharfbuzz as hb

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.join(HERE, "../../Assets/_Friendvale/")
OUT = GAME + "Art/Screens/Resources/Screens/"
UP, SPREAD, PAD, GAP, OWN = 8, 6, 7, 1, 0xE000
WORD = re.compile("[\u0980-\u09e5\u09f0-\u09ff\u200c\u200d]+")       # as Pen.Joins
SINGLE = [chr(c) for c in range(0x9e6, 0x9f0)] + ["\u0964", "\u0965", "\u09f3"]
WEIGHTS = {"800": 800, "600": 600, "500": 500}      # face of the sheet: weight of the font. Every word is in 600; the others have what words_bn.txt marks H or P


def texts(face):
    """Everything written in Bangla in the game: the screens' words, and the words of the talks (last on their rows)."""
    mark = {"800": "H", "500": "P"}.get(face, "")
    for row in open(OUT + "words_bn.txt", encoding="utf-8"):
        if " = " in row and row[0] != "#" and mark in row.split(" ")[0]: yield row.split(" = ", 1)[1]
    if mark: return
    yield "\u09ac\u09be\u0982\u09b2\u09be"          # the language's own name, in the settings
    for f, words in ("talks_bn", 5), ("street_bn", 3):
        for row in open(GAME + f"Data/Townsfolk/Resources/Townsfolk/{f}.txt", encoding="utf-8"):
            if row.strip() and row[0] != "=": yield row.rstrip("\n").split(" ", words)[words]


def outline(glyphs, name, k):
    pen = DecomposingRecordingPen(glyphs); glyphs[name].draw(pen)
    all_, now = [], []
    for op, q in pen.value:
        if op == "moveTo": now = [q[0]]
        elif op == "lineTo": now.append(q[0])
        elif op == "qCurveTo":
            on = now[-1]; q = list(q)
            for i, c in enumerate(q[:-1]):
                to = q[-1] if i == len(q) - 2 else ((c[0] + q[i + 1][0]) / 2, (c[1] + q[i + 1][1]) / 2)
                for t in np.linspace(0, 1, 9)[1:]: now.append(tuple((1 - t) ** 2 * on[d] + 2 * t * (1 - t) * c[d] + t * t * to[d] for d in (0, 1)))
                on = to
        elif op == "curveTo":
            a = now[-1]
            for t in np.linspace(0, 1, 13)[1:]: now.append(tuple((1 - t) ** 3 * a[d] + 3 * t * (1 - t) ** 2 * q[0][d] + 3 * t * t * (1 - t) * q[1][d] + t ** 3 * q[2][d] for d in (0, 1)))
        elif op in ("closePath", "endPath") and len(now) > 2: all_.append(np.array(now) * (k, -k))
    return all_


def field(lines):
    """Distance to the edge as sheet.js makes it; returns the picture and where its corner lies from the pen's place."""
    p = np.concatenate(lines)
    x0, y0 = np.floor(p.min(0)).astype(int) - PAD; x1, y1 = np.ceil(p.max(0)).astype(int) + PAD
    w, h = int(x1 - x0), int(y1 - y0)
    turns = np.zeros((h * UP, w * UP), "i2")
    for c in lines:
        im = Image.new("1", (w * UP, h * UP)); ImageDraw.Draw(im).polygon([tuple(v) for v in (c - (x0, y0)) * UP], fill=1)
        area = (c[:, 0] * np.roll(c[:, 1], -1) - np.roll(c[:, 0], -1) * c[:, 1]).sum()
        turns += np.asarray(im).astype("i2") * (1 if area > 0 else -1)
    on = turns != 0
    d = (distance_transform_edt(on) - distance_transform_edt(~on)).reshape(h, UP, w, UP).mean((1, 3)) / UP
    return np.clip(np.round(255 * (.5 + d / (2 * SPREAD))), 0, 255).astype("u1"), int(x0), int(y0)


def main(fonts):
    j = json.load(open(OUT + "sheet.json")); a = np.asarray(Image.open(OUT + "sheet.png")).copy()
    if j.get("bangla"): a = a[:j["bangla"]]                     # made before: take the old shelf off
    j["bangla"] = int(a.shape[0])
    todo = []
    for face in j["faces"]:
        face["glyphs"] = [g for g in face["glyphs"] if not (OWN <= g["c"] < OWN + 4096 or 0x964 <= g["c"] <= 0x9ff)]
        face["words"] = []
        words = sorted({w for t in texts(face["name"]) for w in WORD.findall(t)}, key=lambda w: [ord(c) for c in w])
        tt = TTFont(os.path.join(fonts, f"anek-bangla-bengali-{WEIGHTS[face['name']]}-normal.woff2")); tt.flavor = None
        raw = io.BytesIO(); tt.save(raw)
        font = hb.Font(hb.Face(raw.getvalue())); order = tt.getGlyphOrder(); glyphs = tt.getGlyphSet(); k = face["size"] / tt["head"].unitsPerEm
        codes = {}

        def shape(text):
            b = hb.Buffer(); b.add_str(text); b.guess_segment_properties(); hb.shape(font, b)
            if any(i.codepoint == 0 for i in b.glyph_infos): sys.exit(f"the font can't write {text}")
            return list(zip((order[i.codepoint] for i in b.glyph_infos), b.glyph_positions))

        def one(name, code, wide):
            lines = outline(glyphs, name, k)
            g = dict(c=code, x=0, y=0, w=0, h=0, ox=0, oy=0, a=round(wide * k, 2)); face["glyphs"].append(g)
            if lines: todo.append((g, field(lines)))

        for c in SINGLE:
            (name, p), = shape(c); one(name, ord(c), p.x_advance)
        for w in words:
            at, c, x, y = 0, [], [], []
            for name, p in shape(w):
                if name not in codes: codes[name] = OWN + len(codes); one(name, codes[name], 0)
                c.append(codes[name]); x.append(round((at + p.x_offset) * k, 2)); y.append(round(-p.y_offset * k, 2)); at += p.x_advance
            face["words"].append(dict(t=w, c=c, x=x, y=y, a=round(at * k, 2)))
        print(face["name"], len(words), "words,", len(codes), "shapes")
    # Tallest first, in rows.
    wide = a.shape[1]; todo.sort(key=lambda t: -t[1][0].shape[0]); x = y = tall = 0; places = []
    for g, (f, ox, oy) in todo:
        h, w = f.shape
        if x + w > wide: x = 0; y += tall + GAP; tall = 0
        places.append((x, y)); tall = max(tall, h)
        g.update(x=x, y=j["bangla"] + y, w=w, h=h, ox=ox, oy=oy); x += w + GAP
    shelf = np.zeros(((y + tall + 3) // 4 * 4, wide), "u1")
    for (x, y), (_, (f, _, _)) in zip(places, todo): shelf[y:y + f.shape[0], x:x + f.shape[1]] = f
    a = np.vstack([a, shelf]); j["h"] = int(a.shape[0])
    if j["h"] > 2048: sys.exit(f"the sheet would be {j['h']} tall")
    Image.fromarray(a).save(OUT + "sheet.png", optimize=True)
    open(OUT + "sheet.json", "w").write(json.dumps(j, separators=(",", ":"), ensure_ascii=False))
    print("sheet", a.shape)


main(sys.argv[1])
