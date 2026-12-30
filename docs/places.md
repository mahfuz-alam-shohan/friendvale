# Garage, car wash and petrol station

- **Where they stand** is data: plots in `map.json` whose `building` is `garage`, `carwash` or `petrol`. Any number, anywhere; nothing asks for a certain place. Where
  bays, pumps and drives lie on such a plot: `World/Map/ServicePlaces.cs`, used by the town's builder and by the game, so both agree. The land under the plot is levelled.
- **House and inside are two things.** The town builder places the house with open doors (`Editor/Town/ServicePlots.cs`) and a small mesh of shut doors and dark panes. When
  somebody comes within 46 m the inside is read (`PlaceFile`: from storage by itself, sums on another thread, one piece a frame) and the shut doors go; at 62 m it leaves
  again. What stands outside (pumps, washer) comes at 120 m. Far away it all costs nothing.
- **Light** inside is worked out ahead for every corner (`tools/art/places.py`, embree rays): how much lamplight and how much daylight reaches it. `Room.shader` draws it with
  two texture reads and no light. The town's own sheets are used, so an inside is one or two draws.
- **At night** the lamps under the canopy and what falls out of windows and doors lies on yard, columns and walls as pools known beforehand (`TownBuilder.Gleam`, `ServicePlots`: Pool,
  Spill, Lit), one draw for each cell of the town like the pools under street lamps. Whoever stands inside gets a soft shade at the feet (`SoftShade`), since no sun throws one there.
  Cars and people under those lamps are lit too: `Places.Light` tells the shaders which yard is near (`FvLampNear`), worked out at the corners.
- **New or changed inside:** `tools/art/service.py` (houses), `places.py` (rooms), `machines.py` (ready-made machines); `python3 tools/art/make_places.py`, and
  `make_library.py` when a house changed. Boxes nobody walks through are in the same file.
- **What one can do** goes through `Deed`: a place offers one thing (icon, words, how far it is), the screen shows one button and says when it is pressed.
- `GaragePlace` is also `IWorkshop`, all the garage's screen knows. Paints are in `kinds.json` (`paints`), wheels are those of the six cars. No prices yet: they come with money.
- `Places.Tow` brings a wreck or an empty car to the lift, with a quarter of petrol.
- **Rain, river:** call `car.Water(height, much)` and `Puffs.Water`; the rest is there. Sounds: `Noises.Make` each frame while something goes on.
- Pictures of all of it are taken with the world's (`PlacePictures`), a whole day of a car's life is `Tests/PlayMode/PlacesPlayTests.cs`.
