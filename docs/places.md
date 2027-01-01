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
  The button is asked for its finger before the steering and the view (`ShowPlay.TouchDeed`), since it lies on both. With nothing to press yet a place tells what to do next
  (`Place.Tell`, `Deed.Tell`): one short line in the button's place. `Show.Marks` puts all three kinds on the big map and the nearest on the little one.
- **Where a car stops** is a `Berth` (`Runtime/Places/Berth.cs`): a bay beside each pump, the one before the charger, the middle of the wash, the lift. Its corners are painted on
  the yard (`ServicePlots.Bay`) and shine when a driver comes near: yellow with running arrows, green once the car can be taken. Taken is any slow, roughly straight stop nearby
  (pumps: 5 m along, 2.3 m aside; wash and lift: in line with the door from the yard on). One tap, and the car rolls into its exact place by itself; then the hose goes in,
  the wash starts or the workshop opens. In the wash the stop and go lamp on the far wall works. The shine is one small mesh and one draw (`Places/Berth.shader`, 2.3 cycles a dot).
  A new place for cars should use a `Berth` too and never ask for an exact stop.
- **From the street:** `Tests/Online/PlayMode/PlacesFromTheStreetTests.cs` drives in with thumbs on the real buttons, alone and as a guest in a friend's town; the same drive is the
  film "places" (`Editor/Pictures/ServiceFilm.cs`).
- `GaragePlace` is also `IWorkshop`, all the garage's screen knows. Paints are in `kinds.json` (`paints`), wheels are those of the six cars. No prices yet: they come with money.
- `Places.Tow` brings a wreck or an empty car to the lift, with a quarter of petrol.
- **Rain, river:** call `car.Water(height, much)` and `Puffs.Water`; the rest is there. Sounds: `Noises.Make` each frame while something goes on.
- Pictures of all of it are taken with the world's (`PlacePictures`), a whole day of a car's life is `Tests/PlayMode/PlacesPlayTests.cs`.
