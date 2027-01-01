# Sounds: where they come from

Everything here may be used in this game, also when it earns money; for the music there is a limit, see "Music" below. All recordings are CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/):
no credit is needed. The freesound licences were read on each sound's own freesound page on 29 December 2026, Kenney's in the README of his own
repositories. Nothing comes from Banganime. The townspeople's words are computer-made speech, see "The townspeople's voices".

| In the game | Recording | Author | Licence | Taken from |
|---|---|---|---|---|
| birds, town_hum | "Birds chirping and city hum in Reunion Island at sunrise", https://freesound.org/people/nyoz/sounds/614202/ | nyoz | CC0 | `3d/truck_town/town/sound/mood_sunrise.ogg` in https://github.com/godotengine/godot-demo-projects, whose README names the page |
| dusk | "Kuipto_forrest_dusk_wild_life_Crickets_birds_Bugs_ambience_01", https://freesound.org/people/roisin.gleeson/sounds/699131/ | roisin.gleeson | CC0 | the same folder, `mood_sunset.ogg` |
| crickets | "Night Ambiance", https://freesound.org/people/DidntGoToFilmSchool/sounds/248103/ | DidntGoToFilmSchool | CC0 | the same folder, `mood_night.ogg` |
| skid | `audio/skid.ogg` | Landeplage | CC0 | https://github.com/KenneyNL/Starter-Kit-Racing |
| door_close (its deep part) | `audio/impact.ogg` | Kenney | CC0 | https://github.com/KenneyNL/Starter-Kit-Racing |
| step_* (their deep part) | `sounds/walking.ogg` | Kenney | CC0 | https://github.com/KenneyNL/Starter-Kit-FPS |

Made by us from nothing, in `tools/sound/make.py`: the engine, the electric car, tyres, horn, door_open, wind, leaves, taps, and the heel, grit,
grass and plank parts of the steps.
In `tools/sound/knocks.py`, from nothing too: crash_* and knock_*. In `tools/sound/places.py`, from nothing as well: place_*, knock_glass and knock_wrench.
In `tools/sound/fights.py`, from nothing too: punch_*, mayo_splat_*.
Changes to the recordings: cut into loops, hiss and far-off beeps taken down, split into high (birds) and low (town), louder.

## The townspeople's voices

`Resources/Say/*/*.ogg`: 896 short lines written for Friendvale and spoken by a computer, made on 31 December 2026 with **Kokoro-82M** (v1.0, by hexgrad,
https://github.com/hexgrad/kokoro; run with https://github.com/thewh1teagle/kokoro-onnx, MIT). The model is under the Apache License 2.0, which allows use in a game that
earns money. Its stock voices am_michael, am_fenrir, bm_george, af_heart, bf_emma and af_bella are used; none is meant to be a real person. No paid service was used.
Lines, making and checking: `tools/voices`.

## Music, songbird, porch chimes, stream and sea waves

Made for Friendvale with ElevenLabs on 30 December 2026, on the owner's own paid plan (Starter), from written descriptions: `Later/Music/*` (not in the app now),
`Resources/Sound/songbird_*`, `Resources/Sound/chimes_*`, `Later/*`. Made ready by `tools/sound/music.py`.

What the terms say, read on 30 December 2026:

- **Music** (https://elevenlabs.io/music-terms, version of 9 October 2026): the plans from Starter to Business allow commercial use online and
  offline, except film, TV, radio and "Studio Games". A game is an "Indie Game", and so allowed, while it has earned **less than 500,000 US dollars**
  since its release and its maker's games together earned less than 1,000,000 in the last financial year. Beyond that a bigger plan is
  needed, within 60 days. No credit has to be given on a paid plan; we give it anyway.
- The songs may not be put on streaming services from the Starter plan, nor offered as a music library.
- **Sound effects** (https://elevenlabs.io/creative-terms): commercial use together with other material, as in a game; not sold by themselves.
