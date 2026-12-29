# People tools

These scripts turn ready-made people and motion capture into the light files the game uses (`Assets/_Friendvale/Art/People`).

- Source of the people and most motions: Microsoft Rocketbox avatar library, MIT licence (`Art/People/LICENCES.md`).
- `source.py` reads one person's file. `parts.py` cuts people into heads, tops and trousers that fit each other.
  `motions.py` turns motions into the game's own small format. `check.py` looks for poke-through and foot sliding.
- Get the source once: `git clone --filter=blob:none --no-checkout https://github.com/microsoft/microsoft-rocketbox` and check out
  only the people named in `cast.py`.
