# Sound

First version 29 December 2026; music and sounds with a place 30 December. It was made without anybody listening: levels and tones were
judged by measurements only, so the owner's ear decides.

## What is in

| Sound | How good it is |
|---|---|
| Birds, dusk (frogs, crickets, birds), night crickets, town hum | real recordings, cleaned |
| Tyres sliding | real recording |
| Steps on road, grass, wood: 5 walking and 4 running takes each | a real shoe's thud, with heel, grit, grass and planks made in code |
| Car door opening and shutting | made in code; the shut has a real thud in it |
| Engine: 4 speeds, each with and without gas; electric car; tyres; horn | made in code |
| Wind, leaves, button taps | made in code |
| Townspeople's words: 896 lines, 6 speakers | computer-made speech (Kokoro, on our own computer), checked by a speech recogniser, not by an ear; the owner finds them robotic, to be replaced |
| Street sample: 13 lines in English, 13 in Bangla, 6 speakers each | ElevenLabs, acted; not judged yet |
| Punches (3), mayonnaise squelches (3) | made in code (`tools/sound/fights.py`) |

Sources and licences: `Assets/_Friendvale/Art/Sound/LICENCES.md`. All of it is made again with `python3 tools/sound/make.py SOURCES sample.wav`
(the top of the file says what SOURCES holds); the second file is a sample with every sound.

## Music

| File in `Resources/Music` | Where it plays |
|---|---|
| take_the_long_way_home | start screen and menu: comes in 2.5 s, goes round, leaves in 3 s when the game begins |
| sunny_town | streets of the town and of villages that stand, morning and noon |
| woods_in_the_morning | everywhere else, morning and noon |
| quiet_night | from late in the evening (60 % of it) until morning |

- `Tunes` decides (plain sums, tested by `SoundTests`): the first tune 25 s after the game begins, later ones after about 2 to 4 quiet minutes. Somebody who
  stays 7 s in another place gets that place's tune by a 7 s crossfade. Early evening starts none.
- `Deck` plays: two streamed voices, fades, one loudness of its own (`Choices.Music`, the Music row in Settings), apart from `Choices.Sound`.
  **For the car radio:** set `Tunes.Hush` while the radio is on, and give the radio a `Deck` of its own (`Play`, `Stop`, `Held`).
- `PhoneCall` asks Android once a second whether the phone rings or is in a call; the music rests meanwhile. Out of sight Unity stops all sound, and the music
  comes back softly.
- All four files are equally loud (-18 LUFS); `SongLoud` and `TuneLoud` set how loud they are in the game. The song's file goes round by itself:
  its last ringing 2.4 s lie under its first ones.
- Made ready with `python3 tools/sound/music.py SOURCES` (the owner's files, kept outside the repo). `Art/Sound/Later` holds the stream and the sea waves, lifted and made
  to go round, for the river and the sea. No Resources folder holds them, so they aren't in the app.

## Sounds with a place

`Spots`: a songbird in a grown tree 9 to 30 m away in the morning (three calls, often two from the same tree, then 10 to 24 s of quiet), and chimes on
porches (bungalow, craftsman, gablefront; none within 64 m of another, 8 in the town). Loudness falls with distance, left and right follow
the camera. While a bird sings near by, the birds all around go down to half.

## The townspeople's voices

`Resources/Say/<speaker>/<situation>_<nn>.ogg`, named with their length and loudness by `Townsfolk/speech.txt`; the mouth follows those letters. `Speech` picks a line
that wasn't heard lately, `Voices` plays it where the speaker stands. To add lines: `tools/voices/lines.py`, then `make.py`, `check.py` (a speech recogniser listens to every
one), `pack.py`. `left_out.txt` holds the unclear ones.

What is said now (31 December) is recorded with ElevenLabs instead, with the owner's credits: short street talk in English and spoken Bangla, not jokes. Talks and telephone calls stand in
`tools/voices/talks/<language>.txt`, what single people say (bumped, stared at, muttering) in `tools/voices/street/<language>.txt`; `tools/voices/talks.py FOLDER` levels and packs both.
Swearing is wanted ("Full swearing like GTA"), without insults about religion, race, nationality, disability or sexuality and without sexual threats. Where a voice has no new line yet,
English falls back on the older recordings and Bangla stays silent. Don't record more until the owner has judged the street film; look at the credits first, never buy any.

## A film with sound

`SoundFilm.Walk` (editor) draws a walk and writes what the game's sound code asked of every voice; `python3 tools/sound/film.py` mixes the
files by that list.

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

The cost on the phone, how it sounds on the phone's speaker, and the music resting for a real call.

## Next

1. Merge into `all`, build, listen on the phone, set the loudness (numbers at the calls of `To`, `Set` and `Play`).
2. (Done: Settings has a Sound row.)
3. Better real recordings where the owner finds a sound cheap: engine first, then steps. Sites like freesound.org couldn't be downloaded from
   on the machine this was made on; their pages could be read.
4. Steps and cars of friends and townspeople (3D voices, the nearest three only). Climbing, ladder and rain have no sound.

## Speed budget (a proposal, only Mahfuz gives from the reserve)

| Part | GPU | CPU (main thread) | Memory |
|---|---|---|---|
| Sound | 0 | 0.3 ms from the reserve | 5 MB |

At most about 12 voices sound at once; silent loops are paused. Nothing is allocated each frame.

Seen while filming: right after the world builder has run, Unity calls the planted trees "destroyed" although their numbers are all there, so
`Around` and `Spots` ask with `is null`. In the game the trees come from the scene and this never happens.
