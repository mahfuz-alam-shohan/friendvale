import { createHash } from "node:crypto";
import { beforeEach, describe, expect, it } from "vitest";
import { Refusal } from "../src/protocol";
import type { Host, Link, LinkMemory, Saved, SavedCar, SavedPlace, SavedWorld } from "../src/room/ports";
import { Room } from "../src/room/room";
import * as rules from "../src/room/settings";
import * as phone from "./phone";
import { type Heard, keyOf, move, readServer } from "./phone";

/** A pretend machine: time moves only when the test says so, and storage survives a restart. */
class FakeHost implements Host {
  time = 1_800_000_000_000;
  room!: Room;
  world: SavedWorld | null = null;
  places = new Map<number, SavedPlace>();
  removed = new Set<string>();
  cars = new Map<number, SavedCar>();
  carSaves = 0;
  ticking = false;
  alarm: number | null = null;
  ticks = 0;

  now = (): number => this.time;
  random = (bytes: Uint8Array): Uint8Array => crypto.getRandomValues(bytes);
  hash = (key: Uint8Array): string => createHash("sha256").update(key).digest("hex");
  saveWorld = (w: SavedWorld): void => void (this.world = structuredClone(w));
  savePlace = (p: SavedPlace): void => void this.places.set(p.number, structuredClone(p));
  deletePlace = (n: number): void => void this.places.delete(n);
  saveRemoved = (k: string): void => void this.removed.add(k);
  saveCar = (c: SavedCar): void => {
    this.carSaves++;
    this.cars.set(c.car, structuredClone(c));
  };
  deleteAll = (): void => {
    this.cars.clear();
    this.world = null;
    this.places.clear();
    this.removed.clear();
    this.alarm = null;
  };
  startTicking = (): void => void (this.ticking = true);
  stopTicking = (): void => void (this.ticking = false);
  wakeAt = (time: number | null): void => void (this.alarm = time);

  saved = (): Saved => structuredClone({ world: this.world, places: [...this.places.values()], removed: [...this.removed], cars: [...this.cars.values()] });

  /** A full stop: every connection is lost, only storage is left. */
  restart(): Room {
    this.ticking = false;
    return (this.room = new Room(this, this.saved()));
  }

  /** What Cloudflare does with a quiet room: memory is lost, connections stay. */
  sleep(phones: FakePhone[]): void {
    expect(this.ticking).toBe(false);
    this.room = new Room(this, this.saved(), phones.filter((p) => p.closedWith === null).map((p) => [p, p.memory!]));
  }

  pass(ms: number): void {
    const end = this.time + ms;
    while (this.time < end) {
      const step = this.ticking ? rules.TICK_MS : Math.min(end, this.alarm ?? end) - this.time;
      this.time = Math.min(end, this.time + Math.max(1, step));
      if (this.ticking) {
        this.ticks++;
        this.room.tick();
      }
      if (this.alarm !== null && this.alarm <= this.time) {
        this.alarm = null;
        this.room.wake();
      }
    }
  }
}

class FakePhone implements Link {
  heard: Heard[] = [];
  closedWith: number | null = null;
  memory: LinkMemory | null = null;
  /** Whether the phone still sends its keep-alive. */
  alive = true;
  bytes = 0;

  constructor(
    private readonly host: FakeHost,
    readonly key: Uint8Array,
    newCode: string | null = null,
  ) {
    host.room.open(this, newCode);
  }

  send(bytes: Uint8Array): void {
    expect(this.closedWith).toBeNull();
    this.bytes += bytes.length;
    this.heard.push(readServer(bytes));
  }
  close = (code: number): void => void (this.closedWith = code);
  keptAliveAt = (): number => (this.alive ? this.host.time : 0);
  remember = (memory: LinkMemory): void => void (this.memory = structuredClone(memory));

