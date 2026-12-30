/** How often movement goes out. Everything new since the last time goes in one message. */
export const TICK_MS = 100;

/** Each phone gets quick updates for this many nearest players, and slow ones for the rest. */
export const NEAREST = 12;
export const FAR_EVERY_MS = 1000;

/** More cars than a town has. A phone that names others is ignored. */
export const MOST_CARS = 64;

/** How long a dropped player's place is kept. */
export const KEEP_PLACE_MS = 2 * 60 * 1000;

/** Phones say something at least every 30 seconds. After this long, the connection counts as dropped. */
export const SILENT_MS = 45 * 1000;

/** A new connection must say Hello within this time. */
export const HELLO_MS = 10 * 1000;

/**
 * A safety stop, not a promise: 8 players are tested. Raise what we promise only after a test
 * with that many. Player numbers go up to 250.
 */
export const MOST_PLAYERS = 100;
export const LAST_NUMBER = 250;

/**
 * Phones send at most 10 movements a second. After a stall, up to 15 seconds of messages can
 * arrive at once, so that many are let through. A phone that sends more is disconnected.
 */
export const MESSAGES_PER_SECOND = 12;
export const MESSAGES_AT_ONCE = 200;
