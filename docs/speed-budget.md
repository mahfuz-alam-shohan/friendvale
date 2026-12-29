# Friendvale speed budget

Target phone: the test phone NIC-LX2 (Mali-G52 MC2 GPU, 2 GB RAM).
Every change is checked against these numbers. If a change breaks one, it is fixed or dropped before it goes in.

## Every part has its share (Medium quality, NIC-LX2)

The whole frame has 33 ms (30 frames a second); slow frames (95th percentile) stay under 40 ms. Each part of the
game keeps inside its own share, so that what comes later never has to take from what is already there. The
reserve belongs to nobody: it is for hot phones and surprises, and only Mahfuz gives any of it away.

| Part | GPU | CPU (main thread) | Draws | Triangles |
|---|---|---|---|---|
| Land, grass, trees | 8 ms | 2.5 ms | 95 | 60,000 |
| Town: houses, streets, flyover | 4 ms | 1.5 ms | 40 | 80,000 |
| Sky and haze | 1 ms | 0.2 ms | 2 | 1,000 |
| Sun shadows (all parts together) | 2.5 ms | 1 ms | 40 | 60,000 |
| **Player and people** | **3 ms** | **3 ms** | **25** | **40,000** |
| Cars | 2 ms | 1.5 ms | 15 | 20,000 |
| Menus and buttons | 1 ms | 1 ms | 10 | 2,000 |
| Effects (dust, water, lamp glow) | 1.5 ms | 0.3 ms | 8 | 2,000 |
| Online play | 0 | 1 ms | 0 | 0 |
| Reserve | 5 ms | 4 ms | 20 | 20,000 |
| **All of it** | **28 ms** | **16 ms** | **255** | **285,000** |

People and cars also throw shadows: theirs count in the shadow row, 15 draws and 20,000 triangles for people, 8 draws
and 10,000 triangles for cars, so shadow models must be simple. Real-time lights: one sun; extra lights only per
vertex, none on Low. One sun shadow map with one cascade.

GPU milliseconds can only be measured on the phone. The phone also slows its GPU down when it has little to do,
so under the 30 frames cap the number reads higher than the real need; the test build's speed test lifts the cap to find it.

## Work per pixel

The screen has 2.6 million pixels, so one texture read more on every pixel costs more than thousands of triangles.

| Surface | Texture reads | Sun shadow reads | Times one pixel may be worked out |
|---|---|---|---|
| Ground | 4, or 5 where two grounds meet | 1 (High: 9, soft) | 1, drawn after everything that stands on it |
| Houses and streets | 2 | 1 (High: 9, soft) | 1.3 |
| Leaves and bark | 1 | 1 | 2.5 inside a crown (`tools/art/overdraw.py`; it was 2.9 to 3.7) |
| Grass and flowers | 1 | 1 | 2 |
| Far trees, far land, sky | 1 | 0 | 1.3 |
| People | 3 | 1 | 1.2 |
| Cars | 3 | 1 | 1.2 |
| Menus | 1 | 0 | 1.5 |

- No full-screen passes: no bloom, no depth texture, no copy of the screen. Colour and haze are worked out in `FriendvaleLook.hlsl`.
- Past the shadows' reach the shadow map is not read at all.
- Cut-out surfaces (leaves, grass) are cut close to their picture, and their front parts are drawn first.
- See-through surfaces only where nothing else works, small, and never in layers.

## Nothing flickers

Mahfuz's rule: no flicker anywhere. For everything that is added:

- Two surfaces never share a plane. Paint and decals sit at least 1.5 cm above what is under them up close, and the far model leaves small ones out.
- Every texture has smaller versions for far away (mipmaps). Cut-out pictures keep their covered area in them.
- Edges of cut-out surfaces go through MSAA (`AlphaToMask On`), never a hard cut.
- Thin things (wires, railings, poles, hair, aerials) are at least 2 cm thick or become part of a picture further away.
- A light model takes over only where the change is under 2 pixels, with the same colours and the same outline, or sinks or fades in.
- A thing's shadow is chosen by where the shadow falls, not by whether the thing itself is in view (`TreeField.ShadowSeen`).

High quality may target 60 frames a second on stronger phones. Low must still look good: same art, the same light and colours, a shorter shadow and a smaller picture.

## Memory and size

| What | Limit |
|---|---|
| Whole app in memory | 600 MB |
| Textures in memory | 150 MB, ASTC compressed, most at 1024 or less |
| Download (Play) | 150 MB |

## Start-up

| What | Limit |
|---|---|
| Tap the icon to first playable frame | 15 s |
| Single hitch from shader warm-up during play | 50 ms |

## Quality levels (set up now)

| Level | Render size | Sun shadows | Soft shadows | Smooth edges (MSAA) | Full trees to |
|---|---|---|---|---|---|
| Low | 75% | 1024, 26 m | off | 4x | 20 m |
| Medium (default) | 85% | 1024, 35 m | off | 4x | 38 m |
| High | 100% | 2048, 50 m | on | 4x | 55 m |

MSAA is resolved inside the GPU's tiles on Mali, so 4x costs very little memory bandwidth. The look is realistic:
small shaders of our own (`Art/Shaders`), CC0 photo textures in a few shared sheets (ASTC), one real-time sun shadow,
shade baked into houses, crowns and the ground under trees, and sky light set for each of the four times of day.
Haze, filmic tone and colour grading are worked out in those shaders, so there is no full-screen pass at all.

The menus and buttons (`docs/screens.md`): 1 or 2 draws and under 1,500 triangles on every screen, one texture read per pixel, drawn at
the phone's own sharpness. While playing they cover about 15% of the screen. Counted by `ScreenTests`; time on the phone not measured yet.

Players will only see a few settings, as in real games: Graphics quality (Auto, Low, Medium, High), Frame rate (30, 60), Shadows (Off, Low, High), Smooth edges (Off, Fast, Best). Everything else follows the quality level.

## How it is measured

- Test builds (development builds) show a frame timer in the top-left corner: average ms, slow ms, frames a second,
  and on the second line the real CPU and GPU time per frame. Buttons step through the times of day, the quality levels
  and the places worth measuring.
- **Speed test** (a button of test builds, `SpeedTest.cs`) walks through five places and all times of day on every quality
  level by itself, with the frame cap off, and also leaves out shadows, grass, trees and town in turn to show what each
  costs. It ends on one screen of numbers to photograph. After every larger change, one photo of it goes into the table below.
- Players never see it.
- Every world build writes what each of its pictures costs into `docs/pictures/costs.csv` (Medium, sun shadows not counted).
  `BudgetTests` fails the build when a view goes over the share of land or town.
- The same build walks slowly along six ways and compares neighbouring pictures: a spot that flashes fails the build. The
  far models' hand-over is measured too. Sun shadows can't be drawn on GitHub's computers, so shadow edges are only proven on the phone. The builder has every cell of the map open at once,
  while the phone has at most 25, so the phone needs a little less than the file says.

## Numbers from the phone (NIC-LX2)

| Build | Place, quality | GPU | CPU | Note |
|---|---|---|---|---|
| 0.1.34, Dec 29 | Oak wood, High, morning | 31.6 ms | 11.1 ms | 30 fps cap on, so the GPU ran slowed down; steady 30 fps |
| 0.1.34, Dec 29 | Village, High, morning | 31.5 ms | 11.3 ms | the same |
