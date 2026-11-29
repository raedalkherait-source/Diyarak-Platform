import { describe, expect, it } from "vitest";
import { isAgencyId, verificationStatusLabels } from "@/lib/agency";

describe("isAgencyId", () => {
  it("accepts valid UUID", () => {
    expect(isAgencyId("550e8400-e29b-41d4-a716-446655440000")).toBe(true);
  });

  it("accepts uppercase UUID", () => {
    expect(isAgencyId("550E8400-E29B-41D4-A716-446655440000")).toBe(true);
  });

  it("rejects short string", () => {
    expect(isAgencyId("550e8400")).toBe(false);
  });

  it("rejects empty string", () => {
    expect(isAgencyId("")).toBe(false);
  });

  it("rejects UUID without dashes", () => {
    expect(isAgencyId("550e8400e29b41d4a716446655440000")).toBe(false);
  });

  it("rejects non-hex characters", () => {
    expect(isAgencyId("550e8400-e29b-41d4-a716-44665544gggg")).toBe(false);
  });
});

describe("verificationStatusLabels", () => {
  it("maps all verification statuses", () => {
    expect(verificationStatusLabels.None).toBeTruthy();
    expect(verificationStatusLabels.Pending).toBeTruthy();
    expect(verificationStatusLabels.Verified).toBeTruthy();
    expect(verificationStatusLabels.Rejected).toBeTruthy();
  });
});
