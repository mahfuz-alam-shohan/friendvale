# Online: steady and shared (handover)

Branch `claude/online-steady`, from main on Dec 30, 2026. The owner on his first try: "online has serious connectivity issues", "We want proper online
connection and experience", and he asked how friends will sit together in a car. Nothing here is on the live server or in an app until he says yes.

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
