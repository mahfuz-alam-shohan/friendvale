# Friendvale world streaming plan

Goal: a large open world of friends' villages that a 2 GB phone (NIC-LX2, Mali-G52) can show at a steady 30 frames a second,
with no loading screens while moving and no hitches when new parts appear.
The map is made from scratch in Unity; nothing is carried over from the old game.

## 1. The world is a grid of cells

- The world is cut into square **cells of 128 m**. Each cell is its own additive Unity scene: `Cell_x_z.unity`.
- A small **always-loaded core scene** holds the sun, sky mood, player, camera, UI and the streamer.
- Each cell owns everything inside it: ground piece, houses, trees, props, villagers' spots.
- Things that cross cells (roads, rivers) are cut at cell edges by the tools that build them.

## 2. Three rings around the player

| Ring | Distance | What is loaded |
|---|---|---|
| Near | the cell you're in + the 8 around it (up to ~190 m) | full detail cells |
| Far | next ring out (up to ~450 m) | one cheap "far version" per cell: merged mesh, one material, no colliders |
| Horizon | beyond | one baked panorama ring + fog |

- A cell starts loading when the player is 20 m inside the loading distance and unloads 30 m outside it (so walking along an edge doesn't load and unload over and over).
- At most **one cell loads at a time**, spread over several frames (`LoadSceneAsync` with `allowSceneActivation` and a low background loading priority), so a frame never goes over budget.
- Far versions are made by an editor tool from the full cell (merged meshes, a 256 px atlas, about 1/20 of the triangles).

## 3. Memory budget (2 GB phone, ~600 MB for the whole app)

| What | Budget |
|---|---|
| Core scene (player, UI, shaders, sky) | 120 MB |
| 9 near cells | 9 × 35 MB = 315 MB |
| Far ring (16 far versions) | 16 × 4 MB = 64 MB |
| Headroom (audio, temporary loads) | 100 MB |

Each cell gets checked against its 35 MB in the GitHub check, so a heavy cell is caught before it reaches a phone.

## 4. Shared assets stay shared

- Materials use one toon shader (`Friendvale/Toon`) and texture atlases, so the SRP Batcher and GPU instancing keep draw calls low.
- Repeated things (trees, fences, flowers) are drawn with GPU instancing; each cell lists positions, not copies.
- Textures are ASTC, mostly 512–1024 px, with mipmaps and texture streaming on.

## 5. Addressables later, not now

Cells start as plain additive scenes in the build. When the game needs downloads after install (new villages, seasonal items),
the cells and their assets move into **Addressables** groups (one group per region), so updates are small and only what is near is in memory.

## 6. Order of work

1. Core scene + streamer that loads and unloads cells by distance, with the frame timer and memory readout in test builds.
2. Editor tool that cuts a big layout into cells and makes each cell's far version.
3. First real region: one friends' village and the land around it, made new for Friendvale.
4. Memory and speed checks per cell in GitHub.
5. Addressables when downloadable content is needed.
