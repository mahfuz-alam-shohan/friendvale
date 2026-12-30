import { type ChildProcess, spawn } from "node:child_process";
import { mkdtempSync, rmSync } from "node:fs";
import { createServer } from "node:net";
import { tmpdir } from "node:os";
import { join as joinPath } from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { Refusal } from "../src/protocol";
import * as phone from "./phone";
import { type Heard, keyOf, move, readServer } from "./phone";

// The real Worker, run on this computer by wrangler. No Cloudflare account and nothing online.

let port = 0;
let server: ChildProcess;
const storage = mkdtempSync(joinPath(tmpdir(), "friendvale-"));

async function start(): Promise<void> {
  const args = ["wrangler", "dev", "--port", `${port}`, "--ip", "127.0.0.1", "--persist-to", storage, "--log-level", "error", "--var", "SUPPORT_KEY:test-key"];
  server = spawn("npx", args, { stdio: "ignore", detached: true, env: { ...process.env, CI: "1", WRANGLER_SEND_METRICS: "false" } });
  for (let i = 0; i < 300; i++) {
    const ok = await fetch(`http://127.0.0.1:${port}/health`).then((r) => r.ok, () => false);
    if (ok) return;
    await wait(100);
  }
  throw new Error("The server didn't start");
}

async function stop(): Promise<void> {
  const ended = new Promise((done) => server.once("exit", done));
  process.kill(-server.pid!, "SIGKILL"); // no goodbye: like a crash
  await ended;
}

const wait = (ms: number): Promise<void> => new Promise((done) => setTimeout(done, ms));

class RealPhone {
  heard: Heard[] = [];
  closedWith: number | null = null;
  pongs = 0;
  readonly socket: WebSocket;

  constructor(path: string) {
    this.socket = new WebSocket(`ws://127.0.0.1:${port}${path}`);
    this.socket.binaryType = "arraybuffer";
    this.socket.onmessage = (e: MessageEvent): void => {
      if (typeof e.data === "string") this.pongs++;
      else this.heard.push(readServer(new Uint8Array(e.data as ArrayBuffer)));
    };
    this.socket.onclose = (e: CloseEvent): void => void (this.closedWith = e.code);
  }

  async join(seed: number, name: string): Promise<Extract<Heard, { type: "welcome" }>> {
    await until(() => this.socket.readyState === WebSocket.OPEN);
    this.socket.send(phone.hello(keyOf(seed), name));
    return this.next("welcome");
  }

  async next<T extends Heard["type"]>(type: T): Promise<Extract<Heard, { type: T }>> {
    await until(() => this.heard.some((h) => h.type === type));
    const at = this.heard.findIndex((h) => h.type === type);
    return this.heard.splice(at, 1)[0] as Extract<Heard, { type: T }>;
  }
}

async function until(ready: () => boolean): Promise<void> {
  for (let i = 0; i < 1000 && !ready(); i++) await wait(10);
  expect(ready()).toBe(true);
}

beforeAll(async () => {
  port = await new Promise<number>((done) => {
    const probe = createServer().listen(0, "127.0.0.1", () => {
      const { port: free } = probe.address() as { port: number };
      probe.close(() => done(free));
    });
  });
  await start();
}, 40_000);

afterAll(async () => {
  await stop();
  rmSync(storage, { recursive: true, force: true });
});

