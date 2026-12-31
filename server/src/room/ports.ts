// What a room needs from the machine it runs on. Cloudflare gives it in src/cloudflare;
// a rented machine would give the same few things.

/** One phone's connection. */
export interface Link {
  send(bytes: Uint8Array): void;
  /** Close it. The room doesn't expect to hear back. */
  close(code: number): void;
  /** When the phone last sent its keep-alive, which the room itself doesn't see. 0 = never. */
  keptAliveAt(): number;
  /** Remember this through a sleep of the room. */
  remember(memory: LinkMemory): void;
}

export interface LinkMemory {
  /** Player number, or 0 before Hello. */
  number: number;
  heardAt: number;
  move: Uint8Array | null;
  /** Set on a connection that came to make a world: the code the world will get. */
  newCode: string | null;
}

export interface SavedWorld {
  code: string;
  seed: Uint8Array;
  ownerKeyHash: string;
  locked: boolean;
  worldData: number;
  createdAt: number;
  lastNumber: number;
}

export interface SavedPlace {
  number: number;
  keyHash: string;
  name: string;
  /** When the connection dropped. Null while the player is here. */
  awaySince: number | null;
  /** Kept only from the moment of a drop; movement is never saved while playing. */
  move: Uint8Array | null;
}

/** A car that somebody used in this world. The others stand where the game puts them. */
export interface SavedCar {
  car: number;
  /** A player number for each seat, 0 = free. Seat 0 drives. */
  seats: number[];
  /** Where it was left, its look and its damage, as the phone of its last driver said. Null = never told. */
  state: Uint8Array | null;
}

export interface Saved {
  world: SavedWorld | null;
  places: SavedPlace[];
  removed: string[];
  cars: SavedCar[];
}

export interface Host {
  now(): number;
  random(bytes: Uint8Array): Uint8Array;
  hash(key: Uint8Array): string;

  saveWorld(world: SavedWorld): void;
  savePlace(place: SavedPlace): void;
  deletePlace(number: number): void;
  saveRemoved(keyHash: string): void;
  saveCar(car: SavedCar): void;
  /** Forget everything about this world. */
  deleteAll(): void;

  /** Call room.tick() every TICK_MS until stopped. While it runs, the room can't sleep. */
  startTicking(): void;
  stopTicking(): void;
  /** Call room.wake() at this time, also if the room sleeps until then. Null = no need. */
  wakeAt(time: number | null): void;
}
