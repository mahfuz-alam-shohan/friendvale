# Friendvale handover (Dec 29, 2026)

**Start with [NOW.md](NOW.md): where things stand and what comes next.**

Written for whoever picks up the game work next. The owner wants the next steps done without being asked
before each GitHub run; ask the owner only for things only they can do (sign-ins, keys, terms, money, look choices).

## The owner's rules

- **Realistic look, not toon.** "We have to make the game realistic this time as much as possible, graphics and performance both."
- **Bright times of day:** four set times (Morning, Noon, Evening, Night). Day means day, night means night, never a dark, gloomy vibe.
- **Smooth on their phone first:** NIC-LX2, Mali-G52 MC2, 2 GB. Steady 30 fps. "Highest graphics possible in lowest capable devices with extreme smoothness." Be very careful about smoothness.
- **Everything new:** nothing from Banganime (the old Godot game): no map, designs or code copied.
- **The map is editable data, well planned:** "Ensure that we can anyway customize our map overtime... dont do anything rubbish in any sector or section."
- **APKs:** "you can build apk each time."
- **Look:** natural, slightly warm colours, calm greens (not neon), bright sun, soft shadows, clear blue sky; soft gold morning,
  clear noon, orange evening, a blue night one can still see in. The owner likes the houses, shops and street pieces: keep that style.
- **Roads:** proper roads and a flyover, "in lightest possible way so our devices run this game very smooth and then feel realistic."
- **Variety and beauty:** many kinds of natural trees and land, never dull or the same everywhere.
- **Town:** "single floor houses variants a lots of and well organized not dense but properly made city like real games."
- **No flicker anywhere**, "need perfection in visual experience". The rules for it are in `docs/speed-budget.md`; a check walks slowly through the map and compares pictures.
- **Work per pixel stays low, and Low quality looks great too.** Every part of the game has a fixed share of the phone in `docs/speed-budget.md`; ask before going over one.
- **Stories with filmed scenes come later:** what is ready for them is in `docs/scenes.md`.
- **They work only on the web/phone**, never on a PC. All builds run on GitHub.

## State of main

- Unity 6.7 LTS (6000.7.1f1), URP 17.7, Input System, Test Framework. Package `cc.softora.friendvale`, Unity org `18968580629734`.
- Repo is public (free CI minutes). Secrets set by the owner: `UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_SERVICE_ACCOUNT_ID`, `UNITY_SERVICE_ACCOUNT_SECRET`.
- The world is built from `Data/World/map.json`: town plots, roads with a flyover, villages, land kinds, woods and hills. `dataVersion` and
  `WorldData.Version` are 3. What makes what is in `docs/map/README.md`.
- The online play agent owns `Code/Online`, `server/` and the shared clock/seed in `Code/World` (see `Code/World/README.md`).
  `WorldTime` (Code/Runtime) drives the sky from the shared clock.

## How builds and checks run

- `.github/workflows/unity-check.yml` runs when the commit message has `[unity-check]` (or by hand). Words in the message:
  - `[world]`: rebuild the world and take pictures (committed to `docs/pictures/` by the bot after a pass).
  - `[rebuild]`: also remake project settings, quality levels and the test plot.
  - `[apk]`: build a development APK (Artifacts on the run page, and in parts on the branch `phone-build`, which always holds one commit).
- By hand it runs on any branch: `gh api -X POST repos/<repo>/actions/workflows/unity-check.yml/dispatches -f ref=<branch> -F 'inputs[world]=true'`
  (also `build_apk`, `rebuild`). On a work branch the pictures are saved even when a test fails, so look first, then merge.
- The run fetches art, installs Unity, activates the owner's Personal license, builds the world from `Data/World/map.json`
  (the built world is not kept in the repo), runs EditMode and PlayMode tests, and saves pictures to main.
- Pictures come from GitHub's software renderer with shadows off; the phone draws shadows correctly.
- `server-check.yml` lints and tests `server/`. `asset-store-check.yml` is a sign-in check for the Asset Store tool.
- From the cloud machine: artifact downloads and Unity/Poly Haven hosts are blocked, so read results from job logs
  (`gh api repos/<repo>/actions/jobs/<id>/logs`) and pictures from the bot's commit.

