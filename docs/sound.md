# Sound

First version, 29 December 2026, branch `sound` (from `all`). **Never opened in Unity and not heard on a phone yet.** It was made
without anybody listening: levels and tones were judged by measurements only, so the owner's ear decides.

## What is in

| Sound | How good it is |
|---|---|
| Birds, dusk (frogs, crickets, birds), night crickets, town hum | real recordings, cleaned |
| Tyres sliding | real recording |
| Steps on road, grass, wood: 5 walking and 4 running takes each | a real shoe's thud, with heel, grit, grass and planks made in code |
| Car door opening and shutting | made in code; the shut has a real thud in it |
| Engine: 4 speeds, each with and without gas; electric car; tyres; horn | made in code |
| Wind, leaves, button taps | made in code |

Sources and licences: `Assets/_Friendvale/Art/Sound/LICENCES.md`. All of it is made again with `python3 tools/sound/make.py SOURCES sample.wav`
(the top of the file says what SOURCES holds); the second file is a sample with every sound.

## How it works (`Code/Runtime/Sound`)

- `SoundStage` makes itself after the first scene loads, makes all voices once, adds an AudioListener if the scene has none, and follows
  `Choices.Sound` (0 to 1, kept on the phone). Batch mode (tests, pictures) has no sound.
- `Steps`: a step sounds when `Mover.IsDown` says that the drawn foot takes the ground. The ground comes from the map: roads, verges and
  pavements from `map.json`, more than 0.3 m above the land counts as wood (porches, floors), a little above it as stone. That is a guess that
  needs a look in the real town.
- `CarSound`: watches `Ride.Current`. Gears are invented here from the speed (`CarBody` has none). Doors follow `Car.LeftDoor/RightDoor`.
  It sets `Wheel.HasHorn`, which makes the horn button appear.
- `Around`: `SkyMood.time` and the distance to the town decide; leaves count the trees within 16 m of the camera. Slow noise keeps loops from showing.
- Taps: `Hand.Taps` counts pressed buttons.
- `Code/Editor/SoundImport.cs`: short sounds and the engine lie ready in memory (ADPCM), long loops stay packed (Vorbis). About 2 MB in the app by
  calculation, not measured.

## Not tried

The game code in `Code/Runtime/Sound` was compiled without errors outside Unity, against an older Unity's libraries (2021.3) and with small stand-ins for
`Ride`, `Person`, `PlayerBody`, `TreeField` and `SceneStage`. `Code/Editor/SoundImport.cs` was only read through.

- Playing in Unity, the import rules, the size in the APK, the cost on the phone, and how it sounds on the phone's speaker.

## Next

1. Merge into `all`, build, listen on the phone, set the loudness (numbers at the calls of `To`, `Set` and `Play`).
2. Settings has no sound slider yet. `Choices.Sound` is ready for one: a row like Look speed in `ShowPapers.DrawSettings`, through `IGame`.
3. Better real recordings where the owner finds a sound cheap: engine first, then steps. Sites like freesound.org couldn't be downloaded from
   on the machine this was made on; their pages could be read.
4. Steps and cars of friends and townspeople (3D voices, the nearest three only). Climbing, ladder and rain have no sound.

## Speed budget (a proposal, only Mahfuz gives from the reserve)

| Part | GPU | CPU (main thread) | Memory |
|---|---|---|---|
| Sound | 0 | 0.3 ms from the reserve | 5 MB |

At most about 12 voices sound at once; silent loops are paused. Nothing is allocated each frame.