describe("the real Worker", () => {
  it("answers ordinary requests", async () => {
    const get = (path: string): Promise<number> => fetch(`http://127.0.0.1:${port}${path}`).then((r) => r.status);
    expect(await Promise.all(["/health", "/nope", "/v1/new", "/v1/world/BCD234"].map(get))).toEqual([200, 404, 426, 426]);
  });

  it("makes a world, lets friends in, passes movement on, and answers the time", async () => {
    const a = new RealPhone("/v1/new");
    const { code, seed } = await a.join(1, "Rana");
    const b = new RealPhone(`/v1/world/${code.toLowerCase()}`);
    const c = new RealPhone(`/v1/world/${code}`);
    const [forB, forC] = await Promise.all([b.join(2, "মিতু"), c.join(3, "Noor")]);
    expect(new Set([forB.number, forC.number])).toEqual(new Set([2, 3]));
    expect([forB.seed, forC.seed]).toEqual([seed, seed]);

    b.socket.send(move({ x: 600, z: 700 }));
    expect(await a.next("moves")).toMatchObject({ moves: [{ number: forB.number, move: move({ x: 600, z: 700 }).slice(1) }] });

    b.socket.send(phone.askTime(7));
    const answer = await b.next("time");
    expect(answer.ask).toBe(7);
    expect(Math.abs(answer.time - Date.now())).toBeLessThan(2000);

    b.socket.send("ping");
    await until(() => b.pongs === 1);

    b.socket.send("not a ping");
    expect((await b.next("refused")).reason).toBe(Refusal.BadMessage);
    await until(() => b.closedWith === 4007);
  });

  it("says no to a code without a world", async () => {
    for (const code of ["ZZZZZZ", "AEIOU0", "short"]) {
      const lost = new RealPhone(`/v1/world/${code}`);
      expect((await lost.next("refused")).reason).toBe(Refusal.NoSuchWorld);
      await until(() => lost.closedWith === 4003);
    }
  });

  it("tells an old game that it is too old", async () => {
    const maker = new RealPhone("/v1/new");
    const { code } = await maker.join(1, "Rana");
    const old = new RealPhone(`/v1/world/${code}`);
    await until(() => old.socket.readyState === WebSocket.OPEN);
    old.socket.send(phone.hello(keyOf(2), "Old", 1, 0));
    expect((await old.next("refused")).reason).toBe(Refusal.GameTooOld);
    await until(() => old.closedWith === 4001);
  });

  it("lets support look at a world and delete it, with the key only, and the owner delete it from the game", async () => {
    const ask = (code: string, method: string, key = "test-key"): Promise<Response> =>
      fetch(`http://127.0.0.1:${port}/v1/support/${code}`, { method, headers: { Authorization: `Bearer ${key}` } });
    for (const byOwner of [false, true]) {
      const a = new RealPhone("/v1/new");
      const { code } = await a.join(1, "Rana");
      expect((await ask(code, "DELETE", "wrong")).status).toBe(404);
      expect(await (await ask(code, "GET")).json()).toMatchObject({ locked: false, players: 1 });
      if (byOwner) a.socket.send(phone.deleteWorld);
      else expect((await ask(code, "DELETE")).status).toBe(200);
      expect((await a.next("refused")).reason).toBe(Refusal.NoSuchWorld);
      await until(() => a.closedWith === 4003);
      expect((await ask(code, "GET")).status).toBe(404);
      const late = new RealPhone(`/v1/world/${code}`);
      expect((await late.next("refused")).reason).toBe(Refusal.NoSuchWorld);
    }
  });

  it("keeps connections through a sleep, and worlds and places through a crash", async () => {
    const a = new RealPhone("/v1/new");
    const { code, seed, number } = await a.join(1, "Rana");
    const b = new RealPhone(`/v1/world/${code}`);
    const joined = await b.join(2, "Mitu");
    b.socket.send(move({ x: 640, z: 640 }));
    await a.next("moves");

    await wait(12_000); // the room is put to sleep after 10 quiet seconds
    const c = new RealPhone(`/v1/world/${code}`);
    const late = await c.join(3, "Noor");
    expect(late.others.map((o) => [o.name, o.away, o.move !== null])).toEqual([["Rana", false, false], ["Mitu", false, true]]);
    b.socket.send(move({ x: 650, z: 640 }));
    expect((await a.next("moves")).moves[0]?.move).toEqual(move({ x: 650, z: 640 }).slice(1));

    await stop();
    await start();
    const again = new RealPhone(`/v1/world/${code}`);
    expect(await again.join(1, "Rana")).toMatchObject({ code, seed, number });
    const bAgain = new RealPhone(`/v1/world/${code}`);
    expect((await bAgain.join(2, "Mitu")).number).toBe(joined.number);
  }, 60_000);
});