  say(message: Uint8Array | string): this {
    this.host.room.message(this, message);
    return this;
  }
  hello = (name = "Rana", worldData = 1, protocol?: number): this => this.say(phone.hello(this.key, name, worldData, protocol));
  lose = (): void => this.host.room.closed(this);
  all = <T extends Heard["type"]>(type: T): Extract<Heard, { type: T }>[] =>
    this.heard.filter((h): h is Extract<Heard, { type: T }> => h.type === type);
  get welcome(): Extract<Heard, { type: "welcome" }> {
    const w = this.all("welcome").at(-1);
    if (!w) throw new Error(`no welcome, but ${JSON.stringify(this.heard)}`);
    return w;
  }
  get refusal(): number | undefined {
    return this.all("refused").at(-1)?.reason;
  }
}

let host: FakeHost;
let owner: FakePhone;
const CODE = "BCD234";
const join = (seed: number, name = `P${seed}`): FakePhone => new FakePhone(host, keyOf(seed)).hello(name);

beforeEach(() => {
  host = new FakeHost();
  host.restart();
  owner = new FakePhone(host, keyOf(1), CODE).hello("Owner");
});

describe("joining", () => {
  it("makes a world with a code and a seed, and the maker owns it", () => {
    expect(owner.welcome).toMatchObject({ number: 1, code: CODE, locked: false, owner: true, others: [], time: host.time });
    expect(join(3).welcome.owner).toBe(false);
    expect(owner.welcome.seed).toMatch(/^[0-9a-f]{16}$/);
    expect(join(2).welcome.others[0]).toEqual({ number: 1, name: "Owner", away: false, owner: true, move: null });
  });

  it("gives everyone the same seed, and tells those who are here", () => {
    const b = join(2);
    expect(b.welcome.seed).toBe(owner.welcome.seed);
    expect(owner.all("player")).toEqual([{ type: "player", player: { number: 2, name: "P2", away: false, owner: false, move: null } }]);
  });

  it("a late friend gets the last place of everyone, at once", () => {
    const b = join(2);
    const at = move({ x: 500, z: 700, speed: 0 });
    b.say(at);
    host.pass(60_000);
    expect(join(3).welcome.others.find((o) => o.number === 2)?.move).toEqual(at.slice(1));
  });

  it("two at the same moment get different numbers and see each other", () => {
    const b = new FakePhone(host, keyOf(2));
    const c = new FakePhone(host, keyOf(3));
    b.hello("B");
    c.hello("C");
    expect([b.welcome.number, c.welcome.number]).toEqual([2, 3]);
    expect(c.welcome.others.map((o) => o.name)).toEqual(["Owner", "B"]);
    expect(b.all("player").map((m) => m.player.name)).toEqual(["C"]);
  });

  it("says no to a code that has no world, and saves nothing", () => {
    host = new FakeHost();
    host.restart();
    const lost = new FakePhone(host, keyOf(5));
    expect([lost.refusal, lost.closedWith]).toEqual([Refusal.NoSuchWorld, 4003]);
    expect([host.world, host.places.size, host.alarm]).toEqual([null, 0, null]);
  });

  it("stops at the most players, but always lets the owner in", () => {
    owner.say(phone.leave);
    for (let i = 0; i < rules.MOST_PLAYERS; i++) join(i + 2);
    expect(host.places.size).toBe(rules.MOST_PLAYERS);
    expect(join(250).refusal).toBe(Refusal.Full);
    expect(join(1).welcome.others.length).toBe(rules.MOST_PLAYERS);
  });
});

describe("versions", () => {
  it("tells an old or a new game which one it is", () => {
    const old = new FakePhone(host, keyOf(2)).hello("Old", 1, 0);
    expect(old.all("refused")).toEqual([{ type: "refused", reason: Refusal.GameTooOld, protocol: 1, worldData: 1 }]);
    expect(old.closedWith).toBe(4001);
    expect(new FakePhone(host, keyOf(2)).hello("New", 1, 2).refusal).toBe(Refusal.GameTooNew);
  });

  it("only games with the same world data share a room", () => {
    expect(new FakePhone(host, keyOf(2)).hello("New", 2).all("refused")[0]).toMatchObject({ reason: Refusal.GameTooNew, worldData: 1 });
    owner.lose();
    expect(new FakePhone(host, keyOf(2)).hello("New", 2).welcome.number).toBe(2); // nobody here: the world moves on
    expect(new FakePhone(host, keyOf(1)).hello("Owner", 1).refusal).toBe(Refusal.GameTooOld);
    expect(new FakePhone(host, keyOf(1)).hello("Owner", 2).welcome.number).toBe(1);
  });
});

