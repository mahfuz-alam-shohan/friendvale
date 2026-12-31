import { describe, expect, it } from "vitest";
import * as p from "../src/protocol";
import { hex, known, unhex } from "./known";
import * as phone from "./phone";

const walk = { whenMs: 1766930400123, x: 600.5, z: 719.25, height: 1.5, direction: 0.25, speed: 6, action: 0 };
const drive = { whenMs: 1766930399876, x: -1024, z: 3071.984375, height: 383.96875, direction: 0.9921875, speed: 62, action: 15 };
const seed = unhex("efcdab8967452301");

describe("the message format", () => {
  it("gives the agreed bytes", () => {
    expect({
      "move-walk": hex(p.packMove(walk)),
      "move-drive": hex(p.packMove(drive)),
      hello: hex(phone.hello(Uint8Array.from({ length: 16 }, (_, i) => i + 1), "Mitu মিতু", 258)),
      "ask-time": hex(phone.askTime(200)),
      leave: hex(phone.leave),
      lock: hex(phone.lock(true)),
      remove: hex(phone.remove(7)),
      delete: hex(phone.deleteWorld),
      welcome: hex(
        p.welcome({
          number: 3,
          time: 1766930400123,
          seed,
          locked: true,
          owner: true,
          code: "BCD234",
          others: [
            { number: 1, name: "Rana", away: false, owner: true, move: p.packMove(walk) },
            { number: 2, name: "মিতু", away: true, owner: false, move: null },
          ],
        }),
      ),
      refused: hex(p.refused(p.Refusal.GameTooOld, 258)),
      player: hex(p.player({ number: 250, name: "Rana", away: false, owner: false, move: null })),
      gone: hex(p.gone(9, true)),
      moves: hex(p.moves([{ number: 1, move: p.packMove(walk) }, { number: 250, move: p.packMove(drive) }])),
      time: hex(p.time(200, 1766930400123)),
      world: hex(p.world(false)),
      marks: hex(p.marks([{ number: 3, mark: seed }, { number: 250, mark: seed }])),
      sit: hex(phone.sit(5, 2)),
      "get-up": hex(phone.sit(0, p.NO_SEAT)),
      car: hex(phone.carState(5, 1, 2, 3)),
      seats: hex(p.seats([{ car: 5, seats: [3, 0, 250, 0] }, { car: 6, seats: [0, 0, 0, 0] }])),
      cars: hex(p.cars([{ car: 5, state: Uint8Array.of(1, 2, 3) }, { car: 6, state: Uint8Array.of(255) }])),
    }).toEqual(known);
  });

  it("reads back every movement it packs", () => {
    expect(p.unpackMove(p.packMove(walk))).toEqual({ ...walk, whenMs: walk.whenMs % 16384 });
    expect(p.unpackMove(p.packMove(drive))).toEqual({ ...drive, whenMs: drive.whenMs % 16384 });
  });

  it("keeps a place outside the world's edge at the edge", () => {
    const far = p.unpackMove(p.packMove({ ...walk, x: 1e9, z: -1e9, height: 1e9, speed: 1e9 }));
    expect([far.x, far.z, far.height, far.speed]).toEqual([3071.984375, -1024, 383.96875, 62]);
  });

  it("a slow walk is never sent as standing still", () => {
    expect(p.unpackMove(p.packMove({ ...walk, speed: 0.1 })).speed).toBe(2);
  });

  it("turns away everything that isn't a message, and never breaks", () => {
    const good = phone.hello(phone.keyOf(1), "Rana");
    for (let length = 0; length < good.length; length++) expect(p.readPhoneMessage(good.slice(0, length))).toBeNull();
    expect(p.readPhoneMessage(Uint8Array.of(...good, 0))).toBeNull();
    expect(p.readPhoneMessage(phone.hello(phone.keyOf(0), "Rana"))).toBeNull();
    expect(p.readPhoneMessage(new Uint8Array(1_000_000).fill(1))).toBeNull();
    expect(p.readPhoneMessage(phone.move({}).slice(0, 10))).toBeNull();
    for (let i = 0; i < 20000; i++) {
      const junk = crypto.getRandomValues(new Uint8Array(Math.floor(Math.random() * 140)));
      if (junk.length > 0 && i % 2) junk[0] = 1 + (i % 8);
      p.readPhoneMessage(junk);
    }
  });

  it("reads the version of a Hello from another time, whatever follows it", () => {
    expect(p.readPhoneMessage(Uint8Array.of(1, 9, 5, 0, 1, 2, 3))).toMatchObject({ type: "hello", protocol: 9, worldData: 5 });
  });

  it("cleans names", () => {
    expect(p.cleanName("  Rana \n Khan ")).toBe("Rana Khan");
    expect(p.cleanName("a\u0000b\u202Ec\u200Bd")).toBe("abcd");
    expect(p.cleanName(" \u200D\t ")).toBe("Friend");
    expect(p.cleanName("র\u200D্যাব")).toBe("র\u200D্যাব");
    expect(p.cleanName("x".repeat(99))).toBe("x".repeat(24));
  });

  it("the longest name still fits in one message", () => {
    expect(phone.hello(phone.keyOf(1), "😀".repeat(p.MAX_NAME_LETTERS)).length).toBeLessThanOrEqual(p.MAX_PHONE_MESSAGE);
  });
});
