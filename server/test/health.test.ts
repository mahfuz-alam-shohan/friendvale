import { describe, expect, it } from "vitest";
import { handle } from "../src/index";

describe("server", () => {
  it("answers the health check", async () => {
    const res = handle(new Request("https://example.invalid/health"));
    expect(res.status).toBe(200);
    expect(await res.text()).toBe("ok");
  });

  it("returns 404 for unknown paths", () => {
    expect(handle(new Request("https://example.invalid/nope")).status).toBe(404);
  });
});
