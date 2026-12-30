# Friendvale.Online

Online play: makes and joins worlds, comes back after a drop, keeps the shared clock right, sends this player's
movement and shows friends. Nothing else references this module, and the game runs the same with it switched off.
It is off until `OnlinePlay.TurnOn` is called, which the Join and Friends screens do when the player uses them.

## How to use it

```csharp
var room = OnlinePlay.TurnOn(new Uri("wss://..."));   // once
room.Make("Rana");                                    // then show room.Code to the player
room.Join("BCD234", "Mitu");                          // false if that can't be a code
room.Leave();
```

- **For the screens:** `room.State`, `room.WhyNot` (why the server said no), `room.Code`, `room.Friends`, `room.IsOwner`,
  for the owner `room.SetLocked(true)`, `room.Remove(friend)` and `room.Delete()`, and `OnlinePlay.Block(friend, true)`,
  which hides a player in every world and is kept on the phone.
- **In a car:** set `OnlinePlay.Me` to the car and `OnlinePlay.Action` to 1, and back to null and 0 on foot.
- **Characters:** set `OnlinePlay.MakeLook` to a function that makes a `FriendLook`. Until then a friend is a copy of the
  player's own shape.
- The world's seed is put in `WorldTime.Seed`, and only this module calls `WorldTime.Clock.AddServerTime`.

## The server's address

It stands in **`ServerAddress.cs`**, in this folder, and nowhere else. Now it is the test server, live since Dec 29, 2026 from `server/` (commit
eafad5d): `wss://friendvale-server.mahfuz-alam-shohan.workers.dev`. Only the start of the address: the game adds `/v1/new` and
`/v1/world/CODE` itself. Phones need a secure address, so it starts with `wss://`. A change reaches players only with a new app. Emptied, the
game sends nothing and the screens say that playing together isn't open yet.

There are no accounts yet, so anyone with the address can make worlds. A change to the live server needs Mahfuz's yes.

`ScreensLink.cs` connects the Join and Friends screens: making a town, its code, joining, who is here, and for the owner closing the
town and removing a friend. The room keeps trying by itself; the player hears after 5 seconds that it is slow, after 20 that it doesn't work
(at once when the phone has no internet), and after a minute it stops and the player goes on alone. A number in the message is the `Trouble` in
`ILink.cs`. Android's Internet Access is set to Require (`ProjectSetup`).

## What is where

- `Room/` is plain C# with no Unity code, so it is also tested outside Unity against the real server (`server/game-check`).
  `OnlineRoom` is the start. `FriendTrack` makes movement smooth, `MoveSender` decides what is worth sending.
- `Wire.cs` and `Movement.cs` follow `server/protocol/README.md`. Change them together.
- **Getting and staying connected** (why it is made this way: `docs/online-steady.md`). `FastestWay` tries all of the server's addresses, each
  a quarter of a second after the last, and takes the first that answers. `WebSocketLink` is our own small WebSocket on it, because the ready-made
  one waits for ever on a dead address and holds small messages back. `OnlineRoom` makes a new connection as soon as the old one goes quiet or the
  phone changes to another internet, and changes over only once the new one is let in, so the player notices nothing.
- `Remembered.cs`: the phone's secret (kept out of Android's backups, or two phones would push each other out) and the world to come back to
  when the app was ended less than half an hour ago.
- The network has its own threads. `OnlineRoom.Step` runs on the game loop, once per frame, and makes no memory
  while nobody joins or leaves.

## Trying it

Test builds and the editor understand `-online-server ws://127.0.0.1:8787` (makes a world and writes its code to the log)
and `-online-world CODE` (joins one). Start the server with `npm run dev` in `server/`.

Owned by the online play work. Cars, traffic, villages, coins, saves and accounts are later steps.
