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

What a pixel costs is counted in **cycles of the phone's own graphics chip**, by its open-source compiler (`tools/mali/cycles.py`, set up once with
`tools/mali/setup.sh`). Every surface has a limit in `tools/mali/limits.json`. The check runs on GitHub whenever a shader changes and fails over a limit.
Run it before and after every change to a shader, and give every new shader its line there.

| Surface, High | 0.1.69 | 0.1.100 | Now | Limit |
|---|---|---|---|---|
| Houses and streets | 10.5, half | 12.8, half | 6.8 | 7.2 |
| Houses and streets, Medium and Low | 8.2, half | 12.7, half | 6.1 | 6.5 |
| Windows and lamps | 12.3, half | 14.8, half | 8.7 | 9.2 |
| Ground, one kind | 8.4, half | 6.2 | 5.0 | 5.4 |
| Ground, two kinds meet | 10.1, half | 7.7 | 6.8 | 7.2 |
| Leaves and bark | | 2.9 | 2.8 | 3.2 |
| Grass and flowers | | 2.0 | 2.1 | 2.2 |
| People | 10.8, half | 10.8, half | 8.8 | 9.3 |
| Cars, matt, clean and dusty | 13.9, half | 13.9 to 15.0, half | 8.9, 9.8 | 9.4, 10.3 |
| Cars, chrome, windows, satin paint | 17.0, half | 17.0, 17.0, 15.0, half | 10.3, 10.7, 10.8 | 10.9, 12, 11.3 |
| Cars after a crash (few on the screen) | | | 11.4, half | 12 |
| Inside garage, wash and shop; machines in the sun | | | 3.9; 5.3 | 4.2; 5.7 |
| Spray, foam, smoke | | | 3.9 | 4 |

- One cycle more on every pixel of the 1604 x 720 picture is about 0.6 ms, and more where surfaces lie over each other.
- "Half": the shader keeps more than 32 values in mind at once, so the chip works on half as many pixels at a time. No new surface may.
- This chip runs out of **arithmetic** long before it runs out of texture reads. Until 0.1.100 this page counted texture reads and draws only. So
  0.1.100's wear on walls and streets looked free (one read) and cost 2.3 to 4.5 cycles; its test on the phone found what the page could not.
- Numbers that are the same for a whole draw (`_FvSky`, `_Paint`) don't count among the 32: the chip keeps them in a store of their own.
- What keeps a shader cheap: read the sun's shadow first; work out at the corners whatever is even over a face; one formula with numbers from the
  corner in place of a choice for each kind of surface; `half` everywhere but places and texture coordinates; no `lerp` or `? :` that mixes `half` with `float`.

The test phone draws 1604 x 720, 1.15 million pixels, and works out most of them more than once, so one texture read more on every pixel costs more than thousands of triangles.

| Surface | Texture reads | Sun shadow reads | Times one pixel may be worked out |
|---|---|---|---|
| Ground | 3, or 4 where two grounds meet | 1 (High: 4, soft) | 1, drawn after everything that stands on it |
| Houses and streets | 3 (colour, bump, wear) | 1 (High: 4, soft) | 1.3 |
| Leaves and bark | 1 | 1 | 2.5 inside a crown (`tools/art/overdraw.py`; it was 2.9 to 3.7) |
| Grass and flowers | 1 | 0 (once a corner, not at every pixel) | 2 |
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
| Download (Play) | 150 MB (147.4 on Jan 1, branch `smooth`) |

Room for more people in the street: seven take 20 draws and 15,800 triangles with their shadows, so the share for people (40 draws, 60,000 triangles)
holds about 14; the game shows at most 8. Their time on a phone's processor isn't measured yet.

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
- **Speed test** (a button of test builds, `SpeedTest.cs`) walks through six places and all times of day on every quality
  level by itself, about eight minutes, and ends on one screen of numbers to photograph. After every larger change, one photo of it goes into the table below.
  - The screen shows a picture only every 16.7 ms, and the phone lowers the chip's speed until a frame just fits. So a plain reading jumps in steps of up to
    17 ms and a small change can look like ten. The test therefore puts heavy extra work on every reading, so the chip runs at full speed, measures that
    work alone at every place, and takes it off: **what the picture needs at full speed**.
  - In three places it leaves out each part (shadows, grass, trees, town, ground, and so on), there and back again, against the whole picture before and after.
  - The first place comes again at the end, and the battery's warmth and the phone's heat level stand beside it: a hot phone runs slower.
  - Next to them stands "played": High with the usual cap, as a player has it.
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
| 0.1.56, Dec 29 | Square, noon: High, Medium, Low | 26.6, 23.2, 22.5 ms | 13.3 ms | speed test, no cap; High parts: shadows 2.4, grass 0.2, trees 3.9, town 3.6 |
| 0.1.56, Dec 29 | Main Street, night | 28.8, 23.3, 24.4 ms | 14.6 ms | |
| 0.1.56, Dec 29 | Flyover, evening | 23.1, 22.6, 21.8 ms | | |
| 0.1.56, Dec 29 | Oak wood, morning | 33.1, 25.9, 23.7 ms | 15.1 ms | High parts: shadows 0.1, grass 1.7, trees 7.4, town 1.1 |
| 0.1.56, Dec 29 | Village, noon | 25.5, 22.5, 21.9 ms | | |
| 0.1.69, Dec 30 | Oak wood, morning: High, Medium, Low | 34.1, 31.3, 27.5 ms | 16.1 ms | speed test, no cap; High parts: shadows 5.9, grass 4.8, trees 9.2, ground 5.5, smooth edges 8.5 |
| 0.1.69, Dec 30 | Village, noon | 35.7, 29.9, 26.9 ms | 15.3 ms | |
| 0.1.100, Dec 30 | Square, noon: High, Medium, Low | 35.2, 32.6, 30.8 ms | 17.1 ms | old test, readings in steps (see above); 0.1.69 read 24.0, 21.3, 21.5 |
| 0.1.100, Dec 30 | Oak wood, morning | 34.7, 33.1, 32.2 ms | 16.3 ms | old test |
| 0.1.100, Dec 30 | Village, noon | 40.3, 34.0, 32.3 ms | 15.8 ms | old test; the one place above a step in both, so the fairest: 4.6 ms more than 0.1.69 on High |
| 0.1.56, Dec 29 | Open meadow, morning, High | 43 to 49 ms | 12 ms | from Mahfuz's video, not the speed test |

