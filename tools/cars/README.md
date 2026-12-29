# Our own car maker (spare)

Dec 29, 2026: the owner chose ready-made cars, so this is only the fallback. It draws a car from a few lines and numbers (`kinds.py`)
and makes the models and painted sheets by itself. `SALOON` (4.72 m, four doors, inside, lamps) is as far as it got.

- `python3 make.py SALOON /tmp/cars` builds it: 4 versions (15,700 / 2,200 / 670 / 360 triangles) and two sheets. The close one is too heavy still.
- `python3 show.py out.png aldren` draws it with the sums planned for the game's shader.
- `skin.py`, `lighten.py` (needs `npm pack meshoptimizer` unpacked in /tmp/meshopt), `sheet.py`, `wheel.py`, `cabin.py`: the steps.
- Needs `pip install bpy numpy scipy pillow moderngl`.
