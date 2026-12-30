import * as out from "../protocol";
import { closeCode, NO_SEAT, readPhoneMessage, Refusal, SEATS, type PlayerInfo } from "../protocol";
import type { Host, Link, LinkMemory, Saved, SavedCar, SavedPlace, SavedWorld } from "./ports";
import * as rules from "./settings";

/** One phone's connection, as the room sees it. */
interface Visitor {
  link: Link;
  place: Place | null;
  newCode: string | null;
  heardAt: number;
  allowance: number;
  allowanceAt: number;
}

interface Place extends SavedPlace {
  visitor: Visitor | null;
  /** Goes up by one with each movement. 0 = none yet. */
  version: number;
  /** For each player number, the version of its movement this phone already has. */
  sent: Uint32Array;
  farSentAt: number;
}
interface Car extends SavedCar {
  /** Changed since it was saved. */
  unsaved: boolean;
}
type MovedPlace = Place & { move: Uint8Array };

/**
 * One world's room: who is here, and passing movement on. It has no Cloudflare code, so it can move
 * to another machine. Everything runs one after the other; nothing here waits.
 */
export class Room {
  private world: SavedWorld | null;
  private readonly places = new Map<number, Place>();
  private readonly removed: Set<string>;
  private readonly cars = new Map<number, Car>();
  private readonly visitors = new Map<Link, Visitor>();
  private ticking = false;
  private quietTicks = 0;

  /**
   * @param links the connections that stayed open while the room slept, with what they remembered.
   * After a full stop there are none, and everyone who was here counts as dropped.
   */
  constructor(
    private readonly host: Host,
    saved: Saved,
    links: Iterable<[Link, LinkMemory]> = [],
  ) {
    this.world = saved.world;
    this.removed = new Set(saved.removed);
    for (const car of saved.cars) this.cars.set(car.car, { ...car, unsaved: false });
    for (const place of saved.places) {
      this.places.set(place.number, { ...place, visitor: null, version: place.move ? 1 : 0, sent: new Uint32Array(256), farSentAt: 0 });
    }
    for (const [link, memory] of links) this.remind(link, memory);

    const now = host.now();
    for (const place of this.places.values()) {
      if (place.visitor === null && place.awaySince === null) this.markAway(place, now);
    }
    this.planWake();
  }

  private remind(link: Link, memory: LinkMemory): void {
    const visitor = this.visitor(link, memory.newCode, memory.heardAt);
    if (memory.number === 0) return;
    const place = this.places.get(memory.number);
    if (!place) {
      this.drop(visitor, closeCode(Refusal.TryLater));
      return;
    }
    visitor.place = place;
    place.visitor = visitor;
    place.awaySince = null;
    place.move = memory.move;
    place.version = memory.move ? 1 : 0;
    // The room sleeps only when every phone has every movement.
    place.sent.fill(1);
  }

  private visitor(link: Link, newCode: string | null, heardAt: number): Visitor {
    const visitor = {
      link,
      place: null,
      newCode,
      heardAt,
      allowance: rules.MESSAGES_AT_ONCE,
      allowanceAt: this.host.now(),
    };
    this.visitors.set(link, visitor);
    return visitor;
  }

  /** Whether this room already belongs to a world, or someone is making one in it right now. */
  get taken(): boolean {
    return this.world !== null || this.visitors.size > 0;
  }

  /** A phone connected. It must say Hello next. newCode is set when it came to make this world. */
  open(link: Link, newCode: string | null): void {
    const visitor = this.visitor(link, newCode, this.host.now());
    if (!this.world && newCode === null) {
      this.refuse(visitor, Refusal.NoSuchWorld); // said at once, so wrong codes save nothing
      return;
    }
    this.remember(visitor);
    this.planWake();
  }

