import { describe, expect, it } from "vitest";
import { insideSyria, parseCoordinates } from "@/lib/geo";

describe("insideSyria", () => {
  it("returns true for Damascus", () => {
    expect(insideSyria({ latitude: 33.513, longitude: 36.292 })).toBe(true);
  });

  it("returns true for Aleppo", () => {
    expect(insideSyria({ latitude: 36.202, longitude: 37.134 })).toBe(true);
  });

  it("returns false for Paris", () => {
    expect(insideSyria({ latitude: 48.856, longitude: 2.352 })).toBe(false);
  });

  it("returns false for point south of Syria", () => {
    expect(insideSyria({ latitude: 30.0, longitude: 38.0 })).toBe(false);
  });
});

describe("parseCoordinates", () => {
  it("returns null for empty strings", () => {
    expect(parseCoordinates("", "")).toBeNull();
  });

  it("parses valid Damascus coordinates", () => {
    const result = parseCoordinates("33.513", "36.292");
    expect(result).not.toBeNull();
    expect(result).not.toBe("invalid");
    if (result && result !== "invalid") {
      expect(result.latitude).toBeCloseTo(33.513, 5);
      expect(result.longitude).toBeCloseTo(36.292, 5);
    }
  });

  it("returns invalid for coordinates outside Syria", () => {
    expect(parseCoordinates("48.856", "2.352")).toBe("invalid");
  });

  it("returns invalid for malformed input", () => {
    expect(parseCoordinates("abc", "def")).toBe("invalid");
  });

  it("returns invalid when only one field is empty", () => {
    expect(parseCoordinates("33.5", "")).toBe("invalid");
  });
});
