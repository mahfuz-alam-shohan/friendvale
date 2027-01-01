# Online: steady and shared (handover)

Branch `claude/online-steady`, from main on Dec 30, 2026. The owner on his first try: "online has serious connectivity issues", "We want proper online
connection and experience", and he asked how friends will sit together in a car. He said yes on Dec 31, 2026: it is on the live server and in app 0.1.134 on internal testing.

## 1. The connection

Measured on a computer with a made-up bad network (Mono, the same family of runtime as Unity's), old code against new. Not measured on a phone.

| What | Old | New |
|---|---|---|
| One of the server's addresses doesn't answer | never got in (tried 40 s) | in after 0.3 s |
| How late a friend is shown, 200 ms there and back | 435 ms | 255 ms |
| The same with 5% lost packets and uneven delay | 786 ms, jumps | 479 ms, no jumps |
| Internet dies silently (Wi-Fi to mobile) | noticed after 26 s, then a visible break | replaced without a visible break |

Causes, proven there: the ready-made WebSocket waits on the first address only; it holds small messages back until the last one was answered; joining gave
up after 12 s while one try took 15 s; the only sign of a dead connection was a long silence.

Guesses, not proven: Android's backup copied the secret to a second phone, so two phones pushed each other out (closed anyway, `Remembered.cs`; the
price is that worlds made with older test apps lose their owner); a mobile provider that blocks `workers.dev` (would need an own domain).
Which of these he met on his phone is not known.

`Trouble` numbers players may send in a picture: 1 the name wasn't found, 2 no address answered, 3 the secure part took too long, 4 not safe (date of the
phone, or a Wi-Fi login page), 5 a strange answer, 6 too many tries, 7 connected but not let in.

A fault of the new link itself, found by the pretend phones and fixed the same day: a message of exactly 127 bytes closed the connection, so one player
came and went every second. `WebSocketLinkTests` now sends every length.

## 2. Friends' cars and riding along

- The server keeps for each car who sits on which of its four seats, and how it is (place, look, doors, lights, damage). First come, first served; one driver.
- Messages 8, 9, 73 and 74 are new, the protocol number is still 1: the app that is out now works with the new server, and this app works with the server
  that is live now (then cars are not shared, as before). See `server/protocol`.
- In the game: `OnlineCars` (cars and server), `CarFollow` (a friend's car moves), `CarState` (a car in at most 100 bytes), `Ride` (seats, getting out).
- If the driver leaves or loses the connection, the car stands still and the passengers can get out. A dropped player's seat may be taken by another.

Known limits: rear passengers get in at the front door of their side; a friend's car pushes like a solid moving wall; a parked car that a friend pushes is
corrected about twice a second; friends' cars make no engine sound.

## 3. Checked, and not checked

- `dotnet test server/game-check/tests` 126, `npm test` 53, and pretend phones on a bad network with drops and a server stop: 8 of 8 see each other, each
  in its own seat, all cars the same on every phone.
- Unity's pictures (run 52800815076) showed every passenger drawn in the driver's seat, in the driver's pose. The pose list was on the material, and
  Unity hands that over once for neighbours it draws in one go (SRP batcher). It is on each renderer now (`Person.cs`), and run 52810512642 shows four people
  in four seats: `car-friends`, `car-two-front`, `car-two-side`, `car-passenger-sees`. Any two people close together could have met this, on foot too (a guess).
- Run 52810512642: 243 of 243 editor tests, 17 of 18 play tests. The one that failed got to its end; it only tripped over its own line in the log. Mended:
  run 52817222934 passed all 243 editor and 18 play tests.
- Not yet: two real phones, frame rate on a phone with friends' cars.
- Next: the owner's yes for the server, a store build and main. The server first: the app that is out now goes on working with it, towns are kept, whoever
  plays at that moment is reconnected. No deploy from GitHub: `npx wrangler deploy` in `server/`, from this branch, by a session that is signed in to Cloudflare.
