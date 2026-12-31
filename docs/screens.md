# Screens: menu, buttons, map

The look is "Open air", picked by Mahfuz on Dec 29, 2026 (pictures in `docs/menu`). Code is in `Code/Runtime/Screens`, pictures in `Art/Screens`.

- **`Show`** (plain C#) is every screen and the way between them. Once a frame it draws the open screen with **`Pen`** and answers the thumbs in **`Hand`**.
  It knows the game only through **`IGame`**, so it also runs without Unity: `tools/screens` draws all screens to pictures in seconds.
- **`Screens`** puts it into the game: starts by itself when a scene with `WorldStart` is there, however that scene came, hands in the thumbs,
  and does what was asked. In batch mode it stays away unless a test sets `Screens.Always`.
- **`Easel`** puts the drawing on the phone: one canvas, one mesh for each picture used. All letters, icons and plain areas come from one sheet that
  holds distances to edges, so they are sharp at any size. Nothing is sent to the graphics chip while nothing moves.
- **Start screen and menu** are one film, "Evening drive", picked by Mahfuz on Dec 30, 2026: two friends in the red coupe drive round the town in evening
  sun. `EveningDrive` holds the lap (1.2 km over the flyover, the hill's lane, Orchard Lane and Willow Lane), the speed and the camera as plain sums.
  **`MenuStage`** plays it in the game with `SceneStage`, at Evening whatever the shared clock says; the clothes screen films the player on the square at noon.
- **The start picture** (`start.jpg`) is the film's own first moment, taken by `EveningPictures.TakeStart` in every world build; it is only replaced when it
  looks different. While it is shown the town loads and the film gets ready behind it. Then it fades over the same view, the car pulls away, the camera
  glides closer, the logo goes to the corner and the menu's words come up. Changes between other views go dark for a moment until everything is loaded.
- **A clip of it:** `EveningPictures.Film` saves single pictures with sun shadows, `tools/screens` (`glide`) lays the words over them.
- **Sizes** are in design units: 1080 high on every phone, at least 1800 wide. Nothing to press lies within 176 units of the sides (camera hole, round
  corners), and nothing to press is smaller than 132 units.
- **The player's own buttons** (`Controls`): where each is, its size and how see-through they are, kept on the phone. The screens draw from it and
  `PlayerController` reads thumbs from it. Buttons can't leave the screen, touch each other, or lie under the camera hole, the map or the menu
  buttons. Moving the stick or the steering to the right half makes the left half the one that looks around.
- **Two fingers** (`Grip`): on the big map and for the camera distance. It knows fingers by name, so a finger that lifts or lands never makes a jump.
- **Health:** a heart and a slim bar under the little map, above everything the player can move. It is quiet while the player is well, comes forward when
  something hurts (what was lost stays yellow for a moment) and turns red when little is left. The numbers are in `Data/Health/Resources/Health/health.json`,
  the sums in `People/Health.cs`; `PlayerHealth` listens to crashes (`CarBody.Hit`) and landings, and wakes the player beside a road near by when nothing
  is left. Whatever else hurts calls `PlayerHealth.Current.Take(share)`.
- **What can be done here:** one button with a picture and two or three words comes up beside the walking or driving buttons when something can be done at this spot:
  fill up, wash, take the hose, onto the lift, fetch the car (`Screens/Deed.cs`). A place offers it every frame (`Deed.Offer`) and takes it with `Deed.Take`; without an
  offer it goes away by itself. While it runs (filling, washing, towing) a ring round it shows how far it is.
- **Fuel:** a slim gauge by the speed, for petrol and electric cars; it turns red when little is left (`ShowPlay.FuelGauge`).
- **Garage screen:** the same stage as the clothes, but the car stands on the real lift. Four pages: colour, finish, wheels, repair (`IWorkshop` is what the screen asks of the garage).
- **Clothes** (`Closet`): what goes with the face that is worn, and each thing's own picture. The pictures of the screens use the same one.
- **Driving:** `Wheel` is where the car code and the driving buttons meet. The car sets `Driving`, `CanGetIn`, `CanGetOut`, `Speed`; the screens set
  `Steer`, `Gas`, `Brake`, `Horn` and the door. The horn's button shows once `HasHorn` is set, so when there is a sound for it.
- **Playing together:** `Code/Online/ScreensLink`. The address goes into `ServerAddress.cs`, now the test server; emptied, Join and Friends say that it isn't open yet
  and nothing is sent. When the server can't be reached they say so and offer to try again.
- **Map picture:** painted from `map.json` on every build (`MapPainter`), never kept in the repo.
- **Words** are in `ShowWords` (buttons near things, messages and place names where they arise), always through `Language.Say`; their Bangla is in `words_bn.txt`. To see a screen in Bangla: `tools/screens/draw.py <work> bn settings`. Bangla is written word by word: its letters join, so `tools/menu/bangla.py` puts every
  word the game uses on the sheet (run it after any new Bangla text). Names can use Latin letters for now.
- **A story mode** gets its own line in the menu later, between Play and Join a friend.

Pictures of the real screens over the real town: `docs/pictures/screen-*.png`, new with each world build.
