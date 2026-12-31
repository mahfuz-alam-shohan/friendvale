# People: how they are made, dressed, moved and drawn

Everybody in the game (player, friends, later townspeople) is a `Person` (`Code/Runtime/People`). Whoever owns one calls `Move` once a
frame with where the body is; the rest follows from that.

## Adding people and clothes

- `Art/People/Resources/People/people.json` lists heads (with hair), tops and bottoms. A new one is a new line plus its files; no code.
- `tools/people/parts.py` cuts ready-made people into these parts and makes four versions for near and far. All men share one set of bones,
  all women another, and every head fits every body, so a friend's own face later is one more head on the same neck ring.
- `Look` says what somebody wears: four short names, small enough to save and to send. `Catalog.Fit` repairs any wish that can't be worn.
- The player's look is `PlayerBody.Current.Choose(look)`; it is kept on the phone. Friends get a look from their number until the online
  messages carry looks.
- Sources and licences: `Art/People/LICENCES.md`. Everything may be used in a game that is sold; the notice there must be shown in the credits.

## Movement

- `Mover` (plain C#, no Unity) mixes recorded movements from how the body really moves. A foot that has landed stays where it is until it
  lifts; feet fit to slopes and steps; nobody walks in step with anybody else.
- It knows: standing, walking to sprinting, turning on the spot, jumping from standing and from a run, sitting, slopes, steps, crouching,
  balancing, climbing onto edges from 0.5 to 2.15 m, ladders, a hard landing and a roll.
- Standing means upright: `upright` in `motions.py` levels hips and shoulders of every recorded standing pose, and nobody leans with a slope unless
  they walk. `tools/people/upright.py` and the test `EverybodyStandsUpright` measure it after stops, turns, a kerb and a slope.
- What can be climbed is found by its shape when the player presses jump in front of it. Put `NoClimb` in a thing's name to forbid it.
- A face can smile and move its brows: `Mover.Mood` from -1 (angry) to 1 (glad), on top of the small smile people have for somebody near.
  Three bones for it (`Bone.MouthL`, `MouthR`, `Brow`) are only drawn; movements still hold 33.
- New movements are data: a line in `tools/people/motions.py`, no new code. Moves for one moment (waving, a handshake, a scene) are a
  `StoryMove`: any person, an exact place and time, two people on one clock, and it fades back into normal play from any pose.
- `Person.BonePlace(Bone.HandR, ...)` gives the place for something held; `Mover.GripRight` closes the hand round it.
- `tools/people/film` runs the game's own movement code without Unity, measures it (foot slide, jolts, feet in the ground) and
  `previews.py` makes videos of it.

## Drawing and its share (docs/speed-budget.md)

| Per person | Near | from 7 m | from 18 m | from 50 m |
|---|---|---|---|---|
| Triangles | 7,400 | 3,500 | 1,700 | 700 |
| Draws | 1, 1 for the patch under the feet, and 1 for the shadow with the 1,700 model | same | same | same |
| Texture reads per pixel | 2 and the shadow | 2 and the shadow | 1 and the shadow | 1 |

- Head, top, bottom and hair are layers of one texture array, so a dressed person is one draw. The body is bent in the vertex stage from
  33 bones; the phone's processor only works out the bones (about 0.01 ms on a computer).
- Nothing flickers: the change to a lighter version stays under half a pixel; hair edges go through MSAA; hands, feet, neck and clothes share
  their skin weights where they lie on each other; people don't shade themselves with the coarse shadow map (their own shade is baked).
- A soft patch lies where somebody touches the ground on every level: faint beside the sun's shadow, strong beyond its reach or without it.
- Room for: the player close up and about 12 more people in sight.

## Ready for story scenes

- `tools/people/closeup.py` proves that the same heads carry all the source's bones: jaw, lips, corners of the mouth, cheeks, eyebrows, lids,
  eyes and every finger (picture: `docs/pictures/people-feelings-check.jpg`). A close-up version with these bones and full-size sheets gets its own
  files and is loaded only for a scene; everyday people stay as light as they are.
- Already there: looking at something and at each other, living eyes (`Gaze.cs`), blinking, opening the jaw, moves on a shared clock, holding things.