describe("leaving and coming back", () => {
  it("a player who leaves is gone at once, and the world goes on without its owner", () => {
    const b = join(2);
    const c = join(3);
    owner.say(phone.leave);
    expect(owner.closedWith).toBe(1000);
    expect(b.all("gone")).toEqual([{ type: "gone", number: 1, removed: false }]);
    b.say(move({ x: 5 }));
    expect(c.all("moves")).toHaveLength(1);
  });

  it("a dropped player keeps the place for two minutes", () => {
    const b = join(2);
    b.say(move({ x: 640, z: 640 }));
    host.pass(1000);
    b.lose();
    expect(owner.all("player").at(-1)?.player).toMatchObject({ number: 2, away: true });
    host.pass(rules.KEEP_PLACE_MS - 1000);
    const again = join(2, "B again");
    expect(again.welcome.number).toBe(2);
    expect(owner.all("player").at(-1)?.player).toMatchObject({ number: 2, away: false, name: "B again" });
    expect(owner.all("gone")).toEqual([]);
  });

  it("and loses it after that", () => {
    join(2).lose();
    host.pass(rules.KEEP_PLACE_MS + 1);
    expect(owner.all("gone")).toEqual([{ type: "gone", number: 2, removed: false }]);
    expect(host.places.size).toBe(1);
    expect(join(2).welcome.number).toBe(3);
  });

  it("notices a phone that went silent without closing", () => {
    const b = join(2);
    b.alive = false;
    host.pass(rules.SILENT_MS + 1);
    expect(b.closedWith).toBe(4010);
    expect(owner.closedWith).toBeNull();
    expect(owner.all("player").at(-1)?.player).toMatchObject({ number: 2, away: true });
  });

  it("the keep-alive counts as a sign of life", () => {
    const b = join(2);
    host.pass(3600_000);
    expect([owner.closedWith, b.closedWith]).toEqual([null, null]);
  });

  it("the same player from a new connection replaces the old one", () => {
    const b = join(2);
    const b2 = join(2);
    expect([b.refusal, b.closedWith]).toEqual([Refusal.Replaced, 4009]);
    expect(b2.welcome.number).toBe(2);
    b.lose(); // the old connection's end arrives late
    expect(owner.all("player").at(-1)?.player.away).toBe(false);
  });

  it("a connection that never says Hello is closed", () => {
    const quiet = new FakePhone(host, keyOf(9));
    host.pass(rules.HELLO_MS + 1);
    expect(quiet.closedWith).toBe(4010);
  });
});

describe("after a full stop of the server", () => {
  it("everyone comes back to the same place, world and seed", () => {
    const b = join(2);
    const { seed } = owner.welcome;
    host.restart();
    host.pass(30_000);
    const b2 = join(2);
    expect(b2.welcome).toMatchObject({ number: b.welcome.number, seed, code: CODE });
    expect(b2.welcome.others).toMatchObject([{ number: 1, away: true, owner: true }]);
    host.pass(rules.KEEP_PLACE_MS);
    expect(b2.all("gone")).toEqual([{ type: "gone", number: 1, removed: false }]);
  });

  it("keeps the lock and the list of removed players", () => {
    join(2);
    owner.say(phone.remove(2)).say(phone.lock(true));
    host.restart();
    expect(join(2).refusal).toBe(Refusal.Removed);
    expect(join(3).refusal).toBe(Refusal.Locked);
    expect(join(1).welcome.locked).toBe(true);
  });
});

