# Friendvale server

The online server for Friendvale: a Cloudflare Worker in TypeScript. Each world is one room (a Durable Object).
It lives outside `Assets/`, so Unity never imports it.

**Nothing here deploys by itself.** A deploy is made by hand and only on Mahfuz's yes.

## What is where

| Folder | What |
|---|---|
| `protocol/` | The message format, written down once, and the known bytes that both sides test |
| `src/room/` | The rules of a room, in plain TypeScript with no Cloudflare code, so they can move to another machine |
| `src/cloudflare/` | Runs a room as a Durable Object: connections, storage, sleeping |
| `src/index.ts` | Finds the right room for a join code, and limits tries per internet address |
| `test/` | Tests of the rules, and of the real Worker run on this computer |
| `game-check/` | The game's own C# online code without Unity: its tests, and many pretend phones against the real server |

## How a room works

- A phone makes a world and gets a join code. The phone's secret key is its identity; the server keeps only a hash of it.
  Accounts take its place in a later step.
- Friends join at any time. The first message has the clock, the seed, and who is here and where.
- A dropped player keeps their place for 2 minutes. No phone is the host, so the world goes on without its owner.
- Movement goes out 10 times a second in one message: the 12 nearest players each time, the rest once a second.
- Nobody moves, or a player is alone: nothing is sent, and the room sleeps while everyone stays connected.
- Different protocol or world data version: the phone is told whether its game is too old or too new. A world moves on to
  newer world data when nobody with the older one is in it, and never goes back.
- The owner can lock the world (nobody new) or remove someone (who can't come back with the same phone key).
- The owner can delete the world. Everything saved about it goes, and its code leads nowhere.
- Each player has a mark that is the same in every world, so a phone can go on hiding someone its player blocked.
- Wrong or too many messages end only that phone's connection.

The numbers are in `src/room/settings.ts`. Up to 100 players are let in, but only 8 are tested so far.

## When someone asks us to delete their town

`SUPPORT_KEY` is a secret of the Worker (`npx wrangler secret put SUPPORT_KEY`), never in this repository. Look first, then delete:

```
curl -H "Authorization: Bearer $SUPPORT_KEY" https://friendvale-server.mahfuz-alam-shohan.workers.dev/v1/support/CODE
curl -X DELETE -H "Authorization: Bearer $SUPPORT_KEY" https://friendvale-server.mahfuz-alam-shohan.workers.dev/v1/support/CODE
```

The first answers when the town was made (milliseconds since 1970), whether it is closed to new friends and how many are in it.
To be sure that a town is the writer's own, ask them to close it to new friends and look again. Deleting can't be undone.

## Run and test

```
npm ci
npm run lint && npm run typecheck && npm test      # test runs the real Worker on this computer
npm run dev                                         # the server on ws://127.0.0.1:8787, no account needed
dotnet test game-check/tests                        # the game's online and clock code (needs .NET 8)
cd game-check/players && dotnet run -c Release -- 8 1 bad     # 8 phones for 1 minute on a bad connection
```

GitHub runs the **Server check** (lint, types, tests) when `server/` changes, and the **Online check** (the two `dotnet` lines)
when the server or the game's online code changes. Neither deploys anything.
