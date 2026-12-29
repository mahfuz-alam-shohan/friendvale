# Scenes: what stories need from the world

A story mode with filmed scenes comes later. The world is ready for it; nothing here plays a scene yet.

- **The camera can be anywhere.** Trees, grass, shadows, houses and their detail follow the camera, not the player. A zoomed
  camera gets full models further out (`ViewZoom`), up to three times as far.
- **Taking the camera:** `SceneStage.Take()`, then `CutTo(eye, look, field of view)` or move the camera freely, then `GiveBack()`.
  The player stands still meanwhile and the walking stick is hidden. `PlayerController.HasCamera` is the switch; whoever moves
  the camera checks it.
- **Cutting to another place:** first `yield return stage.Prepare(place)`. It loads the land and houses there while the game
  goes on. Do it during the shot before, about three seconds ahead.
- **Time of day:** `stage.HoldTime(time, instant)` holds it on this phone only. The shared clock runs on for everyone, and
  `GiveBack` returns to it. Weather isn't drawn yet; when it is, it gets the same kind of hold.
- **Names of places:** `MapPlaces` gives every place a name that never changes, made of its number in `map.json`: `town/square`,
  `plot/12`, `town/school` (the first plot with that building), `village/2`, `road/1`, `landmark/3`, `land/5`. Stories store
  these names and never positions. A test makes sure that each name is there once.
- **Speed:** a scene keeps to the same shares as the game (`speed-budget.md`). Close-ups are cheap for the world, so people may
  use the land's share while they fill the picture.

Checked by `SceneCamera_CanGoAnywhere_AndComesBack` and `Places_HaveOneNameEach_ForStoriesToPointTo`.
