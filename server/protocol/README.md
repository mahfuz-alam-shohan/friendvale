# The messages between phones and the server

This is the one place where the format is written down. `src/protocol.ts` (server) and
`Assets/_Friendvale/Code/Online/Room/Wire.cs` (game) follow it, and both are tested with the same
bytes in `known-bytes.txt`. Protocol version: **1**.

Phones talk over a WebSocket. Each message is one binary frame. Numbers are little-endian. Text is
one length byte, then UTF-8.

| Address | What it does |
|---|---|
| `/v1/new` | Make a world. Its join code comes in Welcome |
| `/v1/world/CODE` | Join the world with this code (6 letters or digits, no vowels, no 0 or 1) |
| `/health` | Answers `ok` |

The only text frame is `ping`, answered with `pong`. Cloudflare answers it by itself, so it doesn't
wake a sleeping room.

## Phone to server

| Type | Name | Content |
|---|---|---|
| 1 | Hello | protocol (1 byte), world data version (2), the phone's secret key (16), name (text) |
| 2 | Move | movement (10) |
| 3 | AskTime | a number to match the answer (1) |
| 4 | Leave | nothing. Gives the place up at once |
| 5 | Lock | 1 = nobody new may join, 0 = open. Owner only |
| 6 | Remove | player number (1). Owner only |
| 7 | Delete | nothing. Deletes the world for good; everyone in it gets NoSuchWorld. Owner only |
| 8 | Sit | car (1), seat (1): 0 = driver, 1 = beside, 2 and 3 = behind. Seat 255 = out of the car. Answered with Seats |
| 9 | Car | car (1), how it is now (1 to 100 bytes, see below) |

Hello comes first, within 10 seconds. Its first four bytes never change in any version, and neither
does Refused, so old and new games always understand a "no".

## Server to phone

| Type | Name | Content |
|---|---|---|
| 65 | Welcome | your number (1), server time (6), seed (8), world flags (1), code (6 letters), number of others (1), then for each other: a player |
| 66 | Refused | reason (1), the server's protocol (1), the world's data version (2) |
| 67 | Player | a player |
| 68 | Gone | player number (1), 0 = left, 1 = removed by the owner |
| 69 | Moves | for each player who moved: player number (1), movement (10) |
| 70 | Time | the number from AskTime (1), server time (6) |
| 71 | World | world flags (1) |
| 72 | Marks | for each player: player number (1), mark (8). Follows Welcome and each Player who joins |
| 73 | Seats | for each car: car (1), then for each of four seats a player number or 0 |
| 74 | Cars | for each car: car (1), how many bytes follow (1), how it is |

- **A player:** number (1 to 250), flags (1), name (text), then movement (10) if flag 4 is set.
- **Player flags:** 1 = away (the connection dropped, the place is kept), 2 = owner, 4 = has a movement.
- **Mark:** the same for a player in every world, made from their key so that nothing can be worked out from it. A phone
  remembers the marks of the players it blocked. Games from before Marks ignore the message.
- **World flags:** 1 = locked, and in Welcome only: 2 = you are the owner, 4 = the server shares cars. A phone sends
  Sit and Car only to a server that said so, because older ones don't know them. Older phones ignore Seats and Cars.
- **Server time:** milliseconds since 1970, UTC.

### Refused reasons

The connection is closed right after, with code 4000 + reason.

| Number | Name | Should the game try again by itself? |
|---|---|---|
| 1 | GameTooOld | no, the player must update |
| 2 | GameTooNew | no, the server or the friends in the world have an older game |
| 3 | NoSuchWorld | no |
| 4 | Locked | no |
| 5 | Full | no |
| 6 | Removed | no |
| 7 | BadMessage | yes, slowly |
| 8 | TooFast | yes, slowly |
| 9 | Replaced | no, the same player joined from somewhere else |
| 10 | TryLater | yes, slowly |

## Cars

A car goes by its number in the town (`Art/Cars/Resources/Cars/parked.json`), the same on every phone. After Welcome the
phone hears of every car that isn't where the game puts it (Cars), then who sits where (Seats, sent even when empty).

- **One seat, one player.** The server gives a seat to the first who asks and answers with Seats, whether it worked or
  not. A seat is free again when its player gets out or leaves, and may be taken while the player's connection is dropped.
- **The driver's phone moves the car.** While driving, Move says where the car is (action 7); friends work out wheels,
  steering, lean and brake lights from that. Passengers (action 8) are drawn in their seat.
- **Car** says what Move doesn't: where it was left, paint, dust, fuel, water and damage. Only the driver may say it, or
  anyone while nobody drives. The server keeps the last one for each car and doesn't look inside. The layout is in
  `Code/Online/CarState.cs`.

## Movement, 10 bytes

| Bits | What | Unit |
|---|---|---|
| 14 | when, on the shared clock | milliseconds, starts again every 16.384 s |
| 18 | x | 1/64 m, from -1024 m to 3072 m |
| 18 | z | the same |
| 14 | height | 1/32 m, from -128 m to 384 m |
| 7 | direction faced | 1/128 of a turn |
| 5 | speed | 2 m/s, rounded up. 0 only when standing still |
| 4 | action | 0 to 6 = on foot, in the air, sitting, crouching, ladder, climbing, edge. 7 = drives a car, 8 = rides in one |

They are packed as two 4-byte numbers and one 2-byte number, lowest bits first:
`when | x << 14`, then `z | height << 18`, then `direction | speed << 7 | action << 12`.

Every possible 10 bytes is a real place near the map, so a broken or cheating phone can't send a value
that breaks another phone.

## Changing the format

Raise `PROTOCOL` in `src/protocol.ts` and `Wire.Protocol` in the game together, change `known-bytes.txt`,
and run both tests.
