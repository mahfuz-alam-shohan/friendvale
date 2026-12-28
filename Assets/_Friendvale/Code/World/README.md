# Friendvale.World (shared world rules)

Plain C# with no Unity code (`noEngineReferences`), so every phone and the tests get exactly the same answers.

Rules for anything shared between players:
- Work out positions and states from the shared clock and seed. Never build them up frame by frame, never use physics, never use `Time.time` or `UnityEngine.Random`.
- Random picks use whole numbers only (phone chips can round decimals differently).
- Ids for villages, houses, doors and parked cars come from the world data, made by editor tools when an area is made. They are never made while the game runs, so streaming an area in and out keeps them.
- Smoothing on screen may use frame time, but only for drawing, never for shared state.
- The graphics level changes who is drawn, not who exists.

## How to use it

```csharp
long now = clock.Now(tickMs);                      // once per frame; use it for the whole frame
DayMoment day = DayCycle.At(now);                  // day.Time, and day.ChangePerMille for the fade
WeatherMoment weather = WeatherCycle.At(seed, now);
TimetableMoment stop = busRoute.At(now, startMs);  // stop.Step, stop.Between(0, roadLengthMm)
int colour = WorldRandom.Below(8, seed, PickFor.CarColour, carId, 0);  // add CarColour to PickFor first
```

- `WorldClock` is given the time and never reads it. `tickMs` comes from one `Stopwatch` for the whole game. The game keeps one clock; only online play calls `AddServerTime`.
- `Eased` means nothing to do. `Jumped` means time moved by more than 5 seconds, or a join: put things at their new place without sliding.
- After the phone sleeps the stopwatch may be behind. Online, ask the server for the time again. Alone, call `RestartFromPhone`.
- Everything else is a plain function of seed and time. Ask in any order, as often as you like; nothing makes memory after loading.
- Every kind of random pick has its own number in `PickFor`. Add at the end, never renumber.
- The lengths of the day and the weather chances are in `WorldSettings`. Changing them, `PickFor` numbers or `WorldRandom` changes every world: raise `WorldData.Version` and update the known values in `Tests/EditMode/World`.

Owned by the online play work.
