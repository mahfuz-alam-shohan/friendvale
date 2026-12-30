# Cars: how they are made, drawn and driven

A `Car` (`Code/Runtime/Cars`) is how a car looks; `CarBody` gives it weight and makes it drivable; `CarScene` moves one along a drawn line for
stories and later traffic; `Ride` is the player getting in, the pedals and the camera; `CarPark` lets the town's parked cars come and go with
the player.

## Adding cars

- Ready-made models by vinish.dev (CC BY 4.0, credit required: `Art/Cars/LICENCES.md`). `tools/cars/ready/make.py car.glb name` turns one
  into three files; a line in `tools/cars/ready/kinds.py` gives it a name, colours and speed and finds its seats. No other code.
- The maker's cars come without makes or badges. Number plates are left out, only the empty holder stays. Before adding one, check that its
  shape doesn't look like one well-known real car.
- How the tool works: it lays one closed skin round all loose parts of the outside (left half, mirrored), another round the cabin's air, makes
  both light with meshoptimizer, and copies the maker's own detail (gaps, grilles, lamps, stitching, corners' shade) onto one sheet by rays.
- The insides stay exactly as their maker made them, black where they are black (the owner's word, Dec 30). `tidy.py` only takes faults away (slivers in the
  air, body paint shining through, blots) and copies dashboard and screens straight on from the maker's car. Dashboard, console and seats get more of the
  sheet than roof and floor (`looked_at` in `make.py`). Screens and gauges light up with the front lamps. Compare with the original before calling it done.
- `doors.py` cuts the front doors out; handles, armrests and trim on them turn along.
- `Resources/Cars/kinds.json` (kinds, colours, speed, seats) and `parked.json` (which car stands where) are plain data.

## Drawing and its share (docs/speed-budget.md: 20,000 triangles, 15 draws, 2 ms)

| Per car | Near | from about 10 m | from 40 m | from 105 m |
|---|---|---|---|---|
| Triangles | 12,000 | 3,300 | 1,300 | 550 |
| Draws | 2 (body, windows) | 2 | 1 | 1 |
| Shadow | 1 draw, 1,300 | same | 550 | 550 |

- Two texture reads and one sun shadow a pixel (colour, surface), a third only where it is dusty, and one where something mirrors: a cube picture worked out ahead from a row
  of trees and houses (`tools/cars/mirror.py`), one for every time of day. No reflection probe, no second pass, no extra light. What a pixel costs: `docs/speed-budget.md`; what a change does to the look: `python3 tools/cars/before_after.py`.
- Wheels, steering wheel, front doors, springs and lamps move in the vertex stage from a few numbers, so nothing is uploaded per frame but those.
- The change to a lighter version stays under half a pixel. Gaps and grilles are painted with smaller versions for far away, so thin lines can't
  flicker; `CarPictures` measures it with a moving camera on every world build.
- One kind is 2 sheets of 2048 px, about 6 MB in ASTC; cars of one kind share them.

- The front doors are cut out along the maker's own gap (`tools/cars/ready/doors.py`), in the finest version only; an open door always shows it.

## Paint, dust and water

- `CarLook` is what is one car's own: finish, colour, dust, water, fuel. Plain data, saved on the phone by the car's number in `parked.json`,
  eight bytes for friends (`Pack`). Change it with `car.Wear(look)`; it shows at once. Fuel runs down with every metre
  (`range` in `kinds.json`: metres on a full tank) and an empty car stops (`CarDamage.Dry`).
- Finishes are data in `kinds.json`: matt (the usual one), satin, plain. Matt reads the fewest pictures, so it is also the cheapest.
- Dust has two amounts, wheels and doors, and hood, glass and roof. It grows with the metres driven: slowly on streets, soon on earth and grass
  (`dusting` in `kinds.json`: metres until a clean car is as dusty as it gets).
- **Anything with water calls `car.Water(high, much)`**: `high` is how many metres up from the ground the water reaches (a ford 0.4, rain or a car
  wash 3), `much` from 0 to 1 how much of the dust it takes along. A hose calls it every step with a little, a car wash ends with 1. A wet car
  looks darker and shinier and dries by itself in about two minutes, faster while it drives.

