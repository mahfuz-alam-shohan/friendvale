# How the Friendvale map works, and how to change it

The map is **data**, not hand-placed objects. One file describes it, tools build the world from it,
and tests check it. Changing the map means changing the data and rebuilding; nothing is placed by hand.

## The pieces

| Part | Where | What it does |
|---|---|---|
| Map data | `Assets/_Friendvale/Data/World/map.json` | Town, villages, roads, landmarks, ground settings, with a data version |
| Map rules | `Code/World/Map/` (`MapData`, `MapLayout`) | Plain C# shared by the game, tools and online play: cells, ground height, ids, validation |
| Building kit | `Code/Editor/BuildingKit.cs` | Reusable pieces: houses, windows, doors, fences, lamps, benches, fountain, well, rocks |
| Plants | `Code/Editor/TreeKit.cs` | Tree kinds (oak, birch, pine, poplar), grass clumps and flowers, with their drawn textures |
| Land | `Code/Editor/TerrainBuilder.cs` | One terrain per cell: height, ground paint, grass and flowers, trees and rocks from the land kinds |
| Sky | `Code/Editor/SkyBuilder.cs` | A real sky photo per time of day; sun, fog and sky light matched to it |
| Settlements | `Code/Editor/SettlementBuilder.cs` | Lays out the town and each village style from the data, using kit pieces |
| World builder | `Code/Editor/WorldBuilder.cs` | Makes the World scene and one scene per 128 m cell (ground, roads, buildings, trees) |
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

- **Build a planned village:** set its `"built": true` (its `style` must have a layout in `SettlementBuilder`), then rebuild the world.
- **Add a village:** add an entry with a new id, name, position, style, house slots and radius; give it a lane in `roads`.
- **Move a village or landmark:** change `x` and `z`. Ground around it flattens itself; ids stay the same.
- **Add a road:** add an entry with a new id, `kind` (`main`, `lane`, `street`), width and at least two points.
- **New village style:** add one layout method to the style table in `SettlementBuilder` (for example `"lake"`), built from kit pieces.
- **Better house, tree or lamp:** improve it once in `BuildingKit`; every village gets it on the next rebuild.
- **Ground shape:** change the numbers in `terrain` (hill sizes and heights, how far flat ground blends out).
- **Kinds of land:** `landKinds` says, for each kind (meadow, oak wood, pine hills...), what the ground is made of
  (`grass`, `dry`, `forest`, `rock`), which trees grow and how many per hectare, how much grass, which flowers, and
  how many rocks. Add a kind or change its numbers; every area of that kind follows.
- **Areas of land:** `lands` are round areas of one kind with a soft, wavy edge (`edge` metres), and an optional
  `lift` that raises a hill in the middle. Add one with a new id to put a wood, a meadow of flowers or a rocky knoll
  anywhere. Everywhere else is `defaultLand`. Trees and rocks never grow on roads, the plaza, houses or fields.
- **Trees, grass and flowers:** tree kinds and flower colours are listed in `MapLayout.TreeSpecies` and
  `MapLayout.FlowerColors`; a new kind needs its shape in `TreeKit` first.

After any change to the data:
1. Raise `dataVersion` in `map.json` and `WorldData.Version` in `Code/World/WorldData.cs` together (only games with the same version share a room).
2. Push with `[unity-check] [world]` in the commit message. GitHub validates the data, rebuilds the world, runs the tests, and saves pictures to `docs/pictures/`.
3. Redraw the plan: `python3 -I tools/draw_map_plan.py docs/map/map-plan.png`.

If the data is broken (a repeated id, a road with one point, a village off the map or on top of another), the check fails and says what's wrong in plain words.

## Next on the map

Sea, river and lakes become data the same way (areas with ids), then landmarks get their own kit pieces,
and each village style gets its own layout. Far versions of cells (one cheap mesh per cell) come with the first
long view, as planned in `docs/world-streaming.md`.
