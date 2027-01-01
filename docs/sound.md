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

## Music: none

The owner, 1 January 2027: "Have to stop background songs- only in cars radio or not any music". So nothing plays a song: not the start screen, not the menu, not the
world. The Music row in Settings is hidden. The four songs wait in `Art/Sound/Later/Music`, outside every Resources folder, so the app doesn't carry them.

**If they want the car radio** (asked, not answered): move `Later/Music` to `Resources/Music` (and the folder's name in `SoundImport.cs`), let the radio make a `Deck` (two streamed
voices with fades: `Play`, `Stop`, `Held`, `Step`; `Return` after the app was out of sight), rest it while `PhoneCall.Now`, and bring back the Music row (`ShowPapers.DrawSettings`, `KeyMusic`).
The songs are equally loud (-18 LUFS); made ready with `python3 tools/sound/music.py SOURCES`. `Art/Sound/Later` also holds the stream and the sea waves for the river and the sea.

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

The cost on the phone, and how it sounds on the phone's speaker.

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