  /** A phone sent something. Text is never right here: "ping" is answered before it gets this far. */
  message(link: Link, data: Uint8Array | string): void {
    const visitor = this.visitors.get(link);
    if (!visitor) return;
    const now = this.host.now();
    visitor.heardAt = now;

    visitor.allowance = Math.min(
      rules.MESSAGES_AT_ONCE,
      visitor.allowance + ((now - visitor.allowanceAt) * rules.MESSAGES_PER_SECOND) / 1000,
    );
    visitor.allowanceAt = now;
    if (visitor.allowance < 1) {
      this.refuse(visitor, Refusal.TooFast);
      return;
    }
    visitor.allowance--;

    const message = typeof data === "string" ? null : readPhoneMessage(data);
    if (!message || (message.type === "hello") !== (visitor.place === null)) {
      this.refuse(visitor, Refusal.BadMessage);
      return;
    }

    const place = visitor.place;
    if (message.type === "hello") this.hello(visitor, message);
    else if (place) {
      if (message.type === "move") {
        this.move(place, message.move);
        return; // remembered once movement is quiet, not each time
      }
      if (message.type === "askTime") link.send(out.time(message.ask, now));
      if (message.type === "leave") this.leave(place);
      if (message.type === "lock") this.lock(place, message.locked);
      if (message.type === "remove") this.remove(place, message.number);
      if (message.type === "sit") this.sit(place, message.car, message.seat);
      if (message.type === "car") this.carState(place, message.car, message.state);
      if (message.type === "delete" && place.keyHash === this.world?.ownerKeyHash) this.deleteWorld();
    }
    if (this.visitors.has(link)) this.remember(visitor);
  }

  /** The connection is gone: closed, broken or lost. */
  closed(link: Link): void {
    const visitor = this.visitors.get(link);
    if (!visitor) return;
    this.visitors.delete(link);
    if (visitor.place) this.dropped(visitor.place);
    this.planWake();
  }

  private hello(visitor: Visitor, hello: { protocol: number; worldData: number; key: Uint8Array; name: string }): void {
    if (hello.protocol !== out.PROTOCOL) {
      this.refuse(visitor, hello.protocol < out.PROTOCOL ? Refusal.GameTooOld : Refusal.GameTooNew);
      return;
    }
    const now = this.host.now();
    const keyHash = this.host.hash(hello.key);
    if (!this.world && visitor.newCode !== null) {
      this.world = {
        code: visitor.newCode,
        seed: this.host.random(new Uint8Array(8)),
        ownerKeyHash: keyHash,
        locked: false,
        worldData: hello.worldData,
        createdAt: now,
        lastNumber: 0,
      };
    }
    const world = this.world;
    if (!world) return this.refuse(visitor, Refusal.NoSuchWorld);
    if (this.removed.has(keyHash)) return this.refuse(visitor, Refusal.Removed);

    // Only games with the same world data share a room. An empty world moves on to a newer version, never back.
    let place = [...this.places.values()].find((p) => p.keyHash === keyHash);
    const othersHere = [...this.places.values()].some((p) => p.visitor && p !== place);
    if (hello.worldData < world.worldData) return this.refuse(visitor, Refusal.GameTooOld);
    if (hello.worldData > world.worldData && othersHere) return this.refuse(visitor, Refusal.GameTooNew);

    const owner = keyHash === world.ownerKeyHash;
    if (!place) {
      if (world.locked && !owner) return this.refuse(visitor, Refusal.Locked);
      if (this.places.size >= rules.MOST_PLAYERS && !owner) return this.refuse(visitor, Refusal.Full);
      const number = this.freeNumber(world.lastNumber);
      if (number === 0) return this.refuse(visitor, Refusal.Full);
      world.lastNumber = number;
      place = {
        number,
        keyHash,
        name: hello.name,
        awaySince: null,
        move: null,
        visitor: null,
        version: 0,
        sent: new Uint32Array(256),
        farSentAt: 0,
      };
      this.places.set(number, place);
      for (const other of this.places.values()) other.sent[number] = 0; // the number may have been someone else's
    } else if (place.visitor) {
      // The same player on a new connection: the old one is dead, or on another phone.
      const old = place.visitor;
      old.place = null;
      old.link.send(out.refused(Refusal.Replaced, world.worldData));
      this.drop(old, closeCode(Refusal.Replaced));
    }

    world.worldData = hello.worldData;
    place.visitor = visitor;
    place.name = hello.name;
    place.awaySince = null;
    visitor.place = place;
    visitor.newCode = null;
    this.host.saveWorld(world);
    this.host.savePlace(this.savable(place));

    const others = [...this.places.values()].filter((p) => p !== place);
    place.sent.fill(0);
    for (const other of others) place.sent[other.number] = other.version;
    visitor.link.send(
      out.welcome({
        number: place.number,
        time: this.host.now(),
        seed: world.seed,
        locked: world.locked,
        owner,
        code: world.code,
        others: others.map((p) => this.info(p)),
      }),
    );
    if (others.length > 0) visitor.link.send(out.marks(others.map((p) => this.marked(p))));
    const cars = [...this.cars.values()];
    const taken = cars.filter((c) => c.seats.some((n) => n !== 0));
    const known = cars.filter((c): c is Car & { state: Uint8Array } => c.state !== null);
    if (known.length > 0) visitor.link.send(out.cars(known));
    visitor.link.send(out.seats(taken)); // also when nobody sits anywhere: with this the phone knows all about the cars
    this.tellOthers(place, out.player(this.info(place)));
    this.tellOthers(place, out.marks([this.marked(place)]));
    for (const other of others) other.sent[place.number] = place.version;
    this.planWake();
  }

