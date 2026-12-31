// The message format, as written down in protocol/README.md. No Cloudflare code here.

export const PROTOCOL = 1;

export const MOVE_BYTES = 10;
export const KEY_BYTES = 16;
export const CODE_LETTERS = 6;
export const MARK_BYTES = 8;
export const MAX_NAME_LETTERS = 24;
/** Every car has this many seats in the messages; smaller cars leave the last ones free. Seat 0 drives. */
export const SEATS = 4;
/** In a Sit message: out of the car. */
export const NO_SEAT = 255;
export const MAX_CAR_BYTES = 100;
/** The largest message a phone may send: a Hello with the longest name. */
export const MAX_PHONE_MESSAGE = 128;

export const FromPhone = { Hello: 1, Move: 2, AskTime: 3, Leave: 4, Lock: 5, Remove: 6, Delete: 7, Sit: 8, Car: 9 } as const;
export const ToPhone = { Welcome: 65, Refused: 66, Player: 67, Gone: 68, Moves: 69, Time: 70, World: 71, Marks: 72, Seats: 73, Cars: 74 } as const;

export const Refusal = {
  GameTooOld: 1,
  GameTooNew: 2,
  NoSuchWorld: 3,
  Locked: 4,
  Full: 5,
  Removed: 6,
  BadMessage: 7,
  TooFast: 8,
  Replaced: 9,
  TryLater: 10,
} as const;
export type Refusal = (typeof Refusal)[keyof typeof Refusal];

/** The WebSocket close code that goes with a refusal. */
export function closeCode(reason: Refusal): number {
  return 4000 + reason;
}

export type PhoneMessage =
  | { type: "hello"; protocol: number; worldData: number; key: Uint8Array; name: string }
  | { type: "move"; move: Uint8Array }
  | { type: "askTime"; ask: number }
  | { type: "leave" }
  | { type: "lock"; locked: boolean }
  | { type: "remove"; number: number }
  | { type: "delete" }
  | { type: "sit"; car: number; seat: number }
  | { type: "car"; car: number; state: Uint8Array };

export interface PlayerInfo {
  number: number;
  name: string;
  away: boolean;
  owner: boolean;
  move: Uint8Array | null;
}

/** Reads a phone's message. Null means it isn't one: phones can't be trusted. Never throws. */
export function readPhoneMessage(bytes: Uint8Array): PhoneMessage | null {
  if (bytes.length === 0 || bytes.length > MAX_PHONE_MESSAGE) return null;
  const first = bytes[1] ?? 0;
  switch (bytes[0]) {
    case FromPhone.Hello:
      return readHello(bytes);
    case FromPhone.Move:
      return bytes.length === 1 + MOVE_BYTES ? { type: "move", move: bytes.slice(1) } : null;
    case FromPhone.AskTime:
      return bytes.length === 2 ? { type: "askTime", ask: first } : null;
    case FromPhone.Leave:
      return bytes.length === 1 ? { type: "leave" } : null;
    case FromPhone.Lock:
      return bytes.length === 2 && first <= 1 ? { type: "lock", locked: first === 1 } : null;
    case FromPhone.Remove:
      return bytes.length === 2 ? { type: "remove", number: first } : null;
    case FromPhone.Delete:
      return bytes.length === 1 ? { type: "delete" } : null;
    case FromPhone.Sit: {
      const seat = bytes[2] ?? 0;
      const right = bytes.length === 3 && (seat === NO_SEAT || (seat < SEATS && first > 0));
      return right ? { type: "sit", car: first, seat } : null;
    }
    case FromPhone.Car:
      return first > 0 && bytes.length > 2 && bytes.length <= 2 + MAX_CAR_BYTES ? { type: "car", car: first, state: bytes.slice(2) } : null;
    default:
      return null;
  }
}

function readHello(bytes: Uint8Array): PhoneMessage | null {
  // The first four bytes are the same in every version, so a wrong version is known before the rest is read.
  if (bytes.length < 4) return null;
  const protocol = bytes[1] ?? 0;
  const worldData = (bytes[2] ?? 0) | ((bytes[3] ?? 0) << 8);
  if (protocol !== PROTOCOL) return { type: "hello", protocol, worldData, key: new Uint8Array(KEY_BYTES), name: "" };

  const nameAt = 4 + KEY_BYTES;
  const nameBytes = bytes[nameAt];
  if (nameBytes === undefined || bytes.length !== nameAt + 1 + nameBytes) return null;
  const key = bytes.slice(4, nameAt);
  if (key.every((b) => b === 0)) return null; // a phone that forgot to make its key
  const name = cleanName(new TextDecoder().decode(bytes.subarray(nameAt + 1)));
  return { type: "hello", protocol, worldData, key, name };
}

/**
 * A name that is safe to show: one line, not too long, no control or direction-changing letters.
 * The two joiners (U+200C, U+200D) stay, because Bangla and many emoji need them.
 */
export function cleanName(raw: string): string {
  const visible = raw.replace(/(?![\u200C\u200D])[\p{Cc}\p{Cf}\p{Co}\p{Zl}\p{Zp}\uFFFD]/gu, "").replace(/\s+/gu, " ").trim();
  const name = [...visible].slice(0, MAX_NAME_LETTERS).join("").trim();
  return name.replace(/[\u200C\u200D]/g, "") === "" ? "Friend" : name;
}

/** Builds one message. */
class Writer {
  private readonly bytes: number[] = [];

  u8(value: number): this {
    this.bytes.push(value & 255);
    return this;
  }

  u16(value: number): this {
    return this.u8(value).u8(value >> 8);
  }

