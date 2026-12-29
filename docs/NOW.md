# Friendvale: where things stand (Dec 29, 2026, 17:50 UTC)

Read this first if you are picking up the work. `docs/HANDOVER.md` explains how builds, art and the world work.

## Branches

- `main`: world, people (seen working on the owner's phone in app 0.1.56), online code, server.
- `all`: main + nine menu screens + new grass, shadows and speed work + six cars + the live test server's address. The next app. Merge into main once its GitHub run passes.
- `land`, `cars`, `menu`: the parts, already joined into `all`. Newest land work goes to `land` first.
- `sound`: first sounds (steps, car, nature, buttons). Started 17:46 UTC, not in `all`.
- `store-texts`: Play Store texts, public pages and draft form answers in `docs/store/`. Started 17:46 UTC.
- `phone-build`: the newest APK, in parts.

## What the owner decided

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

- Test server live since Dec 29, 17:29 UTC: `friendvale-server` on the owner's Cloudflare account, commit `eafad5d`. The app's address is in `Code/Online/ServerAddress.cs`.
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
- **Next run** (from 18:05 UTC): `all` with `sound`, newest `land`, `store-texts`, a Sound row in Settings, the horn button. Merge into main if it passes.
- **Known fault, picture only as far as known:** in 0.1.66's `screen-menu.png` all four people wear the first one's cloth sheet. The next pictures of the same
  people are right. The build server copies cloth sheets another way than phones do (`Wardrobe.Stack`), and the people's own pictures throw their first
  drawing away for the same reason. In the game the menu waits 12 drawn frames behind the green band after everybody is dressed. Look at it on the phone.
- **For the owner to choose:** the new meadow shows smaller, sparser flowers than before. They were told and haven't chosen.

## Order of joining (17:55 UTC)

The owner heard the sound sample and approved it ("they are good"). First `all` passes, goes into `main` and its APK is handed over. Then join
`sound` (f25e579, `docs/sound.md`), the newest `land` (1281097) and `store-texts` into `all`, set `Wheel.HasHorn` so the horn button shows, and build the next APK.

## Next, in this order

1. Get the `all` run to pass, look at its pictures (letters readable? a person in the street?), then merge into main.
2. Give the owner the APK. Each build signs with a new random key, so the old app must be removed first. The owner keeps a test key outside this repo that solves this. Never commit it.
3. Ask for a photo of the Speed test's last screen and a short video of the meadow, a drive, and two phones in one world.
4. Fix what those show, then join `sound`.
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
