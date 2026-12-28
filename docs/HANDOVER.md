# Friendvale handover (Dec 28, 2026)

Written for whoever picks up the game work next. The owner wants the next steps done without asking him
before each GitHub run; ask him only for things only he can do (sign-ins, keys, terms, money, look choices).

## His rules

- **Realistic look, not toon.** "We have to make the game realistic this time as much as possible, graphics and performance both."
- **Bright times of day:** four set times (Morning, Noon, Evening, Night). Day means day, night means night, never a dark, gloomy vibe.
- **Smooth on his phone first:** NIC-LX2, Mali-G52 MC2, 2 GB. Steady 30 fps. "Highest graphics possible in lowest capable devices with extreme smoothness." Be very careful about smoothness.
- **Everything new:** nothing from Banganime (the old Godot game): no map, designs or code copied.
- **The map is editable data, well planned:** "Ensure that we can anyway customize our map overtime... dont do anything rubbish in any sector or section."
- **No APK each time:** send a phone build only when a real piece of the map is ready, with pictures first.
- **Variety and beauty:** many kinds of natural trees and land, never dull or the same everywhere.
- **Town:** "single floor houses variants a lots of and well organized not dense but properly made city like real games."
- **He works only on the web/phone**, never on a PC. All builds run on GitHub.

## State of main

- Unity 6.7 LTS (6000.7.1f1), URP 17.7, Input System, Test Framework. Package `cc.softora.friendvale`, Unity org `18968580629734`.
- Repo is public (free CI minutes). Secrets set by him: `UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_SERVICE_ACCOUNT_ID`, `UNITY_SERVICE_ACCOUNT_SECRET`.
- Last world change in main: kinds of land as map data (terrain per cell, oak/birch/pine/poplar, grass and flowers, rocks),
  sky photos per time of day, hills. `dataVersion` and `WorldData.Version` are 2.
- The online play agent owns `Code/Online`, `server/` and the shared clock/seed in `Code/World` (see `Code/World/README.md`).
  `WorldTime` (Code/Runtime) drives the sky from the shared clock.

## How builds and checks run

- `.github/workflows/unity-check.yml` runs when the commit message has `[unity-check]` (or by hand). Words in the message:
  - `[world]`: rebuild the world and take pictures (committed to `docs/pictures/` by the bot after a pass).
  - `[rebuild]`: also remake project settings, quality levels and the test plot.
  - `[apk]`: build a development APK (Artifacts on the run page). Only when there's something real to show him.
- The run fetches art, installs Unity, activates his Personal license, builds the world from `Data/World/map.json`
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
- `SkyBuilder.cs` reads each sky photo: sun direction, horizon colour (fog) and sky colour, matched in `SkyMood`.
- `TreeKit.cs` is the tree maker: bark trunks with leaf-card crowns; 4 kinds x 3 shapes, near and far versions,
  shared by every tree. It also draws the leaf, needle, birch bark, grass and flower textures.
- `TerrainBuilder.cs`: one Unity terrain per 128 m cell, 4 ground layers (one pass), painted from the land kinds,
  grass and flowers instanced near the player (`TerrainQuality` scales them per quality level), trees and rocks per kind.
- Land variety is data: `landKinds` and `lands` in `map.json` (see `docs/map/README.md`).

## Asset Store

He added several packs (mostly stylized or low-poly: Idyllic Fantasy Nature, Free Pack Rocks Stylized, Furniture
Mega Pack, EasyRoads3D Free, Low Poly Environment Nature Free, a CTI conifer pack, a BenjaTheMaker pack). He agreed
to the Asset Store terms. Unity's Asset Store add-on (0.1.0-beta.1) installs on GitHub, but it ignores the service
account ("not signed in") and needs a browser sign-in or a gateway token, so the packs can't be reached from GitHub
yet. Asset Store files must never be committed (the repo is public); import them fresh in CI if this ever works.

## Next jobs, in order

1. **Fix the land look** (the check passes: 141 EditMode + 3 PlayMode tests; pictures in `docs/pictures/world-land-*.png`).
   The oak wood and pine ridge look good. Wrong so far:
   - the terrain ground shows pale, almost white (likely the TerrainLit material setup or the layer colour remap
     above 1 for dry grass; check the four layers and keywords in `TerrainBuilder.Prepare`),
   - grass clumps are too even, too bright and too big; make them smaller, darker and patchier,
   - the far land fades to a bright white band; the fog colour from the sky photo is too light near the ground,
   - flowers are too few to notice.
2. **Town plan** (his latest ask): many single-floor house kinds on real plots along proper streets with pavements,
   front gardens, fences or hedges, trees and room between houses. A first house kit is on branch `wip/town-plan`
   (`HouseKit.cs`: gable or hip roofs, wings, porches, shutters, shops with awnings, merged into one mesh per house with
   a far version; pavements in `WorldBuilder.Strip`). Still to do: the plot layout in `SettlementBuilder` (a draft is
   described in that branch's commit), new town streets in `map.json` (a ring street and a west street), then pictures
   for his look before going further.
3. **Flat pictures for far trees** (impostors) to keep distant woods cheap.
4. **Walking on the phone:** check touch controls and frame times on the NIC-LX2.
5. **Pictures, then one phone APK** (`[apk]`), and ask him for the CPU/GPU numbers the test build shows.
6. Keep `docs/map/README.md` up to date with every map change.

Working notes from this task are in `/mnt/project-files/.task-notes/cmsg_01UpXHruetRegQJvXmCwtj2L7fhwgHffKvbuNFfNSDqAG2/`.