  /** Six bytes: enough for milliseconds until the year 10889. */
  time(ms: number): this {
    let rest = Math.max(0, Math.floor(ms));
    for (let i = 0; i < 6; i++) {
      this.u8(rest % 256);
      rest = Math.floor(rest / 256);
    }
    return this;
  }

  raw(bytes: Uint8Array): this {
    for (const b of bytes) this.bytes.push(b);
    return this;
  }

  text(value: string): this {
    const utf8 = new TextEncoder().encode(value);
    return this.u8(utf8.length).raw(utf8);
  }

  player(p: PlayerInfo): this {
    this.u8(p.number).u8((p.away ? 1 : 0) | (p.owner ? 2 : 0) | (p.move ? 4 : 0)).text(p.name);
    return p.move ? this.raw(p.move) : this;
  }

  done(): Uint8Array {
    return Uint8Array.from(this.bytes);
  }
}

export function welcome(info: {
  number: number;
  time: number;
  seed: Uint8Array;
  locked: boolean;
  owner: boolean;
  code: string;
  others: PlayerInfo[];
}): Uint8Array {
  const w = new Writer().u8(ToPhone.Welcome).u8(info.number).time(info.time).raw(info.seed);
  w.u8((info.locked ? 1 : 0) | (info.owner ? 2 : 0) | 4); // 4: this server shares cars
  w.raw(new TextEncoder().encode(info.code)).u8(info.others.length);
  for (const other of info.others) w.player(other);
  return w.done();
}

export function refused(reason: Refusal, worldData: number): Uint8Array {
  return new Writer().u8(ToPhone.Refused).u8(reason).u8(PROTOCOL).u16(worldData).done();
}

export function player(info: PlayerInfo): Uint8Array {
  return new Writer().u8(ToPhone.Player).player(info).done();
}

export function gone(number: number, removed: boolean): Uint8Array {
  return Uint8Array.of(ToPhone.Gone, number, removed ? 1 : 0);
}

export function moves(list: readonly { number: number; move: Uint8Array }[]): Uint8Array {
  const bytes = new Uint8Array(1 + list.length * (1 + MOVE_BYTES));
  bytes[0] = ToPhone.Moves;
  let at = 1;
  for (const { number, move } of list) {
    bytes[at] = number;
    bytes.set(move, at + 1);
    at += 1 + MOVE_BYTES;
  }
  return bytes;
}

export function time(ask: number, now: number): Uint8Array {
  return new Writer().u8(ToPhone.Time).u8(ask).time(now).done();
}

export function world(locked: boolean): Uint8Array {
  return Uint8Array.of(ToPhone.World, locked ? 1 : 0);
}

/** Who is behind each number, so that a phone knows a blocked player again, in any world. */
export function marks(list: readonly { number: number; mark: Uint8Array }[]): Uint8Array {
  const w = new Writer().u8(ToPhone.Marks);
  for (const { number, mark } of list) w.u8(number).raw(mark);
  return w.done();
}

/** Who sits where: for each car its four seats, with a player number or 0. */
export function seats(list: readonly { car: number; seats: readonly number[] }[]): Uint8Array {
  const w = new Writer().u8(ToPhone.Seats);
  for (const { car, seats } of list) {
    w.u8(car);
    for (let i = 0; i < SEATS; i++) w.u8(seats[i] ?? 0);
  }
  return w.done();
}

/** How cars stand and look, exactly as a phone said it. The server doesn't look inside. */
export function cars(list: readonly { car: number; state: Uint8Array }[]): Uint8Array {
  const w = new Writer().u8(ToPhone.Cars);
  for (const { car, state } of list) w.u8(car).u8(state.length).raw(state);
  return w.done();
}

export interface Movement {
  whenMs: number;
  x: number;
  z: number;
  height: number;
  direction: number;
  speed: number;
  action: number;
}

const round = (value: number, max: number): number => Math.max(0, Math.min(max, Math.round(value)));

/** Only the tests and the simulated players make movements here: phones make the real ones. */
export function packMove(m: Movement): Uint8Array {
  const bytes = new Uint8Array(MOVE_BYTES);
  const view = new DataView(bytes.buffer);
  const when = ((Math.floor(m.whenMs) % 16384) + 16384) % 16384;
  view.setUint32(0, when + round((m.x + 1024) * 64, 262143) * 16384, true);
  view.setUint32(4, round((m.z + 1024) * 64, 262143) + round((m.height + 128) * 32, 16383) * 262144, true);
  const direction = ((Math.round(m.direction * 128) % 128) + 128) % 128;
  const speed = Math.max(0, Math.min(31, Math.ceil(m.speed / 2)));
  view.setUint16(8, direction | (speed << 7) | ((m.action & 15) << 12), true);
  return bytes;
}

/** Where a movement is, for working out who is near whom. */
export function placeOf(move: Uint8Array): { x: number; z: number } {
  const view = new DataView(move.buffer, move.byteOffset, move.byteLength);
  return {
    x: (view.getUint32(0, true) >>> 14) / 64 - 1024,
    z: (view.getUint32(4, true) & 262143) / 64 - 1024,
  };
}

export function unpackMove(move: Uint8Array): Movement {
  const view = new DataView(move.buffer, move.byteOffset, move.byteLength);
  const last = view.getUint16(8, true);
  return {
    whenMs: view.getUint32(0, true) & 16383,
    ...placeOf(move),
    height: (view.getUint32(4, true) >>> 18) / 32 - 128,
    direction: (last & 127) / 128,
    speed: ((last >> 7) & 31) * 2,
    action: last >> 12,
  };
}
