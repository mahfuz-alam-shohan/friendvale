# Friendvale.World (shared world rules)

Plain C# with no Unity code (`noEngineReferences`), so every phone and the tests get exactly the same answers.

Rules for anything shared between players:
- Work out positions and states from the shared clock and seed. Never build them up frame by frame, never use physics, never use `Time.time` or `UnityEngine.Random`.
- Random picks use whole numbers only (phone chips can round decimals differently).
- Ids for villages, houses, doors and parked cars come from the world data, made by editor tools when an area is made. They are never made while the game runs, so streaming an area in and out keeps them.
- Smoothing on screen may use frame time, but only for drawing, never for shared state.
- The graphics level changes who is drawn, not who exists.

Owned by the online play work: the clock, seed, whole-number random and timetables go here.