## Art pipeline (all free, CC0)

- `tools/fetch_art.py` (runs on GitHub): Poly Haven photo textures per slot (ground, path, wall, roof, wood, bark, cobble,
  brick, road, stone, leaves, rock) and one sky photo (HDRI) per time of day, picked by name in `SKY_PICKS`.
  Credits in `docs/art-credits.md`. ambientCG is another free source not used yet.
- `ArtImport.cs` makes every texture phone-ready (ASTC, at most 1024 px, mipmaps; skies HDR ASTC 2048, no mipmaps).
- `SkyBuilder.cs` grades each sky photo (shader `Friendvale/Sky`) and reads where its sun is; light and haze colours are set in `SkyMood`.
- `tools/art/` makes the models and their sheets with Blender as a Python module (`pip install bpy`), from CC0 photos fetched on the branch
  `art-lab`: `houses.py`, `civic.py` (shops, street pieces), `leaves.py` and `nature.py` (trees, plants, rocks, flat trees), `grass.py` (grass and flowers), `pack_layers.py`,
  `pack_land.py`, `make_library.py`. `tools/plan_town.py` and `plan_land.py` write the town and the woods into the map data.
- `tools/preview` + `tools/art/town_preview.py` show the town without Unity.
- Own shaders in `Art/Shaders`. Light, haze and colour grading happen in the shader, so there is no full-screen effect on the phone.
- `docs/pictures/costs.csv` lists what every picture's view costs and what flickers; `BudgetTests` holds it against the shares.
- The town is drawn in 64 m blocks: single plots and streets near the player, one light mesh per block from about 80 m, and one mesh per
  256 m far out (`TownFar`). Those far meshes are always loaded, so the town never pops up out of nothing.
- Trees (`TreeField`, `Foliage.shader`): a crown is made of leaf tufts, each two triangles that the shader turns to the viewer. The full
  model keeps its leaves in four orders, front ones first for each side one can look from, so hidden leaves are never worked out. The light
  model throws the shadow for both. Shadows are picked by where they fall, so they stay when the tree itself has left the picture. Full, light
  and flat trees hand over softly. `tools/art/overdraw.py` stops a tree that costs too much hidden work.
- Grass (`GrassField`, `Grass.shader`, sheet drawn blade by blade by `tools/art/grass.py`): every tuft is one card that the shader turns
  to the viewer. Each has its own distance at which it sinks into the ground, so the grass thins out and never ends in a ring. The ground
  under tall grass is painted dry (`LandBuilder.TallGrass`), so its patches show from afar too.
- Wear of the town (`Building.shader`, sheet `wear.png` from `tools/art/wear.py`): one more texture read lays rain marks, damp wall feet, moss,
  cracks, worn road paint and fallen leaves over the world, so no two houses look alike. `MeshPacker.Building` stores each corner's height over
  the ground for it, `TownBuilder.Faded` gives every house its own fading.
- Uncut grass in town: `TownBuilder.Uncut`/`Tuft` list single tufts along fences, walls, kerbs, street trees and lamps, each cell keeps its own in `LandCell.tufts`,
  and `GrassField` draws them within 18 m of the player with the wild grass, so they cost a few draws and nothing further away.
- `SunPictures` works out sun shadows for some pictures (`docs/pictures/sun-*.png`), because GitHub's computers can't draw them. Judge colours on these.
- Ground and far land are drawn last, behind everything that stands on them.
- The test screen of a development build has buttons for time of day, quality and place (square, flyover, wood, village), and the speed test.
- Land variety is data: `landKinds` and `lands` in `map.json` (see `docs/map/README.md`).

## Land and grass: where it stands (Dec 29, 2026, 18:00 UTC)

The owner filmed app 0.1.56 on the NIC-LX2 in the open meadow (morning, High): 20 frames a second, GPU 43 to 49 ms. What the video
showed, and what was done on branch `land` (joined into `all`):