describe("the owner", () => {
  it("can lock the world: nobody new, but a dropped friend comes back", () => {
    const b = join(2);
    owner.say(phone.lock(true));
    expect(b.all("world")).toEqual([{ type: "world", locked: true }]);
    expect(join(3).refusal).toBe(Refusal.Locked);
    b.lose();
    expect(join(2).welcome.locked).toBe(true);
    owner.say(phone.lock(false));
    expect(join(3).welcome.number).toBe(3);
  });

  it("can remove someone, who can't come back", () => {
    const b = join(2);
    const c = join(3);
    owner.say(phone.remove(2));
    expect([b.refusal, b.closedWith]).toEqual([Refusal.Removed, 4006]);
    expect(c.all("gone")).toEqual([{ type: "gone", number: 2, removed: true }]);
    expect(join(2).refusal).toBe(Refusal.Removed);
  });

  it("is the only one who can", () => {
    const b = join(2);
    const c = join(3);
    b.say(phone.lock(true)).say(phone.remove(3)).say(phone.remove(1));
    expect(join(4).welcome.locked).toBe(false);
    expect([owner.closedWith, c.closedWith]).toEqual([null, null]);
    owner.say(phone.remove(1)).say(phone.remove(99));
    expect(owner.closedWith).toBeNull();
  });
});

describe("deleting a world", () => {
  it("only the owner can, and nothing is left of it", () => {
    const friend = join(2);
    const third = join(3);
    owner.say(phone.remove(third.welcome.number));
    friend.say(phone.deleteWorld);
    expect(host.world).not.toBeNull();
    owner.say(move({ x: 5 }));
    friend.say(move({ x: 6 }));
    owner.say(phone.deleteWorld);
    expect([owner.refusal, friend.refusal]).toEqual([Refusal.NoSuchWorld, Refusal.NoSuchWorld]);
    expect([owner.closedWith, friend.closedWith]).toEqual([4003, 4003]);
    owner.lose();
    friend.lose();
    host.pass(10 * 60_000);
    expect([host.world, host.places.size, host.removed.size, host.alarm, host.ticking]).toEqual([null, 0, 0, null, false]);
    expect([host.room.taken, host.room.about()]).toEqual([false, null]);
    expect(join(2).refusal).toBe(Refusal.NoSuchWorld);
    host.restart();
    expect(join(1).refusal).toBe(Refusal.NoSuchWorld);
  });
});

describe("marks", () => {
  it("are the same for a player in every world, different for others, and don't give the key's hash away", () => {
    const friend = join(2);
    const number = friend.welcome.number;
    const mark = owner.all("marks").at(-1)!.marks;
    expect(mark).toHaveLength(1);
    expect(mark[0]!.number).toBe(number);
    expect(friend.all("marks")[0]!.marks.map((m) => m.number)).toEqual([owner.welcome.number]);
    expect(friend.all("marks")[0]!.marks[0]!.mark).not.toBe(mark[0]!.mark);
    expect(host.hash(keyOf(2))).not.toContain(mark[0]!.mark);

    const other = new FakeHost();
    other.room = new Room(other, other.saved());
    const maker = new FakePhone(other, keyOf(9), "WXZ789").hello();
    new FakePhone(other, keyOf(2)).hello("Another name");
    expect(maker.all("marks").at(-1)!.marks[0]!.mark).toBe(mark[0]!.mark);
  });
});

