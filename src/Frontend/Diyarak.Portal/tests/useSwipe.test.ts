import { describe, expect, it } from "vitest";
import { swiped } from "@/lib/useSwipe";

describe("swiped", () => {
  it.each([
    [120, 0, "next"],
    [-120, 30, "previous"],
    [39, 0, null],
    [60, 60, null],
    [-10, 300, null],
  ])("reads a finger that moved %i to the right and %i down as %s", (right, down, to) => {
    expect(swiped(right, down)).toBe(to);
  });
});