  private freeNumber(last: number): number {
    // Go round, so a number is used again as late as possible.
    for (let i = 1; i <= rules.LAST_NUMBER; i++) {
      const number = ((last + i - 1) % rules.LAST_NUMBER) + 1;
      if (!this.places.has(number)) return number;
    }
    return 0;
  }

  private leave(place: Place): void {
    const visitor = place.visitor;
    this.giveUp(place, false);
    if (visitor) this.drop(visitor, 1000);
    this.planWake();
  }

  private lock(by: Place, locked: boolean): void {
    const world = this.world;
    if (!world || by.keyHash !== world.ownerKeyHash || world.locked === locked) return;
    world.locked = locked;
    this.host.saveWorld(world);
    for (const place of this.places.values()) place.visitor?.link.send(out.world(locked));
  }

  private remove(by: Place, number: number): void {
    const world = this.world;
    const place = this.places.get(number);
    if (!world || by.keyHash !== world.ownerKeyHash || !place || place === by) return;
    this.removed.add(place.keyHash);
    this.host.saveRemoved(place.keyHash);
    const visitor = place.visitor;
    this.giveUp(place, true);
    if (visitor) this.refuse(visitor, Refusal.Removed);
    this.planWake();
  }

  /** What support may see of a world, to be sure it is the right one before it is deleted. */
  about(): { createdAt: number; locked: boolean; players: number } | null {
    return this.world && { createdAt: this.world.createdAt, locked: this.world.locked, players: this.places.size };
  }

  /** The world and everything saved about it goes for good. Whoever is here hears that it doesn't exist. */
  deleteWorld(): void {
    this.world = null;
    this.cars.clear();
    this.places.clear(); // first, so that nobody's place is saved again on the way out
    this.removed.clear();
    for (const visitor of [...this.visitors.values()]) {
      visitor.place = null;
      visitor.newCode = null;
      this.refuse(visitor, Refusal.NoSuchWorld);
    }
    this.ticking = false;
    this.host.stopTicking();
    this.host.deleteAll();
  }

  /** Takes the place away for good and tells the others. The connection is not touched. */
  private giveUp(place: Place, removed: boolean): void {
    if (place.visitor) place.visitor.place = null;
    place.visitor = null;
    this.getUp(place);
    this.places.delete(place.number);
    this.host.deletePlace(place.number);
    this.tellOthers(place, out.gone(place.number, removed));
  }