describe("movement", () => {
  it("goes out at once, then ten times a second in one message", () => {
    const b = join(2);
    const c = join(3);
    b.say(move({ x: 1 }));
    expect(owner.all("moves")).toHaveLength(1);
    host.pass(50);
    b.say(move({ x: 2 }));
    c.say(move({ x: 3 }));
    c.say(move({ x: 4 }));
    expect(owner.all("moves")).toHaveLength(1);
    host.pass(50);
    expect(owner.all("moves").at(-1)?.moves).toEqual([
      { number: 2, move: move({ x: 2 }).slice(1) },
      { number: 3, move: move({ x: 4 }).slice(1) },
    ]);
  });

  it("never sends a phone its own movement", () => {
    const b = join(2);
    b.say(move({ x: 1 }));
    host.pass(1000);
    expect(b.all("moves")).toEqual([]);
  });

  it("the room rests when nobody moves, and when a player is alone", () => {
    owner.say(move({ x: 1 }));
    expect([host.ticking, host.alarm]).toEqual([false, null]);
    const b = join(2);
    b.say(move({ x: 1 }));
    expect(host.ticking).toBe(true);
    host.pass(1000);
    expect(host.ticking).toBe(false);
    expect(host.ticks).toBeLessThan(6);
  });

  it("goes on as if nothing happened after a sleep", () => {
    const b = join(2);
    b.say(move({ x: 700, speed: 0 }));
    host.pass(1000);
    host.sleep([owner, b]);
    const before = owner.heard.length;
    host.pass(2000);
    expect(owner.heard.length).toBe(before);
    expect(join(3).welcome.others.map((o) => [o.number, o.away, o.move !== null])).toEqual([
      [1, false, false],
      [2, false, true],
    ]);
    b.say(move({ x: 701 }));
    expect(owner.all("moves").at(-1)?.moves[0]?.number).toBe(2);
    b.lose();
    expect(owner.all("player").at(-1)?.player).toMatchObject({ number: 2, away: true });
  });

  it("a silent phone is still found if the room keeps going to sleep", () => {
    const b = join(2);
    const phones = [owner, b];
    owner.alive = b.alive = false; // no keep-alive: only the owner asks for the time
    for (let i = 0; i < 5; i++) {
      host.pass(25_000);
      owner.say(phone.askTime(i));
      host.sleep(phones);
    }
    expect([owner.closedWith, b.closedWith]).toEqual([null, 4010]);
  });

  it("sends the 12 nearest quickly and the rest once a second, and all of them stop at the right place", () => {
    const others = Array.from({ length: 30 }, (_, i) => join(i + 2));
    owner.say(move({ x: 0 }));
    others.forEach((o, i) => o.say(move({ x: (i + 1) * 10 })));
    host.pass(3000);
    const seen = new Map<number, number>();
    owner.heard = [];
    for (let t = 0; t < 50; t++) {
      others.forEach((o, i) => o.say(move({ x: (i + 1) * 10, z: t })));
      host.pass(100);
    }
    for (const m of owner.all("moves")) for (const { number } of m.moves) seen.set(number, (seen.get(number) ?? 0) + 1);
    for (let i = 0; i < 30; i++) {
      const times = seen.get(i + 2) ?? 0;
      if (i < 12) expect(times).toBeGreaterThan(45);
      else expect(times).toBeLessThanOrEqual(6);
    }
    host.pass(2000);
    const last = new Map<number, Uint8Array>();
    for (const m of owner.all("moves")) for (const one of m.moves) last.set(one.number, one.move);
    others.forEach((_, i) => expect(last.get(i + 2)).toEqual(move({ x: (i + 1) * 10, z: 49 }).slice(1)));
    expect(host.ticking).toBe(false);
  });

  it("a new player with a used number starts clean", () => {
    host.world!.lastNumber = 0;
    const b = join(2);
    b.say(move({ x: 1 })).say(phone.leave);
    host.pass(1000);
    for (let i = 0; i < rules.LAST_NUMBER - 1; i++) {
      const p = join(2);
      if (p.welcome.number === 2) {
        p.say(move({ x: 9 }));
        break;
      }
      p.say(phone.leave);
    }
    host.pass(1000);
    expect(owner.all("moves").at(-1)?.moves).toEqual([{ number: 2, move: move({ x: 9 }).slice(1) }]);
  });
});

