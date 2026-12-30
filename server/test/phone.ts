import { FromPhone, KEY_BYTES, MARK_BYTES, MOVE_BYTES, packMove, PROTOCOL, ToPhone, type Movement } from "../src/protocol";

/** What a phone sends and understands, for the tests and the simulated players. */

export const keyOf = (seed: number): Uint8Array => new Uint8Array(KEY_BYTES).fill(seed);

export function hello(key: Uint8Array, name: string, worldData = 1, protocol = PROTOCOL): Uint8Array {
  const text = new TextEncoder().encode(name);
  return Uint8Array.of(FromPhone.Hello, protocol, worldData & 255, worldData >> 8, ...key, text.length, ...text);
}

export function move(at: Partial<Movement>): Uint8Array {
  const full = { whenMs: 0, x: 0, z: 0, height: 0, direction: 0, speed: 0, action: 0, ...at };
  return Uint8Array.of(FromPhone.Move, ...packMove(full));
}

export const askTime = (ask: number): Uint8Array => Uint8Array.of(FromPhone.AskTime, ask);
export const leave = Uint8Array.of(FromPhone.Leave);
export const lock = (locked: boolean): Uint8Array => Uint8Array.of(FromPhone.Lock, locked ? 1 : 0);
export const remove = (number: number): Uint8Array => Uint8Array.of(FromPhone.Remove, number);
export const deleteWorld = Uint8Array.of(FromPhone.Delete);

export const sit = (car: number, seat: number): Uint8Array => Uint8Array.of(FromPhone.Sit, car, seat);
export const carState = (car: number, ...state: number[]): Uint8Array => Uint8Array.of(FromPhone.Car, car, ...state);

export interface SeenPlayer {
  number: number;
  name: string;
  away: boolean;
  owner: boolean;
  move: Uint8Array | null;
}

export type Heard =
  | { type: "welcome"; number: number; time: number; seed: string; locked: boolean; owner: boolean; code: string; others: SeenPlayer[] }
  | { type: "refused"; reason: number; protocol: number; worldData: number }
  | { type: "player"; player: SeenPlayer }
  | { type: "gone"; number: number; removed: boolean }
  | { type: "moves"; moves: { number: number; move: Uint8Array }[] }
  | { type: "time"; ask: number; time: number }
  | { type: "world"; locked: boolean }
  | { type: "marks"; marks: { number: number; mark: string }[] }
  | { type: "seats"; cars: Record<number, number[]> }
  | { type: "cars"; cars: Record<number, number[]> };

export function readServer(bytes: Uint8Array): Heard {
  const view = Buffer.from(bytes);
  let at = 1;
  const u8 = (): number => view.readUInt8(at++);
  const take = (n: number): Uint8Array => bytes.slice(at, (at += n));
  const time = (): number => view.readUIntLE((at += 6) - 6, 6);
  const player = (): SeenPlayer => {
    const number = u8();
    const flags = u8();
    const name = new TextDecoder().decode(take(u8()));
    return { number, name, away: (flags & 1) > 0, owner: (flags & 2) > 0, move: flags & 4 ? take(MOVE_BYTES) : null };
  };
  const heard = ((): Heard => {
    switch (bytes[0]) {
      case ToPhone.Welcome: {
        const flagsAt = 16;
        const start = {
          owner: (bytes[flagsAt]! & 2) > 0,
          number: u8(),
          time: time(),
          seed: Buffer.from(take(8)).toString("hex"),
          locked: (u8() & 1) > 0,
          code: new TextDecoder().decode(take(6)),
        };
        return { type: "welcome", ...start, others: Array.from({ length: u8() }, player) };
      }
      case ToPhone.Refused:
        return { type: "refused", reason: u8(), protocol: u8(), worldData: u8() | (u8() << 8) };
      case ToPhone.Player:
        return { type: "player", player: player() };
      case ToPhone.Gone:
        return { type: "gone", number: u8(), removed: u8() === 1 };
      case ToPhone.Moves:
        return {
          type: "moves",
          moves: Array.from({ length: (bytes.length - 1) / (1 + MOVE_BYTES) }, () => ({ number: u8(), move: take(MOVE_BYTES) })),
        };
      case ToPhone.Time:
        return { type: "time", ask: u8(), time: time() };
      case ToPhone.World:
        return { type: "world", locked: u8() === 1 };
      case ToPhone.Marks:
        return {
          type: "marks",
          marks: Array.from({ length: (bytes.length - 1) / (1 + MARK_BYTES) }, () => ({
            number: u8(),
            mark: Buffer.from(take(MARK_BYTES)).toString("hex"),
          })),
        };
      case ToPhone.Seats: {
        const cars: Record<number, number[]> = {};
        while (at < bytes.length) cars[u8()] = [...take(4)];
        return { type: "seats", cars };
      }
      case ToPhone.Cars: {
        const cars: Record<number, number[]> = {};
        while (at < bytes.length) cars[u8()] = [...take(u8())];
        return { type: "cars", cars };
      }
      default:
        throw new Error(`Unknown message ${bytes[0]}`);
    }
  })();
  if (at !== bytes.length) throw new Error(`${heard.type}: ${bytes.length - at} bytes left over`);
  return heard;
}
