# Friendvale server

The online server for Friendvale: a Cloudflare Worker in TypeScript (rooms as Durable Objects, saves in D1).
It lives outside `Assets/`, so Unity never imports it.

- `npm ci` then `npm run lint`, `npm run typecheck`, `npm test`
- GitHub runs these (the **Server check**) only when something in `server/` changes.
- There is no deploy step in CI. A manual deploy is added later and runs only on Mahfuz's yes.
