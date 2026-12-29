# Screens: menu, buttons, map

The look is "Open air", picked by Mahfuz on Dec 29, 2026 (pictures in `docs/menu`). Code is in `Code/Runtime/Screens`, pictures in `Art/Screens`.

- **`Show`** (plain C#) is every screen and the way between them. Once a frame it draws the open screen with **`Pen`** and answers the thumbs in **`Hand`**.
  It knows the game only through **`IGame`**, so it also runs without Unity: `tools/screens` draws all screens to pictures in seconds.
- **`Screens`** puts it into the game: starts by itself when a scene with `WorldStart` is there, however that scene came, hands in the thumbs,
  and does what was asked. In batch mode it stays away unless a test sets `Screens.Always`.
- **`Easel`** puts the drawing on the phone: one canvas, one mesh for each picture used. All letters, icons and plain areas come from one sheet that
  holds distances to edges, so they are sharp at any size. Nothing is sent to the graphics chip while nothing moves.
- **`MenuStage`** is the living picture behind the menu: the player and three friends walk up Garden Street, filmed with `SceneStage`. The clothes
  screen films the player on the square. A coloured band covers each change until everything behind it is loaded, so nothing pops up in view.
- **Sizes** are in design units: 1080 high on every phone, at least 1800 wide. Nothing to press lies within 176 units of the sides (camera hole, round
  corners), and nothing to press is smaller than 132 units. `PlayerController` reads where jump and crouch are from `Show`.
- **Driving:** `Wheel` is where the car code and the driving buttons meet. The car sets `Driving`, `CanGetIn`, `CanGetOut`, `Speed`; the screens set
  `Steer`, `Gas`, `Brake`, `Horn` and the door. The horn's button shows once `HasHorn` is set, so when there is a sound for it.
- **Playing together:** `Code/Online/ScreensLink`. The address goes into `ServerAddress.cs`, now the test server; emptied, Join and Friends say that it isn't open yet
  and nothing is sent. When the server can't be reached they say so and offer to try again.
- **Map picture:** painted from `map.json` on every build (`MapPainter`), never kept in the repo.
- **Words** are all in `ShowWords`, ready for other languages. Names can use Latin letters for now; Bangla and others need their own letters in the sheet.
- **A story mode** gets its own line in the menu later, between Play and Join a friend.

Pictures of the real screens over the real town: `docs/pictures/screen-*.png`, new with each world build.
