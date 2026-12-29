# Friendvale.Online

Online play: makes and joins worlds, comes back after a drop, keeps the shared clock right, sends this player's
movement and shows friends. Nothing else references this module, and the game runs the same with it switched off.
It is off until `OnlinePlay.TurnOn` is called, and there is no live server yet.

## How to use it

```csharp
var room = OnlinePlay.TurnOn(new Uri("wss://..."));   // once
room.Make("Rana");                                    // then show room.Code to the player
room.Join("BCD234", "Mitu");                          // false if that can't be a code
room.Leave();
```

- **For the screens:** `room.State`, `room.WhyNot` (why the server said no), `room.Code`, `room.Friends`, `room.IsOwner`,
  and for the owner `room.SetLocked(true)` and `room.Remove(friend)`.
- **In a car:** set `OnlinePlay.Me` to the car and `OnlinePlay.Action` to 1, and back to null and 0 on foot.
- **Characters:** set `OnlinePlay.MakeLook` to a function that makes a `FriendLook`. Until then a friend is a copy of the
  player's own shape.
- The world's seed is put in `WorldTime.Seed`, and only this module calls `WorldTime.Clock.AddServerTime`.

## Going live

Everything in the game is connected; only the address is missing.

1. Put `server/` online (its README says how; only on Mahfuz's yes). Phones need a secure address, so it starts with `wss://`.
2. Write that address into **`ServerAddress.cs`**, in this folder: `public const string Players = "wss://your-address";`
   Only the start of it, without `/v1/...`: the game adds that itself.
3. Build a new app. Older apps keep saying that playing together isn't open yet.

`ScreensLink.cs` connects the Join and Friends screens: making a town, its code, joining, who is here, and for the owner closing the
town and removing a friend. While the address is empty it never opens a connection. Android's Internet Access is set to Require (`ProjectSetup`).

## What is where

- `Room/` is plain C# with no Unity code, so it is also tested outside Unity against the real server (`server/game-check`).
  `OnlineRoom` is the start. `FriendTrack` makes movement smooth, `MoveSender` decides what is worth sending.
- `Wire.cs` and `Movement.cs` follow `server/protocol/README.md`. Change them together.
- The network has its own threads. `OnlineRoom.Step` runs on the game loop, once per frame, and makes no memory
  while nobody joins or leaves.

## Trying it

Test builds and the editor understand `-online-server ws://127.0.0.1:8787` (makes a world and writes its code to the log)
and `-online-world CODE` (joins one). Start the server with `npm run dev` in `server/`.

Owned by the online play work. Cars, traffic, villages, coins, saves and accounts are later steps.
