# Friendvale: where things stand (Jan 1, 2027)

Read this first if you are picking up the work. `docs/HANDOVER.md` explains how builds, art and the world work.

- Before a run: `bash tools/check/code.sh /tmp/work` and `python3 tools/check/shaders.py` find typing mistakes in code and shaders in a minute, without Unity.

## Handover (Jan 1): all work on the game stops here

The owner, Jan 1: "Yes, new version", then "After that Stop all, no need to work on game anymore". Start nothing without a new word from them.

- **In main** (joined from `people-alive`, `townsfolk`, `smooth` and pull request 5): people who look alive and a steady view beside walls; townspeople who talk, react, fight and can die, with
  mayonnaise for blood; about 14 in the street; English and Bangla; no background music; a smaller download and less work a frame; petrol station, wash and garage that work from the driving seat, marked
  on the ground and on both maps, with soft parking. Checked together in runs 188 (53161716416: world built anew, 294 editor and
  26 play tests, film of the three places) and 189 (53171334779: the same tests and the store file, version 0.1.189, 150.2 MB for a player). None failed.
- **Left on branches:** `street` (Orchard Lane as a lived-in sample, waits for the owner's word). `fixes`, `people-alive`, `townsfolk`, `smooth` and `together` hold nothing that main lacks. `street-film` and
  `places-film` are the newest films and nothing else.
- **Weak:** two brave townspeople can still fight for over a minute (79 s in run 189, although the one worse off should give up after 40 s);
  the game has not been timed on a real phone since 0.1.114, and fourteen people have never been; the older free voices sound flat beside the recorded ones; blows, falls and onlookers have
  no new voices; each friend sees townspeople of their own; car insides are dark.
- **Waits for the owner:** whether to record the next 64 lines in each language (about 2,400 ElevenLabs credits; record nothing before); a car radio (the songs wait in `Art/Sound/Later/Music`);
  the try with two phones; whether friends may hurt each other online; the age rating and target age forms in the Play Console (strong language: likely 17 or 18 and over).
- **Server:** nothing in `server/` changed since fc2eba6, which is what runs live.

## Newest first

- **Branch `smooth`** (from people-alive 4506361, Jan 1; in main). Smoother and smaller, the picture unchanged.
  - *Meshes* (`MeshPacker.Apart`): a corner's place has its own stream, the rest a second one. Houses, streets and plants only; loose things keep one stream because
    `LooseThings.Take` reads whole corners. Needs the world to be built again. About 1.4 MB less to download by our own packing test.
  - *Unused picture effects* (URP global settings): film grain, STP, unused bloom and lens variants, 2D and terrain grass shaders are left out. The build finds out what is used from the
    volume profiles in Assets, so **a new effect must stand in `Settings/ColorProfile.asset` (or another profile there), not be added only in code**, or it is missing on the phone.
  - *Trees* (`TreeField.Stands`): where a plant stands is worked out once, not every frame.
  - *Size:* 147.4 MB for a player (run 53137355852), down from 149.6. With the recorded voices joined it is 150.2 (run 53161716416), a hair over our own limit of 150; Google warns players above 200. IL2CPP's Master setting made the file bigger and was taken out again. The store check prints what fills it.
  - *Petrol, wash and garage couldn't be used from the driving seat* (the owner, Jan 1): the button showed, but steering and looking around, which cover the lower half, were asked first
    and took its finger. `ShowPlay` asks the button first now (`TouchDeed`). The old play test called the deed without a finger and never saw it. Also: two cones stood in the petrol lane,
    parking spots are roomier, each place says what to do next (`Deed.Tell`), and the three are marked on both maps (`Show.Marks`).
    `PlacesFromTheStreetTests` drives in from the street with thumbs only, alone and in a friend's town; run `unity-check` with film "places" to film it (`Editor/Pictures/ServiceFilm.cs`, branch `places-film`).
  - *Stopping is easy now* (the owner, Jan 1: "too specific to a place, mark the area"): painted and shining bays, any near stop is taken, the car rolls in by itself
    (`Berth.cs`, `docs/places.md`). The drive from the street found a street sign in the car wash's way in: signs keep out of those drives now (`ServicePlaces.InADrive`).
  - Test `ChoosingPlants_StaysCheap` tells what choosing the plants costs.
  - Tried and left out: one flat colour in the unused parts of car and people sheets (edges change colour from afar), bigger texture blocks for the land maps (small loss),
    a sky without trigonometry (at most 0.25 ms).

- **No background songs** (Jan 1, branch `townsfolk`): the owner: "Have to stop background songs- only in cars radio or not any music". Gone from the start screen, the menu and the
  world; the Music row is hidden; the files wait in `Art/Sound/Later/Music`. A car radio only if they ask for it (`docs/sound.md`).

- **Branch `townsfolk`** (Dec 31; holds `people-alive`; in main since Jan 1): people in the streets who talk, react, fight and can die. The owner's words: "a lots of variants and reactions
  and real feeling situations and we need fightings and also death"; "There will be fun, instead of blood, we will drop mayonnaise"; about the look: "Yes, I like it".
  - *Crowd* (`Code/Runtime/Townsfolk`): `WalkMap` makes pavements, crossings and park paths from the map (612 joined points); `Crowd` keeps 8 people within 22 to 48 m of the player;
    `Citizen` is one of them (walk, phone, chat, dodge, flee, cower, fight, down, dead, watch, help, mourn); `Street.Tell` is how they hear of things. Numbers: `Data/Townsfolk/.../townsfolk.json`.
  - *Fists* (`Fists.cs`): a fist button and F; people step in, run, call for help or hit back. Friends can't hurt each other online: the owner's choice, not asked yet.
  - *Mayonnaise* (`Effects/Mayo.cs`, `Mayo.shader`): drops, splats, stains cut out of the person's own clothes; thick in the middle, creeps down on upright cloth, dries away. One draw.
  - *Moves*: `tools/people/town.py`, 34 a body. *Voices*: `tools/voices`, see `docs/sound.md`. *Pictures from the game*: `StreetPictures.cs` (`sun-street-*`).
  - *Store drafts* (`docs/store`): listing and age rating answers now say what the fights are. Sending the forms is the owner's.
  - Each phone has its own townspeople: friends in the same town see different ones. Nobody has listened to the voices, punches and squelches yet.
  - *First run* (52979794198): all 260 editor tests passed; no play test started, from one mistake (`Application.isBatchMode` read while `Crowd` was being made; now in `Awake`).
    After its pictures: fists come within 0.85 m, drops smaller and stretched, the splat starts from the fist, shade under splats on pale paving, one skin over shirt buttons. The shader costs 5.0 of 5.0.
  - *Second run* (52983703872): 278 of 278 editor tests. In the running game eight people walked, chatted and phoned for 50 s (37 lines), a fight had 11 blows and 2 falls in 26 s,
    the player's fists knocked one out in 14 s, a car at 50 km/h threw one 14 m. The four play tests that failed had only a wrong check on the log in them; taken out.
  - *After the first film*: people part under 0.6 m and go round whoever lies (`Crowd.Room`), helpers kneel beside the chest and stand up before they leave, nobody new is dressed like
    somebody present (`Crowd.Unlike`), a slip on mayonnaise needs 1.7 m of room. Not run yet when this was written.
  - *Film*: Unity check with `film` ticked runs the real game (`Code/Editor/People/StreetFilm.cs`): a walk and a bump with the player's own camera, then a fight seen close; two fall out,
    the rest is their own doing. It leaves `street.mp4` and `sound.txt` on the branch `street-film`; `python3 tools/sound/film.py sound.txt out.wav` mixes the game's own sounds to it.
    The owner wants to see each step as a film with sound, not as pictures.
  - *After the fight film* (owner, 21:36 Dhaka): talks were jumbled and robotic; wants very funny lines in English and in Bangla, and the whole game in both. **First a sample to judge**: one
    scene in each language, filmed (`film` = `talks`). Cause of the jumble: everybody drew random sentences and two pairs could talk at once. Now a talk is one written and recorded
    piece (`Dialogue.cs`, texts in `tools/voices/talks/<language>.txt`, packed by `tools/voices/talks.py`), only the pair that has the floor is heard (`Crowd.Floor`), a joke may end in a fall.
    `Language.Now` (0 English, 1 Bangla, kept by `Choices.Tongue`; the switch is beside the heading of the settings). English words stand in the code, Bangla ones in `Art/Screens/Resources/Screens/words_bn.txt`; new text goes through `Language.Say("English")` and gets a row there. What is said stands at the foot of the screen (`Captions`, `ShowCaptions`).
    Bangla letters join: `tools/menu/bangla.py` works out every word the game uses and puts its shapes on the sheet; run it again after any new Bangla text (a test finds missing words).
    The 24 sample lines were made with the owner's ElevenLabs credits; the old 896 (Kokoro, free) can't act. Whether all lines are made that way is the owner's choice. Recordings: ask the owner's
    project folder `friendvale/townsfolk/sample-voices`.
  - *Street talk* (owner, 22:07 and 22:19 Dhaka): the scripted jokes were rejected ("Mf this is what we talk in road?"); they want talk as on a real street, "Full swearing like GTA". So:
    overheard halves of calls, quarrels already going, muttering, short answers to the player, 3 to 10 words. Never insults about religion, race, nationality, disability or sexuality, no
    sexual threats. One sample first (`film` = `walk`, Park Row, once in each language, `StreetFilm.cs`); record nothing more until it is judged. New in the game for it: `Speech.Street` (a bank for
    each language), calls for one (`Dialogue`, voiceB `-`), lines that cut in (pause below 0), `Citizen`: stared at, followed, pushed, muttering, shy or hot-headed variants (`_shy`, `_hot`).
    Store drafts say strong language and adults only now; what is live still says 13.
  - *After the walk films* (Jan 1): the man stared at said his two lines for ever, and angry people hardly moved. Now `Citizen.StaredEnough`: after the second line he comes right up, turns his back or
    throws up an arm and leaves, by character, and is quiet about it for a minute. `Citizen.Rages`: big one-off gestures (`rant_*` in `town.py`) for every angry line, with a step in or back (`Steps`).
    `film` = `fight`: three bumps, a fight with the player and a death, in both languages. **Record nothing more (ElevenLabs) until the owner answers about the next 64 lines**; blows have no voices till then.
    First try of that film was dark, far off, and a tree hid the body: it now plays on the sunny square with the film's own side camera (`looks` in `StreetFilm.cs`). A stain on finely made cloth came out cut off: `Mayo.Smear` takes the nearest triangles first.
    Whoever swears at the player breaks off a talk near by (`Crowd.Interrupts`), so two voices never run over each other; who ducks under a blow goes back, not into the other. Nobody ducks twice within 5 s (two duckers never finished their fight, a test found).
    The fight films were given to the owner (`12`, `13` in the project folder). Blows, falls and onlookers still have no voices: they come with the 64 lines.
  - *After the fight films* (Jan 1, owner: "Carry on"): three things looked wrong. **Mask on the face:** a face has about 1,900 tiny triangles and a stain keeps the nearest 198, so its outline was cut off.
    `Mayo.Coats` now lays a small net of its own over the face (`patch` in `mayo_look.py` does the same sums); at most three splats and six drops on one face, each half as wide as on a shirt.
    **Helpers stayed down:** `Citizen.LetsGo` stands them up as soon as whoever lay there gets up, then a gesture by character; mourners sob a few seconds and straighten up in between.
    **Legs in the air:** `rested` and `limp` in `town.py` end every fall flat on the back. `film` = `after` shows all three in English, in a shorter run.
  - *A street with people in it* (Jan 1): up to 14 about instead of 8 (`townsfolk.json`: `many`, `fewest`, `furthest`, `left`, `gone`). The first 3 s in a place fill it at once; then new ones appear out of sight or 40 m off,
    on the player's own pavement first, and walk in; who is left 28 m behind goes. Nobody is dressed like the player. Four in ten are `busy` and never stop; at most a third stand, talk or phone. Out of the picture and 12 m off, a person takes one step for three frames.
    A phone that stays over 36.5 ms a frame gets one fewer every 6 s, down to 7 (`Crowd.Eases`), and more again when it keeps up. No new downloads. `film` = `crowd` walks down the shopping street.
  - *Fist fights, second look* (Jan 1): a punch is aimed and stops at the body (`Fists`, `Room`; test `AFistMeetsTheBody`, both in guard first). Fingers had been bent backwards over the hand: `fist()` in `town.py`,
    test `FistsAreClosed`. A face keeps at most two big splashes. Who falls with a helper near waits until they have knelt beside them (`Crowd.Comforted`). Run 53155132402: all 283 editor tests pass,
    films look right; `TwoFight_BlowsLand_AndItEnds` failed: two equals fought over 75 s. Since then the one worse off gives up after 40 s (`fought`), and people left behind go at 28 m, since the
    street ahead was empty after half a minute's walk. Those two changes are checked only by the compile check.
  - Not measured yet: cost of fourteen people on a phone, size of the voices in the app (estimated 5 to 6 MB).

- **Branch `people-alive`** (from main fc2eba6, Dec 31; in main since Jan 1).
  - *Faces:* the eyes were fixed in the head (they got a fifth of a look that nobody ever passed) and the lids stood wide open. `Motion/Gaze.cs`: eyes rest, hop and
    stay on their point while the head turns, the head comes after the eyes, blinks of 0.24 s, calmer lids; the same in a car (`Seat.cs`). People look at whoever stands near in front (`Person.Somebody`).
  - *Standing:* it was one stance with 1 to 3 cm of movement. Six more per body from the same free library (weight on one leg, hands on the hips, arms crossed, a hand at the face,
    hair, wrist): `STANDING` in `tools/people/motions.py`, made alone with `motions.py <repo> standing`. Feet stay put, the upright limits hold. Every `idle_*` movement longer than 4 s joins by itself.
  - *View beside walls* (`Follow.Beside`, `PlayerController`): it looked only 30 degrees aside with thin rays, so a fast turn past a corner moved it up to 2.9 m in a frame. Now it looks
    aside as wide as the camera is, further the faster the view turns (40 to 80 degrees), finds where a wall begins, and comes in evenly: 0.4 to 0.9 m a frame at up to 250 degrees a second.
    Its picture also begins nearer (0.15 m) close to a wall, whose corner it could see through before. Tried in numbers and in our own drawing.
  - *Expression:* `tools/people/faces.py` gave the 8 heads a kinder rest and three bones that only the drawing knows (`Bone.MouthL`, `MouthR`, `Brow`; `Bone.Drawn` = 36,
    motions still hold 33). The first rest was still stern in the real game; now mouth, cheeks, lower lids and brows rest softer (`CALM`, each head its own share in `UNKNIT`), and a smile
    lifts cheeks and lower lids. `Gaze.Feel`: brows lift, and about every second one smiles when they see somebody, each 0.25 to 2.2 s later and for a few seconds. `Mover.Mood` (-1 angry to 1 glad) is there for scenes and fights.
    `m01` (the man in the denim jacket) still looked stern in shade, twice: he has a rest face of his own now (`OWN`). Skin beside the eyes went red with the sun from the side: `Person.shader` lets red creep half as far round.
    Dark skin gets up to 1.4 times more of the light from all round (`fill`), or a face in shade is one flat shape. People now cost 9.0 cycles a dot (limit 9.3).
  - *Neighbours:* whoever stands within 6 m of somebody with hands on the hips, arms folded or a hand at the head does something else (`Mover.Taken`, `Motion.Stance`, set by `Person`). Test `NeighboursStandDifferently`.
  - *Hair:* the shader cut the sheet's soft wisps at one height, which made them jagged; now the four samples of a pixel carry them (`Person.shader`, 0.3 cycles cheaper).
  - *Arms:* recorded on another body, so forearms sank up to 6 cm into ours. `tools/people/arms.py` lays them on the body and on each other, and hands at the face touch it.
  - *Locks lit from the wrong side:* the people's triangles run the other way round than Unity's, so `Person.shader` turned every lock's back to the sun: flat blue-black patches on the head,
    in every version so far. Seen only in pictures from the real game; our own drawing had it right. Fixed in the shader, no cost.
  - *Greeting:* whoever saw somebody new kept the idle glance they were in and looked past them; now the look goes to them first (`Gaze.Turn`, test `EyesMeetWhoeverComesNear`),
    and the head makes up for where the recorded stance points it.
  - *Dark hair:* seven heads' sheets held nearly pure black. `python3 tools/people/hair.py . <folder with the sheets as downloaded>` lifts them to real dark brown and black, parts strands
    and gives the shine uneven strands. Run it on the sheets from before (git 1ca4f7b), never on its own output. No shader change.
  - *Street lamps at night* lit nothing but a faint red rim: the picture holds no more than plain white, so their single strong layer could only double the ground. Now three gentle
    warm layers (`TownAssembler.Glows`, `LampLight.shader`), still one draw a cell. *Speed and stop signs:* the post came through the plate (`civic.py`, `pole_sign`).
  - *Green at night:* lawns, trees, verges and hedges kept their daylight green under the moon. `SkyMood` now sets `_FvGreen` (1 by day), the light that whatever grows takes;
    worked out at the corners, so no dot costs more. Tried on real pictures first, the real ones follow.
  - Pictures of all this from the real game: `PeopleCloseBy.cs` (`sun-people-*`, `sun-view-beside-house-*`).
  - The square's fountain has water that falls and ripples (`Fountains.cs`, `Water.shader`, 2.5 of 4 cycles, one draw, no code in play). Seen in the real
    game's film. It has no sound: sound waits.
  - Lawns were one flat green: the mower's lanes are in the ground's picture now (`pack_land.py`, no cost in play) and the patches of tone reach lawns too (`Land.shader`, `wild`).
    Seen in the real game's film, faint.
  - *Street lamps lit the ground but nobody on it.* Each cell now knows where its lamps are (`StreetLamps.cs`); the four nearest light people and cars at the corners
    (`FvLampNear`), no more work a dot. The first film showed people still dark: the lamps' places held the cell's own place twice. Corrected, with a check in
    `WorldPlayTests`; seen in the second film: the man is lit.
  - *Shop dummies:* everybody began in one plain stance, arms straight and off the body, hands flat. `tools/people/arms.py` (`hang`) brings idle arms to the thigh with loose hands,
    `motions.py` (`lean`) puts the weight on one leg; `Mover` starts most people in the middle of a small move and mirrors half of them. The feet are in the same place in every idle move.
  - *Hands that snapped when somebody walked off:* a small move was left by skipping to its end. Now it fades from where it is, and arms join the walk over the first step.
  - Paving is dusky at night (`Building.shader`, at the corners) so that each lamp has its own pool. Arms, lamps and paving are seen in the real game's film.
  - The fountain's water added a draw to far views; it fades out by 150 m now. Roses and lavender glowed at night; dimmed (`Foliage.shader`). `PeopleFilm.Scenes` picks what a film shows.
  - Still weak in the first ten minutes: nobody walks about yet (branch `townsfolk`).
  - Still weak: the smile is only corners and brows, lips don't part; a thick open jacket can still take in a little of a crossed arm; dark faces in full shade are
    readable but still dark; the mown lanes on lawns are faint; the car's inside is dark; the fountain is silent.
  - *Last full check:* run 53055288886 (Dec 31, 23:47 UTC): 276 of 276 editor tests, 18 of 18 play tests. Up to date with main (fc2eba6). Ready for a next version, once the owner says yes.
  - Faces, shade and mixed poses are seen in the real game's film (run 53038776544). A filming run can't also run the tests: it skips the world they need. Two runs it is.
  - The download was not measured with this branch: 149.6 MB was the last size, our own limit is 150, and this adds roughly 0.4 MB before packing. Measure with the store build.
  - Merging `townsfolk` after this: only `unity-check.yml`, `tools/mali/limits.json` and pictures clash; the code goes together by itself (tried Dec 31).

- **Online, steady and shared** (branch `claude/online-steady`, draft pull request 3): joining, staying connected and coming back; friends' cars and riding
  along. Everything about it is in `docs/online-steady.md`. It holds pull request 2, `cars` and `fixes`. With the owner's yes it is in main (pull request 3), on the live server and, since Dec 31, on Google Play internal testing as 0.1.134 (run 52867391782: 240 of 243 editor tests passed, 3 left out, and 18 of 18 play tests). That run is red only because the store check did not know the permission `ACCESS_NETWORK_STATE` yet; it does now. The download is 149.6 MB, our own limit is 150. The shader cost check on main is red: grass is a hair over its limit of 2.2. Not tried on a phone.
- **Store build for Google Play** (branch `store-build`, draft pull request 1): how it is made and checked is in `docs/store/store-build.md`. Run 52759878301 made the file but
  lost it; run 52770214061 (0.1.122, 15:42 UTC) kept it, unsigned, as `friendvale-google-play-122` until Jan 29:
  143.8 MB for a player, every store check good, 214 of 217 editor tests (3 skipped) and 16 of 16 play tests passed. It holds main as of 0.1.114, not the `cars` or `street` work. The owner's own Claude Code session signs and uploads it (pull request 2); Google's forms and the
  release are the owner's. No pretend phone: the owner tries the game on their own phone. Next: "Fix first" in `docs/store/README.md`.
- **Garage, car wash, petrol station** (was branch `cars`; in main since pull request 3 and in 0.1.134): three open houses with their insides in the town (`docs/places.md`); colour, finish, wheels and
  repair on the lift; crashes that bend metal, break glass, burst tyres and hurt who sits inside (`docs/cars.md`); wash, hose, wet paint, spray; fuel, filling, dry cars;
  a tow. Cars and people cost a third and a sixth less a dot, on twice as many dots at once, with the same look: compare with `tools/cars/before_after.py`.
  How it went:
  - Done and checked in run 52731059833 (11:43 UTC, commit c09650b): 221 of 221 editor tests, 16 of 17 play tests. Its pictures are in `docs/pictures`
    (`sun-place-*`, `sun-crash-*`, `car-*`, `people-*`). It made no app, since one test failed.
  - Changed after that run, checked only without Unity (`code.sh`, `shaders.py`, `cycles.py` are clean), so no picture shows it yet:
    the failed test (a cone in a row was stopped by the next cone and pressed under the car: `LooseThings.Bump` waits 0.08 s now, not 0.25);
    the sun's gleam on glass and paint, which had grown too wide (`Car.shader`, compared with `before_after.py`); lamplight of the three places at night,
    too weak and pinkish at its rim (`LampLight.shader` `_Most`, layers in `TownBuilder.Gleam`, material `PlaceLight`); a thin gap over the garage's big doors
    (`tools/art/places.py`); two more stops in the speed test, petrol station at night and garage inside; main of 0.1.114 is merged in.
  - Run 52759127136 (13:24 UTC, f548184) showed those: all 17 play tests pass, 220 of 221 editor tests. The one that failed: `tree-birch` had 96 draws, the share is 95, since
    the places' lamplight was a surface of its own. No app. Its pictures are in `docs/pictures`.
  - Run 52766775406 (14:29 UTC, 530a88b): all 221 editor and 17 play tests pass, `tree-birch` 95 draws, app 0.1.121 on `phone-build`. Seen in Unity and good: crashed cars
    (`bay.py`, `onCar` in `Car.shader`, `CarDents.cs`), the pool of light on the forecourt, the light before the garage's doors, clean walls inside.
  - Run 52778406148 (15:39 UTC, b6540c5): all 221 editor and 17 play tests pass, app 0.1.123 on `phone-build`. The roof over the pumps is white paint below
    (`service.py`: canopy), so its lamps light it; `sun-place-petrol*` look right by day and night. Nothing is left open on this branch.
  - Merged. What the owner found on his phone is fixed on `smooth`, see the top.
  - Still weak: car insides dark (the maker's own, the owner's choice), torn chrome a little jagged close up. Not tried on a real phone.
  - Look first whether another run waits in the queue: a second waiting run pushes the first one out.
- **Branch `fixes`** (from the owner's first try of the Play version, Dec 30: "why do all things moves with me", "Check characters"). In main since pull request 3
  and in 0.1.134 on internal testing. Online play is another job on another branch: nothing in `Code/Online` or `server/` is touched here.
  - *Leaves and grass stood in a different place at every step.* They turned toward the player's place, so all of them moved as one walked: 4.2 cm a metre for leaves, 1.9 cm
    for grass turning, 2.8 to 6.6 cm for grass growing. Now 0 (`tools/art/walk.py` measures it and draws it). Measured on a computer; that this is all the owner saw is a guess.
    Still true: tufts are flat cards that turn when the camera turns; far trees face the camera; trees change model at 17 to 20 m on Low.
  - *People:* m02 and f03 are new people with everyday clothes; the long shirts and the scarf are gone. Necks and chests are one skin, hands and arms take the face's colour, cloth
    of a skin-like colour is no longer tinted (`tools/people/parts.py`: `hand_tone`, `chest`, "bare" in `make_body`). `tools/people/check.py` finds clothes that poke
    through when sitting: worst is the wrap cardigan, about 3 cm, as before. 
  - *The walking camera* (`Runtime/Player/Follow.cs`, `PlayerController.Look` and `Beside`): a trunk or post that passed behind the player pulled the view in at once, up to 5 m
    in one frame, so the whole world jumped forward. Trees don't move it any more: what stands between view and player thins out (`Foliage.shader`, `Thin`, given by the global
    `_FvWatch`; through MSAA, no see-through layer; 2.8 cycles a dot as before, 20.3 a corner, was 18.9). A post that stays 0.18 s brings the view in softly. Walls are felt up to
    30 degrees ahead and met softly, 0.9 to 2.3 m a frame at worst where it was 4.5; the view is never behind one. Kerbs lift it with the body. Leaves within two metres of the
    camera close up, counted straight ahead (counted as a distance, a pine's boughs beside the camera filled the picture, blurred: `land-3`), and a tuft thins by its middle and reach. In a car, trees still bring the camera in, softly (`Ride`).
  - *Ends of the world:* players and cars stop 12 m before the map's edge instead of falling off; whoever falls through the ground is put back on it. Android's back on the menu
    puts the game away (it did nothing).
  - Run 52800753430 (Dec 30, 17:39 UTC, with main as of 0.1.124 in it): 227 of 227 editor and 16 of 16 play tests passed; the pictures in `docs/pictures` are from it. Not tried on a phone.
- **App 0.1.114, speed** (run 52729619876, 10:58 UTC; all editor and play tests passed, merged into main; waits for the owner's speed test): the owner's speed test of 0.1.100 was slower than 0.1.69. Cause: the wear on walls and streets took a third more arithmetic a dot, which
  the old budget did not count. Houses and streets now take 6.8 cycles a dot (12.8 before) and run on twice as many dots at once, with the same look. Every surface
  has a limit in cycles now (`tools/mali`, `docs/speed-budget.md`, its own check on GitHub when a shader changes): give a new shader its line there. The speed test
  was made anew: eight minutes, one screen; it also draws the town with 0.1.100's shader (`Resources/SpeedTest/TownOf0100.shader`, delete it once the gain is known).
- **App 0.1.100** (run 52706583881, 08:20 UTC): everything stands in the ground now. Trunks widen into roots, bushes grow from the soil, bare earth and shade lie at
  the foot of trees, walls, fences and benches (`Editor/Town/Footings.cs`: marks worked into each cell's own map; `tools/art/nature.py`); the barn house's roof meets
  its walls. Faster on High with the same look: soft shadows with 4 reads in place of 9, trees drawn from near to far, the leaves nearest the sun first in the
  shadow map (`docs/speed-budget.md`). My estimate: oak wood 28 ms (was 34.1), village 30 to 31 (was 35.7); only a speed test on the phone can tell. 217 of 217 editor
  and 16 of 16 play tests passed; merged into main.
- **Being made:** Orchard Lane as the lived-in sample, branch `street` (`Editor/Town/LivedIn.cs`, switched on by road number in the map's `town.lived`).
- **App 0.1.98** (run 52697260905, 07:10 UTC): the cars' second round and health, see `docs/cars.md` and `docs/screens.md`. Driving worked out anew (tyre grip, weight,
  springs, kerbs, slopes, crashes), softer steering, pedals and camera; matt, satin and plain paint in deep colours with dust and water on top; signs, bins, cones and
  balls that fly when hit; the makers' own dark insides, all six with seat patterns and screens that show a picture; a slim health bar. 210 of 213 editor tests passed,
  3 were skipped because that run took no new pictures (they passed in run 52691310015), 16 of 16 play tests passed; merged into main. Not tried on a phone yet.
  Test drives: `Tests/PlayMode/CarMotionTests.cs`; the same sums without Unity: `tools/cars/drive`.
- **App 0.1.91** (run 52671478148, 04:05 UTC): the song on the start screen and menu, three tunes in the world, a songbird and porch chimes at their own spots, a
  Music row in Settings, see `docs/sound.md`. 207 of 207 editor and 11 of 11 play tests passed; merged into main. 5 MB bigger than 0.1.85. Not heard on a phone yet.
  The music may be used while the game has earned less than 500,000 dollars (`Art/Sound/LICENCES.md`).
- **App 0.1.85** (run 52657912423, 02:06 UTC): the entry screen, the warmer town and everything of 0.1.69. 200 of 200 editor and 11 of 11 play tests passed; merged
  into main. Not tried on a phone yet.
- **Entry screen "Evening drive"** (the owner's pick of Dec 30), see `docs/screens.md`. The start picture glides into a menu in which two
  friends drive round the town. The four walkers behind the menu are gone. The red coupe's sheets were painted again with softer edges
  (`tools/cars/ready/paint.py`); the other five cars still have the older, rougher painting and can be made again the same way, five minutes a car.
- **App 0.1.69** (run 52590153990): button editor, camera distance, map and clothes fixes; passed everything and is with the owner. No word yet from their phone.
- In main since Dec 30: a warmer town with worn houses and streets, uncut grass at fences and kerbs, richer green lawns and meadow, a dark grey road,
  calmer light at noon (all checks passed). First app with it: 0.1.85.
- The owner, Dec 29: "everything feels like made new", "real life not that organized and clean". Next world job, after the entry screen: ONE street and its homes
  as a full sample with uneven edges, trodden paths, leaning posts, things people leave about and homes in different states; before and after pictures; then the rest.
- River, lake and sea: sketches and a map were sent on Dec 29. Not built. They wait until the owner has seen the street.

- **Films of people:** the owner wants films, not pictures. Start the Unity check with `film` and `world`: it only films (`PeopleFilm.cs`), runs no tests
  and puts `film.mp4` and `film-sound.txt` on `film-pictures` (one commit, replaced each time). `tools/sound/film.py` mixes the sound; join them with ffmpeg.
- **Wind in films:** pictures taken one by one must set `_FvWindClock` (`FvWindTime` in `FriendvaleLook.hlsl`), or leaves jump between them.

## Branches

- `main`: everything that passed: world, people, menu, cars, new grass, sound, test server's address, store texts (c5a92e6, app 0.1.67).
- `all`: main + what is being worked on (now only a film fix on top of main). Merge into main once its run passes.
- `look`: `all` with its own version of the Unity check that only films (13 minutes): the start and menu as single pictures, one lap of the drive and the
  screens. They land on `look-pictures`. Never merge its workflow file or its `WorldBuilder.cs`.
- `land`, `cars`, `menu`, `sound`, `store-texts`: finished parts, all in main.
- `phone-build`: the newest APK, in parts.

## What the owner decided

- Dec 30: all finishes stay in the game. Next, one after another without stopping: garage, car wash and petrol station with real damage and repair; ground and
  trees; body and hospital; living sky and weather; water; a lived-in street; shops and jobs; home; people and traffic. Full realism, no blood.
- Dec 30: "Choose premade wherever possible": ready-made models, moves and sounds first, with a licence for a published game and no brands. Make something
  only when none fits. As smooth as possible with the best look.
- Dec 30: "We dont need lighter look everywhere - need premiumness": rich, deep materials, black that is black, crisp chrome and seams, real car colours. The
  insides of the cars stay as their maker made them; `tidy.py` takes away faults only.
- Dec 30: pictures all the time, after every run and every visible change. No films unless a still can't show it.

- Realistic open-town game, Android phones only, no web version. It may become a paid game, so every asset and sound must allow commercial use.
- Nothing is copied from the older Godot game (Banganime). It is frozen: push nothing there.
- 30 frames a second on the NIC-LX2 (Mali-G52 MC2) with the best look a 2 GB phone can show. Save work every way before touching the look. A visible change needs before and after pictures, and the owner chooses.
- No flicker, nothing popping in, no jumping shadow. Natural, slightly warm colours, calm greens, bright days, a blue night one can see in.
- People: ready-made, clothes to change. Later more people and friends' own faces, with each friend's okay.
- Cars: ready-made, logos off, no recognisable real car. Credit lines stay in the app (vinish.dev, CC BY 4.0, changed by us).
- Menu: the "Open air" look, all nine screens approved from pictures.
- Later: story missions with filmed scenes, more moves, a radio by the horn button.
- Pictures and an APK as pieces get ready, short plain reports, few questions. Fix failing checks and run again without asking.
- Ask first before any live server or website change, anything public, or a Play Store build.

## Online

- Test server live since Dec 29, 17:29 UTC: `friendvale-server` on the owner's Cloudflare account. Last deploy Dec 31, 00:08 UTC, commit `fc2eba6` (steady connection, shared cars; before it: deleting a town, marks for blocking); games from before go on working. Its `SUPPORT_KEY` secret deletes a town on request, see `server/README.md`. The app's address is in `Code/Online/ServerAddress.cs`.
- Tested with two simulated players live and eight locally, not with real phones. No accounts yet, so anyone with the address can make worlds.
- Rate-limit ids are 7201 and 7202. Never go back to 1001 and 1002: other workers on that account use them.

## Seen by the owner in app 0.1.56

1. Grass appeared in a hard ring, plain green past it. 2. Tall yellow grass looked like thin paper. 3. The big tree's shadow vanished in one step.
4. The open meadow ran at 20 fps on High (numbers in `docs/speed-budget.md`). 5. Greens too yellow, player's shadow off the feet, pale far trees.

All five have fixes in `land` and `all`. None is confirmed on the phone.

## Run by run

- **App 0.1.66** (run 52575438941, `all` at 3fd8378, 17:59 UTC): menu, land, cars, live server address. No sound. 11 of 11 play tests and 190 of 191 editor
  tests passed. The one that failed: view `tree-birch` was one draw over the land's share (96 of 95); `land` bf6bee3 lowers Medium grass from 30 to 28 m for it.
  Not merged into main because of that. The APK is only in that run's stored files on GitHub (`friendvale-check-66`, sign-in needed); the owner has the steps.
- **App 0.1.67** (run 52581098923, 18:31 UTC): 0.1.66 plus sound, horn button, Sound row in Settings, newest land. All 191 editor tests and 11 play
  tests passed; merged into main. Nobody has run or heard it on a phone yet. **Fault in 0.1.66 and 0.1.67:** on the big map the round Back and Find
  buttons don't answer (the map took every finger first); Android's own back works. Fixed on `all` with a test.
- **Known fault, picture only as far as known:** in 0.1.66's `screen-menu.png` all four people wear the first one's cloth sheet. The next pictures of the same
  people are right. The build server copies cloth sheets another way than phones do (`Wardrobe.Stack`), and the people's own pictures throw their first
  drawing away for the same reason. In the game the menu waits 12 drawn frames behind the green band after everybody is dressed. Look at it on the phone.
- **For the owner to choose:** the new meadow shows smaller, sparser flowers than before. They were told and haven't chosen.

## Asked by the owner after 0.1.66 (18:23 to 18:43 UTC)

1. **Entry screen more premium:** done, "Evening drive", see the top.
2. **Camera distance:** two fingers while walking or driving and a row in Settings (`Choices.CameraMetres`, 3 to 11 m). In app 0.1.69.
3. **Moving the buttons:** Settings, "Move the buttons" (`Controls.cs`, `ShowButtons.cs`). In app 0.1.69.
4. **Map zoom working well:** `Grip.cs` knows its fingers by name, so nothing jumps when one lifts. In app 0.1.69.
5. **The inside of the car looks awkward:** done on `cars`, see the top. (Was: lighter cabin, no loose roof, mirror or pillar parts, clean dashboard and wheel, all six cars, inside the
   draw limits. The originals in the owner's files show how it should look. Before and after pictures first. Players can't choose an inside view yet;
   proposed: a small camera button (behind, further, inside).)
6. **River, lake and sea:** none on the map yet. World work, after the colours.
7. **The town is too whitish, not vibrant, and the houses look "built today":** warmer, deeper daylight in `SkyMood`, warmer pavements, trims and fences, then
   ageing (rain marks, darker wall bottoms, worn paint, moss, leaves, grass over edges). World work, before water.

**Look faults seen in the pictures, not fixed:** window trim and panel edges of
the blue car are jagged close up (`car-driver.png`); the open door in `car-door.png` has a torn outline; `car-front-morning.png` was drawn with wrong
colours (first drawing on the build server, as with people); tall meadow grass stands in clumps that look too alike.
**Clothes screen:** the mixed-up small pictures in `screen-clothes.png` came from the picture tool's made-up game. The game itself was right. Both now use
`Closet.cs`, and a test checks every picture against its tab and item. On 4:3 tablets the player stood half off the screen; fixed on `all`.

## Next, in this order

1. Play Store fixes, one street with real-life mess as a sample, then the cars' inside and the camera button, in the order the owner says.
2. Run `all` (world and build_apk on), look at `screen-*.png`, merge into main when it passes, hand over the APK. Each build signs with a new random key,
   so the old app must be removed first. The owner keeps a test key outside this repo that solves this. Never commit it.
3. Ask for a photo of the Speed test's last screen and a short video of the meadow, a drive, and two phones in one world.
4. Fix what those show.
5. Play Store: texts, store build (its own signing key, kept by the owner), closed testing. The owner signs and declares everything.
6. Accounts and saving, more map, story.

## Not proven yet

Cars in a phone app; the menu on the phone (touch sizes, camera hole); two real phones in one world; speed after the new fixes.

## Menu, screens and cars: what only their maker knows

How it works: `docs/screens.md`, `docs/cars.md`, `Code/Online/README.md`. All of it is on `all`.

**Works in Unity's own tests (branch `menu`, run 52570668430):** first picture, menu, clothes, playing, map and back, with people walking behind
the menu. All 8 play tests passed. The one failed check was lettering: letters and pictures were imported in the wrong form and showed as blocks.
The fix is in `all` (`ScreensImport.cs`; never write a short `.meta` for a picture by hand, let Unity make it).

**Written but not proven when this was written (17:52 UTC):**
- The run of `all` (52575438941) was still going. It is the first time menu, land and cars are built together.
- Driving through the approved buttons: `Ride.cs` and the screen meet in `Wheel.cs`. While a menu is open the car brakes and waits.
- Join and Friends against the live server. After 12 seconds without an answer they say so and offer to try again (`ScreensLink.cs`).
- Everything on a real phone: touch sizes, camera hole, the phone's keyboard for the name, Android's share window, time and memory of the menu.

**If the run fails:** read the job's log for "failed:" and "error CS", fix on `all`, run Unity check again on `all` with "world" and "build_apk" on.
If cars are the trouble and it isn't small, build from `menu` plus `land` without `cars`, taking `ScreensImport.cs` and `Code/Online` from `all`.

**When it passes:** look at `docs/pictures/screen-*.png` before merging. The APK holds code for two kinds of chips; the x86 half is only for
the pretend phone (`tools/phone_check.py`, which now also walks through every screen) and should be taken out before the app is handed over.

**Next for the menu:** names in Bangla and other scripts (the letter sheet has Latin only, `tools/menu/sheet.js`); the horn button shows once
`Wheel.HasHorn` is set and there is a sound; a line for story mode later; looks of friends sent online, so they wear what they chose.
**Next for the cars:** a first drive on the phone, sound, friends seeing each other's cars (`OnlinePlay.Me` and `Action`), traffic.
