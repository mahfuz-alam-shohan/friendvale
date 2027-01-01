"""Listens to the recordings with Whisper (offline, sherpa-onnx's packed base.en model) and lists those it hears something else in than what
was written: a voice that slurs, swallows a word or loses its end.  python check.py <model folder> <recordings> <out.txt> [part/parts [an earlier list: only those]]"""
import sys, os, re, difflib
import numpy as np, soundfile as sf, sherpa_onnx
from make import mood, lines_of, SPEAKERS
from lines import LINES

models, say, out = sys.argv[1:4]
part, parts = map(int, (sys.argv[4] if len(sys.argv) > 4 else "0/1").split("/"))
b = os.path.join(models, "base.en-")
ear = sherpa_onnx.OfflineRecognizer.from_whisper(encoder=b + "encoder.int8.onnx", decoder=b + "decoder.int8.onnx", tokens=b + "tokens.txt", num_threads=1)
plain = lambda s: re.sub(r"[^a-z ]", "", s.lower().replace("mayonnaise", "mayo").replace("okay", "ok")).split()
jobs = [(w, s, i, mood(l)[1]) for w in SPEAKERS for s in LINES for i, l in lines_of(w, s)][part::parts]
if len(sys.argv) > 5: only = {l.split("\t")[1] for l in open(sys.argv[5])}; jobs = [j for j in jobs if f"{j[0]}/{j[1]}_{j[2]:02d}" in only]
def hear(x, r):
    t = ear.create_stream(); t.accept_waveform(r, x); ear.decode_stream(t); return t.result.text.strip()


with open(out, "w") as f:
    for w, s, i, text in jobs:
        name = f"{w}/{s}_{i:02d}"
        x, r = sf.read(os.path.join(say, name + ".wav"), dtype="float32")
        best, heard = -1, ""
        # Whisper stumbles over very short pieces and then repeats itself, so a doubtful one gets up to two more hearings.
        for before, after in ((0, .5), (.6, 1.5), (1.5, 4)):
            got = hear(np.concatenate([np.zeros(int(r * before), "float32"), x, np.zeros(int(r * after), "float32")]), r)
            score = difflib.SequenceMatcher(None, "".join(plain(text)), "".join(plain(got))).ratio()
            if score > best: best, heard = score, got
            if best > .93: break
        f.write(f"{best:.2f}\t{name}\t{text}\t{heard}\n"); f.flush()
