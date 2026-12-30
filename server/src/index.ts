// Friendvale online server (Cloudflare Worker). It only finds the right room; src/room has the rules.
// Nothing here is deployed by CI: a deploy is made by hand, and only on Mahfuz's yes.

import { createHash, timingSafeEqual } from "node:crypto";
import type { WorldRoom } from "./cloudflare/worldRoom";
import { closeCode, Refusal, refused } from "./protocol";
import { randomCode, readCode } from "./worldCode";

export { WorldRoom } from "./cloudflare/worldRoom";

export interface Env {
  WORLDS: DurableObjectNamespace<WorldRoom>;
  /** Limits per internet address. They stop code guessing and floods of new worlds. */
  JOIN_LIMIT?: RateLimit;
  MAKE_LIMIT?: RateLimit;
  /** The secret for looking up and deleting a world when its maker asks. Without it that isn't possible at all. */
  SUPPORT_KEY?: string;
}

const plain = (text: string, status: number): Response => new Response(text, { status });

export async function handle(request: Request, env: Env): Promise<Response> {
  const path = new URL(request.url).pathname;
  if (path === "/health") return plain("ok", 200);

  if (path.startsWith("/v1/support/")) return support(request, env, readCode(path.slice("/v1/support/".length)));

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

/** For support only: GET tells about a world, DELETE deletes it. server/README.md says how. */
async function support(request: Request, env: Env, code: string | null): Promise<Response> {
  const from = request.headers.get("CF-Connecting-IP") ?? "unknown";
  if (env.JOIN_LIMIT && !(await env.JOIN_LIMIT.limit({ key: from })).success) return plain("too many tries", 429);
  if (!env.SUPPORT_KEY || !same(request.headers.get("Authorization") ?? "", `Bearer ${env.SUPPORT_KEY}`)) return plain("not found", 404);
  if (request.method !== "GET" && request.method !== "DELETE") return plain("GET or DELETE", 405);
  if (code === null) return plain("not a code", 400);
  return env.WORLDS.get(env.WORLDS.idFromName(code)).fetch("https://room/support", { method: request.method });
}

/** Compares without telling, by how long it takes, how much was right. */
function same(a: string, b: string): boolean {
  const hash = (text: string): Buffer => createHash("sha256").update(text).digest();
  return timingSafeEqual(hash(a), hash(b));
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
