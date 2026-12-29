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
- `Resources/Cars/kinds.json` (kinds, colours, speed, seats) and `parked.json` (which car stands where) are plain data.

## Drawing and its share (docs/speed-budget.md: 20,000 triangles, 15 draws, 2 ms)

| Per car | Near | from about 10 m | from 40 m | from 105 m |
|---|---|---|---|---|
| Triangles | 11,500 | 3,300 | 1,300 | 550 |
| Draws | 2 (body, windows) | 2 | 1 | 1 |
| Shadow | 1 draw, 1,300 | same | 550 | 550 |

- Three texture reads and one sun shadow a pixel: colour, surface, and a small picture of trees and houses that the paint mirrors. Sky and road in
  the mirror are sums. No reflection probe, no second pass, no extra light.
- Wheels, steering wheel, front doors, springs and lamps move in the vertex stage from a few numbers, so nothing is uploaded per frame but those.
- The change to a lighter version stays under half a pixel. Gaps and grilles are painted with smaller versions for far away, so thin lines can't
  flicker; `CarPictures` measures it with a moving camera on every world build.
- One kind is 2 sheets of 2048 px, about 6 MB in ASTC; cars of one kind share them.

- The front doors are cut out along the maker's own gap (`tools/cars/ready/doors.py`), in the finest version only; an open door always shows it.

## Driving

- Four rays feel the road; springs, dampers and tyres push back, so kerbs, slopes, the flyover and meadows work without special cases. Where the
  ground isn't loaded yet, the map's own height carries the car.
- Steering gets calmer with speed and never asks more than the tyres hold. 0 to 100 km/h in about 9 s, stops from 100 in 43 m, 1 g in a bend.
- Parked cars are asleep and cost no physics. A car somebody leaves goes back to sleep by itself.
- `Ride.Changed` tells when the player gets in or out; `CarKind.seats`, `CarPark.Door` and the steering column (`CarModel.Column`) are the places
  for a sitting person and their hands.

## For scenes

    var drive = new CarScene(car, points);          // a soft line through the points, heights from the ground
    drive.Step(speed, Time.deltaTime);              // the same line gives the same drive every time

Set `car.Main = true` for a close-up: always the finest version. Lamps, indicators and brake lights: `LampsOn`, `LeftIndicator`, `RightIndicator`, `Braking`.