## Damage

- `CarHurt` holds the facts of one car (dents, lost parts, panes, tyres, engine, burnt), `Take` adds a crash and says what fell off, `Mend` is the garage.
  All numbers are in metres a second into the car: nothing under 11 km/h, bumper and tyre from about 35, wreck from about 75, fire from 95.
- `CarDents` makes the bent shape from the facts and the ready-made mesh: sheets of metal fold round the place of the hit, buckle at their seams, tear open and
  show the bay behind. It runs on another thread (0.1 s) and hands over one mesh a frame. Which corner belongs to which sheet: `<car>_sheets.bytes`
  (`tools/cars/ready/marks.py`; run it again whenever a car's `.bytes` changes). Try it without Unity: `tools/cars/hurt` (`Program.cs` with `tools/preview/UnityStub.cs`, `CarDents.cs` and
  `CarHurt.cs` in one small .NET program, then `see.py`). What shows behind a lost bumper or bonnet: `tools/cars/ready/bay.py`.
- `CarDamage` tells the driving and the drawing, throws parts and glass about (`LostPart`, at most ten), and does steam, smoke and fire (`Puffs`: one draw for all).
- Facts are saved with the car and are small enough for friends. The same crash ends the same way on every phone.
- A bent car draws up to 17,000 triangles near by instead of 12,000; only the cars one has crashed have a mesh of their own.
- `tools/cars/ready/fittings.py` rounds steering wheel, gear lever and mirror of a newly made car; then `marks.py`.

## Garage, car wash, petrol station

See `docs/places.md`.

## Driving

- `CarDrive` is the car as sums: springs, bars, tyres, engine, brakes, and the driver's hands. It knows nothing of Unity, so `tools/cars/drive`
  measures it in seconds: `cd tools/cars/drive && dotnet build && dotnet /tmp/drive/bin/drive.dll [tests] [cars]` (standing on slopes, stopping,
  corners, left and right at speed, kerbs, flyover, drops). Do that after every change of numbers; `CarMotionTests` does the same in Unity.
- What each car is like is data: `drive` in `kinds.json` (weight, height of the weight, grip, springs, steering time), explained in `CarSetup`.
- Tyres hold a patch of road: a standing car keeps its place on a slope to a hundredth of a millimetre, and grip fades softly instead of
  letting go. Hands ease in and out, get calmer with speed, and turn into a slide by themselves.
- `CarBody` finds the ground (two rays a wheel, the second a little ahead, so a wheel rolls up a kerb), hands the forces to Unity and lets it do
  the bumping. Land is grass (less grip, it drags), country roads on it are earth. A parked car costs nothing until the player's car comes near.
- `Ride` has the pedals' travel and the camera: it swings softly, keeps bumps out of the picture, falls back a little when the car pulls away.
  On the phone a thumb that slides down a pedal eases it.

## Things that move when hit

- Bins, bollards, mailboxes, traffic signs, cones and balls. Which kinds, how heavy and how they roll: `Data/Loose/Resources/Loose/loose.json`.
  Where cones and balls lie: `town.loose` in `map.json`. A kind that is named in `loose.json` becomes loose wherever the town builder places it.
- They stand in one mesh for each 64 m block, so untouched they cost one draw a block. Within 60 m each has a sleeping body; when it is really
  moved its triangles leave the block's mesh and go with it. When the player is over 110 m away everything stands where it belongs.
- They have a layer of their own (`LooseThings.Layer`): wheels don't climb them and cameras look past them. `LooseBody.Knocked` tells the sound.

## For scenes

    var drive = new CarScene(car, points);          // a soft line through the points, heights from the ground
    drive.Step(speed, Time.deltaTime);              // the same line gives the same drive every time

Set `car.Main = true` for a close-up: always the finest version. Lamps, indicators and brake lights: `LampsOn`, `LeftIndicator`, `RightIndicator`, `Braking`.