describe("cars", () => {
  const seats = (p: FakePhone): Record<number, number[]> => Object.assign({}, ...p.all("seats").map((s) => s.cars));
  const cars = (p: FakePhone): Record<number, number[]> => Object.assign({}, ...p.all("cars").map((s) => s.cars));

  it("one seat takes one player, the first who asks", () => {
    const b = join(2);
    const c = join(3);
    b.say(phone.sit(5, 0));
    c.say(phone.sit(5, 0));
    expect(seats(c)).toEqual({ 5: [2, 0, 0, 0] });
    c.say(phone.sit(5, 1));
    for (const p of [owner, b, c]) expect(seats(p)).toEqual({ 5: [2, 3, 0, 0] });
  });

  it("somebody who gets into another car isn't in the old one", () => {
    const b = join(2);
    b.say(phone.sit(5, 0)).say(phone.sit(6, 1));
    expect(seats(owner)).toEqual({ 5: [0, 0, 0, 0], 6: [0, 2, 0, 0] });
    b.say(phone.sit(0, 255));
    expect(seats(owner)[6]).toEqual([0, 0, 0, 0]);
  });

  it("the seat of somebody who left is free, and one whose connection dropped can be taken", () => {
    const b = join(2);
    b.say(phone.sit(5, 0)).say(phone.leave);
    expect(seats(owner)).toEqual({ 5: [0, 0, 0, 0] });
    const c = join(3);
    c.say(phone.sit(5, 0));
    host.room.closed(c);
    expect(seats(owner)).toEqual({ 5: [3, 0, 0, 0] });
    owner.say(phone.sit(5, 0));
    expect(seats(owner)).toEqual({ 5: [1, 0, 0, 0] });
  });

  it("only the driver says how a car is, and whoever comes later hears it", () => {
    const b = join(2);
    b.say(phone.sit(5, 0)).say(phone.carState(5, 1, 2, 3));
    owner.say(phone.carState(5, 9, 9));
    owner.say(phone.carState(7, 8));
    expect(cars(owner)).toEqual({ 5: [1, 2, 3] });
    expect(cars(b)).toEqual({ 7: [8] });
    const c = join(3);
    expect([cars(c), seats(c)]).toEqual([{ 5: [1, 2, 3], 7: [8] }, { 5: [2, 0, 0, 0] }]);
  });

  it("stay as they are through a sleep and a full stop, and driving writes nothing", () => {
    const b = join(2);
    b.say(phone.sit(5, 0));
    const before = host.carSaves;
    for (let i = 0; i < 50; i++) {
      b.say(move({ x: i })).say(phone.carState(5, i + 1));
      host.pass(200);
    }
    expect(host.carSaves).toBe(before);
    host.pass(2000);
    expect(host.carSaves).toBe(before + 1);
    host.sleep([owner, b]);
    expect([cars(join(3)), seats(join(3))]).toEqual([{ 5: [50] }, { 5: [2, 0, 0, 0] }]);
    host.restart();
    expect(cars(join(4))).toEqual({ 5: [50] });
  });

  it("go with the world", () => {
    owner.say(phone.sit(5, 0)).say(phone.carState(5, 1)).say(phone.deleteWorld);
    expect(host.cars.size).toBe(0);
  });

  it("that no town has are ignored", () => {
    owner.say(phone.sit(200, 0)).say(phone.carState(200, 1));
    expect([host.cars.size, owner.closedWith]).toEqual([0, null]);
  });
});

describe("phones that can't be trusted", () => {
  it("are disconnected for a message that isn't one, and only they are", () => {
    for (const bad of [Uint8Array.of(99), new Uint8Array(0), new Uint8Array(5000), move({}).slice(0, 6), phone.sit(5, 4), phone.sit(0, 0), phone.carState(5), new Uint8Array(103).fill(9), "text", phone.hello(keyOf(2), "Twice")]) {
      const b = join(2);
      b.say(bad);
      expect([b.refusal, b.closedWith]).toEqual([Refusal.BadMessage, 4007]);
    }
    expect(owner.closedWith).toBeNull();
    expect(owner.all("moves")).toEqual([]);
  });

  it("must say Hello first", () => {
    const b = new FakePhone(host, keyOf(2)).say(move({}));
    expect(b.refusal).toBe(Refusal.BadMessage);
  });

  it("may send a stall's worth at once, but not go on and on", () => {
    const b = join(2);
    for (let i = 0; i < 150; i++) b.say(move({ x: i }));
    expect(b.closedWith).toBeNull();
    for (let i = 0; i < 60; i++) {
      host.pass(100);
      b.say(move({ x: i }));
    }
    expect(b.closedWith).toBeNull();
    for (let i = 0; i < 300; i++) b.say(move({ x: i }));
    expect([b.refusal, b.closedWith]).toEqual([Refusal.TooFast, 4008]);
    expect(join(2).welcome.number).toBe(2);
  });
});