  /**
   * Somebody sits down in a car, on another seat of it, or gets out. First come, first served; the seat of a player
   * whose connection dropped may be taken. Whoever asked always hears how it stands now.
   */
  private sit(place: Place, number: number, seat: number): void {
    if (seat === NO_SEAT) return this.getUp(place);
    const car = this.car(number);
    if (!car) return;
    const there = this.places.get(car.seats[seat] ?? 0);
    if (there === place || (there && there.visitor)) {
      place.visitor?.link.send(out.seats([car]));
      return;
    }
    const before = this.carOf(place);
    if (before) before.seats[before.seats.indexOf(place.number)] = 0;
    car.seats[seat] = place.number;
    if (before && before !== car) this.seatsChanged(before);
    this.seatsChanged(car);
  }

  private getUp(place: Place): void {
    const car = this.carOf(place);
    if (!car) return;
    car.seats[car.seats.indexOf(place.number)] = 0;
    this.seatsChanged(car);
  }

  private seatsChanged(car: Car): void {
    this.save(car);
    const bytes = out.seats([car]);
    for (const place of this.places.values()) place.visitor?.link.send(bytes);
  }

  private carOf(place: Place): Car | undefined {
    for (const car of this.cars.values()) if (car.seats.includes(place.number)) return car;
    return undefined;
  }

  private car(number: number): Car | undefined {
    let car = this.cars.get(number);
    if (!car && number <= rules.MOST_CARS) {
      car = { car: number, seats: new Array<number>(SEATS).fill(0), state: null, unsaved: false };
      this.cars.set(number, car);
    }
    return car;
  }

  /** Only the driver says how a car is; while nobody drives it, anyone who bumped into it may. */
  private carState(place: Place, number: number, state: Uint8Array): void {
    const car = this.car(number);
    if (!car) return;
    const driver = this.places.get(car.seats[0] ?? 0);
    if (driver && driver !== place && driver.visitor) return;
    car.state = state;
    if (this.ticking) car.unsaved = true; // saved once, when the town is quiet
    else this.save(car);
    this.tellOthers(place, out.cars([{ car: number, state }]));
  }

  private save(car: Car): void {
    car.unsaved = false;
    this.host.saveCar({ car: car.car, seats: car.seats, state: car.state });
  }

  private dropped(place: Place): void {
    place.visitor = null;
    this.markAway(place, this.host.now());
    this.tellOthers(place, out.player(this.info(place)));
  }

  private markAway(place: Place, now: number): void {
    place.awaySince = now;
    this.host.savePlace(this.savable(place));
  }

  private move(place: Place, move: Uint8Array): void {
    place.move = move;
    place.version++;
    this.quietTicks = 0;
    if (this.ticking || !this.someoneElseHere(place)) return;
    this.ticking = true;
    this.host.startTicking();
    this.tick(); // the first movement after a quiet time doesn't wait
  }

  private someoneElseHere(place: Place): boolean {
    for (const other of this.places.values()) if (other !== place && other.visitor) return true;
    return false;
  }

  /** Sends each phone the movement it doesn't have yet, all in one message. */
  tick(): void {
    const now = this.host.now();
    let quiet = true;
    for (const to of this.places.values()) {
      if (!to.visitor) continue;
      const fresh = this.freshFor(to);
      if (fresh.length === 0) continue;
      quiet = false;

      let list = fresh;
      if (this.places.size - 1 > rules.NEAREST) {
        if (now - to.farSentAt >= rules.FAR_EVERY_MS) to.farSentAt = now;
        else {
          const near = this.nearest(to);
          list = fresh.filter((p) => near.has(p));
          if (list.length === 0) continue;
        }
      }
      for (const p of list) to.sent[p.number] = p.version;
      to.visitor.link.send(out.moves(list));
    }

    this.quietTicks = quiet ? this.quietTicks + 1 : 0;
    if (this.ticking && this.quietTicks >= 3) {
      // Everyone stands still and every phone knows it. Let the room sleep.
      this.ticking = false;
      this.host.stopTicking();
      for (const visitor of this.visitors.values()) this.remember(visitor);
      for (const car of this.cars.values()) if (car.unsaved) this.save(car);
    }
  }

