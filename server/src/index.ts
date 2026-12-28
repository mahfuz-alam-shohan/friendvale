// Friendvale online server (Cloudflare Worker).
// Placeholder only: the online module's author fills this in (rooms as Durable Objects, saves in D1).
// Nothing here is deployed by CI.

// Bindings (Durable Objects, D1) are added here when the server is written.
export type Env = Record<string, never>;

export function handle(request: Request): Response {
  const url = new URL(request.url);
  if (url.pathname === "/health") {
    return new Response("ok", { status: 200 });
  }
  return new Response("not found", { status: 404 });
}

export default {
  fetch(request: Request): Response {
    return handle(request);
  },
} satisfies ExportedHandler<Env>;
