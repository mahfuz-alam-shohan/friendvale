# Online tests

- The files here are plain C# and run in Unity's EditMode, and outside Unity with `dotnet test server/game-check/tests`.
- `PlayMode/` starts online play in the real World scene, with a tiny server inside the test.
- Many games in one room: `server/game-check/players` runs the game's online code as many phones against the real
  server, on GitHub in the Online check. Two full Linux builds of the game would add a second build to the Unity check,
  so that waits until something can go wrong that only two whole games would show.