### What the parts don't explain

On High the Square needs 26.6 ms, but its four parts add up to 10.1. Three things can hide in the rest:

1. **The chip slows itself down.** Low draws 56% of High's pixels and still reads 22 ms. Work that shrinks by a third without the
   time shrinking means the phone lowers the chip's speed until the frame just fits. Every number under about 25 ms is therefore a
   rest speed and not a need, and the parts measured there read wrong too. The speed test now keeps the chip busy while it measures parts.
2. **A copy of the whole picture.** The project had `androidBlitType` on Always: every frame was drawn beside the screen and
   then copied over, on every quality level. It now draws straight to the screen where the phone allows it. Low and Medium still copy
   once, because their picture is smaller than the screen.
3. **Ground, sky, people and smooth edges** were never measured. The speed test now leaves each out in turn.

Which of the three weighs most is only known after the next phone run.

### Savings that keep the look

Gains are estimates from pixel counts until the phone has measured them.

| Saving | Where | Expected | State |
|---|---|---|---|
| Grass as single tufts that turn to the viewer and thin out with distance, in place of crossed sheets to 40 m | meadows | 10 to 15 ms | done |
| No extra copy of the whole picture | everywhere | 1 to 3 ms | done, seen only on the phone |
| Let the app turn the picture to landscape itself, not Android (`vulkanEnablePreTransform`) | everywhere | 0 to 2 ms | try alone in its own phone build: if a phone gets it wrong, the picture lies on its side |
| Low and Medium: enlarge the smaller picture in the screen hardware, without the last copy | Low, Medium | 1 to 2 ms | needs sharp menus first |
| Ground: the widest pattern worked out at the mesh's corners, one texture read less per pixel | open land, streets | 0.3 ms | done |
| Sky: read from a cube picture, without the trigonometry per pixel | wide views | 0.25 ms at most | measured Jan 1, not worth it: the sky costs 3.0 cycles of 4.0, and a cube picture would add to the download |
| Houses, streets and plants: places in a stream of their own, so sorting triangles and drawing shadows read 12 bytes a corner and not 28 to 32 | everywhere | not worked out | done, also 1.4 MB less download |
| Where a plant stands worked out once and kept (`TreeField.Stands`) | woods, streets with trees | processor, not measured | done |
| High's soft shadows with 4 smoothed reads in place of Unity's 9, just as wide a blur (`FvSunSeen` in `FriendvaleLook.hlsl`) | ground, streets, houses, people, cars | 2 to 4 ms on High | done, seen only on the phone |
| Trees drawn from near to far, so leaves behind others are skipped (`TreeField.Turn`) | woods, streets with trees | 1 to 2 ms | done, seen only on the phone |
| Leaves nearest the sun first in the shadow map | everywhere with trees | 1 ms | taken back: four times the draws, and the processor's time in the Village rose by 1 to 2 ms |
| Town, ground and leaves: half the arithmetic per pixel, twice as many pixels at once | everywhere | 5 to 10 ms in town | done, seen only on the phone |
| Ground: a narrower strip where two grounds are both read | open land, woods | 0.3 to 0.5 ms | done |
| Smooth edges 2x instead of 4x | everywhere | 1 ms | would show, so only with before and after pictures |
| Ground texture sharpness at flat angles 3 to 2 | open land | 0.5 ms | would show a little, so only with before and after pictures |

Flicker checks on people and cars (Dec 29): each step of the camera is now less than a pixel, as in the world's walk. Before, near things slid 1 to 2 pixels
a step, so every thin line (a zip, a grille bar) counted as a flash and the result followed the light's contrast. The limits are unchanged. When a view comes close
to its limit, `docs/pictures/flash-*.png` shows in pink which pixels flashed.
