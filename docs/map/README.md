# How the Friendvale map works, and how to change it

The map is **data**, not hand-placed objects. One file describes it, tools build the world from it,
and tests check it. Changing the map means changing the data and rebuilding; nothing is placed by hand.

## The pieces

| Part | Where | What it does |
|---|---|---|
| Map data | `Assets/_Friendvale/Data/World/map.json` | Town, villages, roads, landmarks, ground settings, with a data version |
| Map rules | `Code/World/Map/` (`MapData`, `MapLayout`) | Plain C# shared by the game, tools and online play: cells, ground height, ids, validation |
| Streets | `Code/Editor/Town/RoadNet.cs`, `StreetMesher.cs` | Works out junctions from the roads, then makes road surface, markings, kerbs, verges, pavements, crossings and flyovers |
| Town | `Code/Editor/Town/TownBuilder.cs` | Every plot with its house or shop, fence, drive and garden; lamps, signs and benches along the streets; the square |
| Villages | `Code/Editor/Town/VillagePlanner.cs` | Works out a village's plots around its green from the same data |
| Models | `Art/Building/models.bytes`, `Art/Nature/plants.bytes` (`tools/art/`) | Houses, shops, street pieces, trees, bushes and rocks, each with a near and a light far version |
| Land | `Code/Editor/Land/` | Ground of each cell (triangles only where the ground bends), what grows where, all trees and rocks, and the simple far world |
| Shaders | `Art/Shaders/` | Building, Foliage, Grass, Land, FarLand, FarTrees; light, haze and colour grading are shared in `FriendvaleLook.hlsl` |
| Drawing plants | `Code/Runtime/Land/` | `TreeField` (near trees, many per draw), `GrassField` (grass tiles near the player), `FarWorld` (simple land where no cell is loaded) |
| Sky | `Code/Editor/SkyBuilder.cs` | A real sky photo per time of day; sun, fog and sky light matched to it |
| World builder | `Code/Editor/WorldBuilder.cs` | Makes the World scene and one scene per 128 m cell |
| Streaming | `Code/Runtime/WorldStreaming/` | Loads the cells around the player and unloads far ones |
| Plan picture | `docs/map/map-plan.png` (`tools/draw_map_plan.py`) | Top-down picture drawn from the same data |
| Tests | `Tests/EditMode/MapDataTests.cs` | Fail the GitHub check on broken map data |

Only parts marked `"built": true` are made. Everything else is the plan, ready to switch on.

The built world (`Scenes/World.unity`, `Scenes/Cells/`, `Art/World/`) isn't kept in the repo: GitHub
makes it from the data on every check and phone build, so the data and code are the only source.

## Fixed ids

Ids are used by saves and online play, so they never change and are never reused.

- Villages, roads and landmarks have an `id` in the data. Add new ones with new ids; never renumber.
- House slot `s` of village `v` has id `v * 1000 + s`. Growing a village adds slots at the end, so existing houses keep their ids.
- Cells are named `Cell_XX_ZZ` from their position (128 m each); that never changes.

## Common changes

- **Build a planned village:** set its `"built": true` (its `style` must be listed in `VillagePlanner`), then rebuild the world.
- **Add a village:** add an entry with a new id, name, position, style, house slots and radius; give it a lane in `roads`.
- **Move a village or landmark:** change `x` and `z`. Ground around it flattens itself; ids stay the same.
- **Add a road:** add an entry with a new id, `kind` (`main`, `lane`, `street`), width and at least two points.
- **Add or change a home, shop or garden in town:** edit its entry in `town.plots`: the `building` (a model name), front edge `x`, `z` and `yaw`,
  size, `setback`, colours, `fence` and `drive`. The check says if two plots overlap or a plot lies on a road.
- **Add a flyover:** a road of kind `flyover` whose points carry a height `h` (0 at both ends). Piers, ramps and railings make themselves.
- **New village style:** add it to `VillagePlanner` (its houses, colours and how they stand).
- **Better house, tree or lamp:** improve it once in `tools/art/houses.py`, `civic.py` or `nature.py`, run `make_library.py` or `nature.py`; the whole map gets it on the next rebuild.
- **Ground shape:** change the numbers in `terrain` (hill sizes and heights, how far flat ground blends out).
- **Kinds of land:** `landKinds` says, for each kind (meadow, oak wood, pine hills...), what the ground is made of
  (`grass`, `dry`, `forest`, `rock`), which trees grow and how many per hectare, how much grass, which flowers, and
  how many rocks. Add a kind or change its numbers; every area of that kind follows.
- **Areas of land:** `lands` are round areas of one kind with a soft, wavy edge (`edge` metres), and an optional
  `lift` that raises a hill in the middle. Add one with a new id to put a wood, a meadow of flowers or a rocky knoll
  anywhere. Everywhere else is `defaultLand`. Trees and rocks never grow on roads, the plaza, houses or fields.
- **Trees, grass and flowers:** tree kinds and flower colours are listed in `MapLayout.TreeSpecies` and
  `MapLayout.FlowerColors`; a new kind needs its shape in `tools/art/nature.py` and a line in `PlantBuilder` first.

After any change to the data:
1. Raise `dataVersion` in `map.json` and `WorldData.Version` in `Code/World/WorldData.cs` together (only games with the same version share a room).
2. Push with `[unity-check] [world]` in the commit message. GitHub validates the data, rebuilds the world, runs the tests, and saves pictures to `docs/pictures/`.
3. Redraw the plan: `python3 -I tools/draw_map_plan.py docs/map/map-plan.png`.

Without Unity: `tools/preview` builds the same town on any computer with dotnet, and `tools/art/town_preview.py` draws it.

If the data is broken (a repeated id, a road with one point, a village off the map or on top of another), the check fails and says what's wrong in plain words.

## Next on the map

Sea, river and lakes become data the same way (areas with ids), then landmarks get their own kit pieces,
and each village style gets its own layout.
