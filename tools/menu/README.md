# Menu design pictures

Draws the logo, icons and screens as pictures (`docs/menu`), before anything is built in Unity. Two directions wait for Mahfuz's choice:
`a.js` "Open air" and `b.js` "Town signs"; `t.js` draws the starting screen and the logo sheet. Nothing here goes into the app.

- Everything on a screen is ours: the logo (`mark.js`) and the icons (`icons.js`) are drawn from scratch as shapes.
- Fonts, both SIL Open Font License 1.1 (may be used in a game that is sold): Anek Latin (direction A; the same family has Bangla and other
  scripts) and Overpass (direction B). From npm `@fontsource-variable/anek-latin` and `@fontsource-variable/overpass`, cut to fixed weights with fonttools.
- Behind the screens: the game's own pictures (`docs/pictures`) with the game's own people, drawn by `tools/people/stage.py` with the
  same camera and light (`mock.py`, `scenes.py`). Poses come from `tools/people/film`. The map is `Data/World/map.json`.
- `phone.js` is the test phone: 2412 x 1080, round corners, camera hole 70 px from the left edge at half height. Nothing to press lies under it.
- `check.js` measures how white text and icons stand out from the picture.
- The scripts work in `/home/user/w` (pictures, fonts and films lie there) and need `@napi-rs/canvas` and `moderngl`.
