import { createHash } from "node:crypto";
import { DurableObject } from "cloudflare:workers";
import type { Env } from "../index";
import { MAX_PHONE_MESSAGE } from "../protocol";
import type { Host, Link, LinkMemory, Saved, SavedCar, SavedPlace, SavedWorld } from "../room/ports";
import { Room } from "../room/room";
import { TICK_MS } from "../room/settings";

/**
 * One world's room on Cloudflare (a Durable Object). All the rules are in src/room.
 *
 * It uses the hibernation API: when nobody moves, the room sleeps and costs nothing, while the phones
 * stay connected. What must survive a sleep is kept with each connection, the rest in storage.
 */
export class WorldRoom extends DurableObject<Env> implements Host {
  private readonly room: Room;
  private readonly links = new Map<WebSocket, SocketLink>();
  private ticker: ReturnType<typeof setInterval> | undefined;
  private wakeTime: number | null | undefined;

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair("ping", "pong"));
    const sleepers: [Link, LinkMemory][] = [];
    for (const socket of ctx.getWebSockets()) {
      const memory = socket.deserializeAttachment() as LinkMemory | null;
      if (memory && socket.readyState === WebSocket.OPEN) sleepers.push([this.linkOf(socket), memory]);
    }
    this.room = new Room(this, this.load(), sleepers);
  }

  override async fetch(request: Request): Promise<Response> {
    const url = new URL(request.url);
    if (url.pathname === "/support") {
      const about = this.room.about();
      if (about && request.method === "DELETE") this.room.deleteWorld();
      return Response.json(about, { status: about ? 200 : 404 });
    }
    const newCode = url.searchParams.get("new");
    if (newCode !== null && this.room.taken) return new Response("taken", { status: 409 });
    if (newCode === null && !this.room.taken) return new Response("no such world", { status: 404 });
    const { 0: phone, 1: server } = new WebSocketPair();
    this.ctx.acceptWebSocket(server);
    this.room.open(this.linkOf(server), newCode);
    return new Response(null, { status: 101, webSocket: phone });
  }

  override webSocketMessage(socket: WebSocket, data: string | ArrayBuffer): void {
    // Anything too long is cut, not copied: it is refused either way.
    const message = typeof data === "string" ? "" : new Uint8Array(data, 0, Math.min(data.byteLength, MAX_PHONE_MESSAGE + 1));
    this.room.message(this.linkOf(socket), message);
  }

  override webSocketClose(socket: WebSocket): void {
    this.lost(socket);
    try {
      socket.close(1000);
    } catch {
      // already closed
    }
  }

  override webSocketError(socket: WebSocket): void {
    this.lost(socket);
  }

  override alarm(): void {
    this.wakeTime = undefined;
    this.room.wake();
  }

  private lost(socket: WebSocket): void {
    this.room.closed(this.linkOf(socket));
    this.links.delete(socket);
  }

  private linkOf(socket: WebSocket): SocketLink {
    let link = this.links.get(socket);
    if (!link) {
      link = new SocketLink(socket, this.ctx);
      this.links.set(socket, link);
    }
    return link;
  }

  private load(): Saved {
    const kv = this.ctx.storage.kv;
    return {
      world: kv.get<SavedWorld>("world") ?? null,
      places: [...kv.list<SavedPlace>({ prefix: "place:" })].map(([, place]) => place),
      removed: [...kv.list({ prefix: "removed:" })].map(([key]) => key.slice("removed:".length)),
      cars: [...kv.list<SavedCar>({ prefix: "car:" })].map(([, car]) => car),
    };
  }

  // What the room asks for.

  now(): number {
    return Date.now();
  }

  random(bytes: Uint8Array): Uint8Array {
    return crypto.getRandomValues(bytes);
  }

  hash(key: Uint8Array): string {
    return createHash("sha256").update(key).digest("hex");
  }

  saveWorld(world: SavedWorld): void {
    this.ctx.storage.kv.put("world", world);
  }

  savePlace(place: SavedPlace): void {
    this.ctx.storage.kv.put(`place:${place.number}`, place);
  }

  deletePlace(number: number): void {
    this.ctx.storage.kv.delete(`place:${number}`);
  }

  saveRemoved(keyHash: string): void {
    this.ctx.storage.kv.put(`removed:${keyHash}`, 1);
  }

  saveCar(car: SavedCar): void {
    this.ctx.storage.kv.put(`car:${car.car}`, car);
  }

  deleteAll(): void {
    this.wakeTime = undefined;
    void this.ctx.storage.deleteAlarm();
    void this.ctx.storage.deleteAll();
  }

  startTicking(): void {
    this.ticker ??= setInterval(() => this.room.tick(), TICK_MS);
  }

  stopTicking(): void {
    clearInterval(this.ticker);
    this.ticker = undefined;
  }

  wakeAt(time: number | null): void {
    // Being woken a little early only means asking again, so a later time isn't worth a write.
    if (this.wakeTime === time) return;
    if (time !== null && this.wakeTime && this.wakeTime <= time && this.wakeTime > Date.now()) return;
    this.wakeTime = time;
    if (time === null) void this.ctx.storage.deleteAlarm();
    else void this.ctx.storage.setAlarm(time);
  }
}

class SocketLink implements Link {
  constructor(
    private readonly socket: WebSocket,
    private readonly ctx: DurableObjectState,
  ) {}

  send(bytes: Uint8Array): void {
    try {
      this.socket.send(bytes);
    } catch {
      // The phone is gone. The close event tells the room.
    }
  }

  close(code: number): void {
    try {
      this.socket.close(code);
    } catch {
      // already closed
    }
  }

  keptAliveAt(): number {
    return this.ctx.getWebSocketAutoResponseTimestamp(this.socket)?.getTime() ?? 0;
  }

  remember(memory: LinkMemory): void {
    try {
      this.socket.serializeAttachment(memory);
    } catch {
      // closed in the meantime
    }
  }
}
