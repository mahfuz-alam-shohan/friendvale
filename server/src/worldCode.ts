import { CODE_LETTERS } from "./protocol";

// No vowels, so no words by accident, and nothing that looks like something else (0, O, 1, I).
const LETTERS = "BCDFGHJKLMNPQRSTVWXZ23456789";

export function randomCode(random: (bytes: Uint8Array) => Uint8Array): string {
  let code = "";
  while (code.length < CODE_LETTERS) {
    for (const b of random(new Uint8Array(16))) {
      // Skip the numbers that would make the first letters more likely.
      if (b < 256 - (256 % LETTERS.length) && code.length < CODE_LETTERS) code += LETTERS[b % LETTERS.length];
    }
  }
  return code;
}

/** The code as typed by a person, made tidy. Null if it can't be one. */
export function readCode(typed: string): string | null {
  const code = typed.toUpperCase();
  return code.length === CODE_LETTERS && [...code].every((c) => LETTERS.includes(c)) ? code : null;
}
