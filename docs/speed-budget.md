# Friendvale speed budget

Target phone: the test phone NIC-LX2 (Mali-G52 MC2 GPU, 2 GB RAM).
Every change is checked against these numbers. If a change breaks one, it is fixed or dropped before it goes in.

## Frame time (Medium quality, NIC-LX2)

| What | Limit |
|---|---|
| Whole frame | 33 ms (30 frames a second), slow frames (95th percentile) under 40 ms |
| Main thread (game logic, scripts) | 12 ms |
| GPU | 28 ms |
| Draw calls on screen | 120 |
| Triangles on screen | 150,000 |
| Real-time lights | 1 sun; extra lights only per vertex, none on Low |
| Shadows | one sun shadow map, 1 cascade, 1024 on Medium |

High quality may target 60 frames a second on stronger phones. Low must still look good: same art, simpler light.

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
| Low | 75% | off | off | 2x | 20 m |
| Medium (default) | 85% | 1024, 35 m | off | 4x | 38 m |
| High | 100% | 2048, 50 m | on | 4x | 55 m |

MSAA is resolved inside the GPU's tiles on Mali, so 4x costs very little memory bandwidth. The look is realistic:
small shaders of our own (`Art/Shaders`), CC0 photo textures in a few shared sheets (ASTC), one real-time sun shadow,
shade baked into houses, crowns and the ground under trees, and sky light set for each of the four times of day.
Haze, filmic tone and colour grading are worked out in those shaders, so there is no full-screen pass at all.

Players will only see a few settings, as in real games: Graphics quality (Auto, Low, Medium, High), Frame rate (30, 60), Shadows (Off, Low, High), Smooth edges (Off, Fast, Best). Everything else follows the quality level.

## How it is measured

- Test builds (development builds) show a frame timer in the top-left corner: average ms, slow ms, frames a second,
  and on the second line the real CPU and GPU time per frame (the room left under the 30 fps cap).
  Buttons step through the times of day and the quality levels.
- Players never see it.
- Every world build logs what each of its pictures costs (`Cost <view>`): triangles and draws in sight on Medium, sun shadows not counted.
