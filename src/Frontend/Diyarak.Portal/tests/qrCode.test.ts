import { describe, expect, it, vi } from "vitest";

vi.mock("server-only", () => ({}));
const { qrPath } = await import("@/lib/qrCode");

/** The squares that the path makes dark. */
function drawn({ path, size }: { path: string; size: number }): boolean[][] {
  const dark = Array.from({ length: size }, () => Array<boolean>(size).fill(false));
  for (const [, x, y, width] of path.matchAll(/M(\d+) (\d+)h(\d+)v1h-\3z/g)) dark[Number(y)]!.fill(true, Number(x), Number(x) + Number(width));
  return dark;
}

describe("the code on the sheet for the door (ADR-0281)", () => {
  const code = qrPath("https://www.diyarak.app/listings/0f8fad5b-d9cb-469f-a165-70867728950e");
  const dark = drawn(code);

  it("has the three corners that a camera looks for, and a white border", () => {
    const finder = ["1111111", "1000001", "1011101", "1011101", "1011101", "1000001", "1111111"];
    const at = (top: number, left: number) => finder.map((_, row) => dark[top + row]!.slice(left, left + 7).map(Number).join(""));
    expect(at(4, 4)).toEqual(finder);
    expect(at(4, code.size - 11)).toEqual(finder);
    expect(at(code.size - 11, 4)).toEqual(finder);
    for (const i of [0, 1, 2, 3, code.size - 4, code.size - 1]) {
      expect(dark[i]!.some(Boolean)).toBe(false);
      expect(dark.some((row) => row[i])).toBe(false);
    }
  });

  it("differs with the address", () => {
    expect(qrPath("https://www.diyarak.app/listings/1f8fad5b-d9cb-469f-a165-70867728950e").path).not.toBe(code.path);
  });
});