| Seen in the video | Cause | Fix |
|---|---|---|
| Grass and tall grass end in a hard ring and pop up while walking | every card sank at the same distance | each tuft has its own distance (`GrassField.Clump`, `Grass.shader`); dry ground under tall grass and a stronger ground pattern further out (`LandBuilder.TallGrass`, `Land.shader`) |
| Grass looks like flat strips of paper | crossed cards with straight feet | one tuft per card, turned to the viewer, drawn blade by blade with a rounded foot (`tools/art/grass.py`) |
| A tree's shadow vanishes in one step | the search for shadows in view ended where the middle of the crown lands, 20 m short at a low sun | `TreeField.ShadowSeen` goes on to the tip; `TreeShadowTests` now uses the low sun of the sky photos (14 degrees) |
| The player's shadow starts a step beside the feet | the shadow caster was moved so near the ground that legs and feet were lost | it stops 30 cm short (`Person.shader`, shadow pass) |
| Neon yellow greens | strong yellow shift on land and trees, high saturation, warm morning sun | calmer in `Land.shader`, `FvOwnGreen`, `SkyMood`, `pack_land.py`, `grass.py` |
| Far trees float in the haze | the ground under them was gone, the trees were not | they fade before the haze takes the ground (`FarTrees.shader`) |
| Meadow too slow | layers of empty cards, a shadow read at every pixel | fewer, tighter cards, shadow once a corner |

Not tried on a phone yet, so not proven: the frame time of the meadow, the shadows (GitHub's computers can't draw sun shadows),
`androidBlitType` on Auto (`ProjectSettings.asset`: the app copied every frame once more before) and the new speed test, which now has the
meadow, nine parts and extra work that keeps the graphics chip at full speed.

Next steps:
1. The first joint build (run 52575438941, 17:59 UTC) drew the pictures: ring gone, grass, colours and far trees as wanted, no flicker (meadow
   0.107%), 201 of 202 tests passed. The one that failed: `tree-birch` was one draw over the land's share. Commit bf6bee3 on `land` fixes it
   (grass on Medium to 28 m again). Join `land` into `all` once more and build. Low grass could be a little taller or denser if the phone has room.
2. Ask the owner for one photo of the speed test's last screen; put it into `docs/speed-budget.md` and go down its list "Savings that keep the look".
3. Add the meadow to the test screen's Place button (`FrameTimer.cs`): the land of kind `drymeadow`, 1150, 735.
4. Sun shadows on High are meant to be soft, but the shaders only know the plain `_SHADOWS_SOFT` keyword while the pipeline may set the ones with
   a quality in the name. If shadow edges look hard on the phone, add `_SHADOWS_SOFT_LOW` and measure it.

`python3 tools/art/grass.py <folder>` makes `Art/Nature/groundcover.png` and prints the table `Cut` for `GrassField.cs`; it needs nothing but Pillow, NumPy
and SciPy. `leaves.py` and `pack_land.py` need the CC0 photos named in `docs/art-credits.md`.

## Asset Store

The owner added several packs (mostly stylized or low-poly: Idyllic Fantasy Nature, Free Pack Rocks Stylized, Furniture
Mega Pack, EasyRoads3D Free, Low Poly Environment Nature Free, a CTI conifer pack, a BenjaTheMaker pack). They agreed
to the Asset Store terms. Unity's Asset Store add-on (0.1.0-beta.1) installs on GitHub, but it ignores the service
account ("not signed in") and needs a browser sign-in or a gateway token, so the packs can't be reached from GitHub
yet. Asset Store files must never be committed (the repo is public); import them fresh in CI if this ever works.

## Next jobs

1. **Speed on the owner's phone (NIC-LX2):** the owner presses Speed test in the test build and sends one photo of the last screen; put the numbers into `docs/speed-budget.md` and make lighter what is over its share.
2. **Look:** go by the owner's answers on the pictures.
3. **More map:** other village styles, the lake, river and sea, landmarks, the planned main roads.
4. **People and cars** on the streets, and a real player figure instead of the capsule.
5. **Online:** connect the join screens (see `Code/Online/README.md`).
6. Keep `docs/map/README.md` up to date with every map change.
