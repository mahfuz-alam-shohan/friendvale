// Friendvale online server (Cloudflare Worker). It only finds the right room; src/room has the rules.
// Nothing here is deployed by CI: a deploy is made by hand, and only on Mahfuz's yes.

import type { WorldRoom } from "./cloudflare/worldRoom";
import { closeCode, Refusal, refused } from "./protocol";
import { randomCode, readCode } from "./worldCode";

export { WorldRoom } from "./cloudflare/worldRoom";

export interface Env {
  WORLDS: DurableObjectNamespace<WorldRoom>;
  /** Limits per internet address. They stop code guessing and floods of new worlds. */
  JOIN_LIMIT?: RateLimit;
  MAKE_LIMIT?: RateLimit;
}

const plain = (text: string, status: number): Response => new Response(text, { status });

export async function handle(request: Request, env: Env): Promise<Response> {
  const path = new URL(request.url).pathname;
  if (path === "/health") return plain("ok", 200);

  const making = path === "/v1/new";
  const code = path.startsWith("/v1/world/") ? readCode(path.slice("/v1/world/".length)) : null;
  if (!making && !path.startsWith("/v1/world/")) return plain("not found", 404);
  if (request.headers.get("Upgrade")?.toLowerCase() !== "websocket") return plain("websocket only", 426);
  if (!making && code === null) return noSuchWorld(); // can't be a real code, so it wakes no room

  const limit = making ? env.MAKE_LIMIT : env.JOIN_LIMIT;
  const from = request.headers.get("CF-Connecting-IP") ?? "unknown";
  if (limit && !(await limit.limit({ key: from })).success) return plain("too many tries", 429);

  if (code !== null) {
    const answer = await room(env, code, "");
    return answer.status === 404 ? noSuchWorld() : answer;
  }
  for (let i = 0; i < 5; i++) {
    const fresh = randomCode((bytes) => crypto.getRandomValues(bytes));
    const answer = await room(env, fresh, `?new=${fresh}`);
    if (answer.status !== 409) return answer; // 409: that code is taken, try another
  }
  return plain("try later", 503);
}

/** Says no the same way a room does, so the game needs to understand only one kind of answer. */
function noSuchWorld(): Response {
  const { 0: phone, 1: server } = new WebSocketPair();
  server.accept();
  server.send(refused(Refusal.NoSuchWorld, 0));
  server.close(closeCode(Refusal.NoSuchWorld));
  return new Response(null, { status: 101, webSocket: phone });
}

function room(env: Env, code: string, query: string): Promise<Response> {
  const stub = env.WORLDS.get(env.WORLDS.idFromName(code));
  return stub.fetch(`https://room/${query}`, { headers: { Upgrade: "websocket" } });
}

export default { fetch: handle } satisfies ExportedHandler<Env>;
