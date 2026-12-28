import { readFileSync } from "node:fs";

/** protocol/known-bytes.txt: the bytes that the server's and the game's tests both check. */
export const known: Record<string, string> = Object.fromEntries(
  readFileSync(new URL("../protocol/known-bytes.txt", import.meta.url), "utf8")
    .split("\n")
    .filter((line) => line !== "" && !line.startsWith("#"))
    .map((line) => line.split(" = ") as [string, string]),
);

export const hex = (bytes: Uint8Array): string => Buffer.from(bytes).toString("hex");
export const unhex = (text: string): Uint8Array => Uint8Array.from(Buffer.from(text, "hex"));