  private freshFor(to: Place): MovedPlace[] {
    const isFresh = (p: Place): p is MovedPlace => p !== to && p.move !== null && to.sent[p.number] !== p.version;
    return [...this.places.values()].filter(isFresh);
  }

  private nearest(to: Place): Set<Place> {
    const here = to.move ? out.placeOf(to.move) : null;
    const byDistance: { place: Place; distance: number }[] = [];
    for (const place of this.places.values()) {
      if (place === to || !place.move || !place.visitor) continue;
      const there = out.placeOf(place.move);
      const distance = here ? (there.x - here.x) ** 2 + (there.z - here.z) ** 2 : 0;
      byDistance.push({ place, distance });
    }
    byDistance.sort((a, b) => a.distance - b.distance);
    return new Set(byDistance.slice(0, rules.NEAREST).map((d) => d.place));
  }

  /** Time to look for connections that went silent and places kept long enough. */
  wake(): void {
    const now = this.host.now();
    for (const visitor of [...this.visitors.values()]) {
      if (now < this.silentAt(visitor)) continue;
      const place = visitor.place;
      visitor.place = null;
      this.drop(visitor, closeCode(Refusal.TryLater));
      if (place) this.dropped(place);
    }
    for (const place of [...this.places.values()]) {
      if (place.awaySince !== null && now >= place.awaySince + rules.KEEP_PLACE_MS) this.giveUp(place, false);
    }
    this.planWake();
  }

  private silentAt(visitor: Visitor): number {
    if (!visitor.place) return visitor.heardAt + rules.HELLO_MS;
    return Math.max(visitor.heardAt, visitor.link.keptAliveAt()) + rules.SILENT_MS;
  }

  /** The room asks to be woken only when there may be something to do. A player alone needs nothing. */
  private planWake(): void {
    let next = Infinity;
    const here = [...this.places.values()].filter((p) => p.visitor).length;
    for (const visitor of this.visitors.values()) {
      if (!visitor.place || here > 1) next = Math.min(next, this.silentAt(visitor));
    }
    for (const place of this.places.values()) {
      if (place.awaySince !== null) next = Math.min(next, place.awaySince + rules.KEEP_PLACE_MS);
    }
    this.host.wakeAt(next === Infinity ? null : next);
  }

  private refuse(visitor: Visitor, reason: Refusal): void {
    visitor.link.send(out.refused(reason, this.world?.worldData ?? 0));
    const place = visitor.place;
    visitor.place = null;
    this.drop(visitor, closeCode(reason));
    if (place) this.dropped(place);
    this.planWake();
  }

  private drop(visitor: Visitor, code: number): void {
    this.visitors.delete(visitor.link);
    visitor.link.close(code);
  }

  private remember(visitor: Visitor): void {
    visitor.link.remember({
      number: visitor.place?.number ?? 0,
      heardAt: visitor.heardAt,
      move: visitor.place?.move ?? null,
      newCode: visitor.newCode,
    });
  }

  private tellOthers(about: Place, bytes: Uint8Array): void {
    for (const place of this.places.values()) if (place !== about) place.visitor?.link.send(bytes);
  }

  private info(p: Place): PlayerInfo {
    return {
      number: p.number,
      name: p.name,
      away: p.visitor === null,
      owner: p.keyHash === this.world?.ownerKeyHash,
      move: p.move,
    };
  }

  /** The same for a player in every world, and nothing can be worked out from it. Never the key's own hash. */
  private marked(p: Place): { number: number; mark: Uint8Array } {
    const hash = this.host.hash(new TextEncoder().encode(`mark:${p.keyHash}`));
    const mark = Uint8Array.from({ length: out.MARK_BYTES }, (_, i) => parseInt(hash.slice(i * 2, i * 2 + 2), 16));
    return { number: p.number, mark };
  }

  private savable(p: Place): SavedPlace {
    return { number: p.number, keyHash: p.keyHash, name: p.name, awaySince: p.awaySince, move: p.awaySince === null ? null : p.move };
  }
}
