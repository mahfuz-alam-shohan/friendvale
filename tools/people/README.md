# People tools

These scripts turn ready-made people and motion capture into the light files the game uses (`Assets/_Friendvale/Art/People`).

- Source of the people and most motions: Microsoft Rocketbox avatar library, MIT licence (`Art/People/LICENCES.md`).
- `source.py` reads one person's file. `parts.py` cuts people into heads, tops and trousers that fit each other.
  Then `faces.py <repo>` once: it gives the finished heads their kinder rest and a mouth and brows that move.
  Then `hair.py <repo> <folder with the sheets as downloaded>` once: visible strands and a soft sheen in dark hair.
  `motions.py` turns motions into the game's own small format. `check.py` looks for poke-through and foot sliding.
  `motions.py <repo> standing` makes only the standing-about moves again; `arms.py` keeps their arms out of the body and hands on the face.
- Get the source once: `git clone --filter=blob:none --no-checkout https://github.com/microsoft/microsoft-rocketbox` and check out
  only the people named in `cast.py`.
- Jumps, climbing, ladders, rolls, crouching: CMU motion capture as BVH, `git clone --filter=blob:none --no-checkout https://github.com/una-dinosauria/cmu-mocap`
  and check out only the files named in `motions.py`. Set `CMU_MOCAP` to its `data` folder.
- `film/` runs the game's own movement code (`dotnet build`, then `Film.dll <repo> <out> 60`) and prints how much feet slide.
  `previews.py` makes videos of it, `film.py` strips. `Film.dll <repo> <out> dress` and `same.py` hold Dresser.cs against `dressed.py`.
- `town.py <repo> [strip.jpg]` makes the townspeople's 29 moves (talk, fear, fists, falls, getting up) from the same two sources into `<sex>_town.bytes`.
  `mayo_look.py` draws the mayonnaise without Unity.
- `closeup.py`: faces with all their bones, for story scenes.
