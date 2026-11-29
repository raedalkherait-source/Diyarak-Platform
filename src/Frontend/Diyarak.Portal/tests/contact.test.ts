import { describe, expect, it } from "vitest";
import { isListingId, nearestForwardedFor, whatsAppLink, displayPhone } from "@/lib/contact";

describe("isListingId", () => {
  it("accepts valid UUID", () => {
    expect(isListingId("550e8400-e29b-41d4-a716-446655440000")).toBe(true);
  });

  it("rejects non-UUID strings", () => {
    expect(isListingId("not-a-uuid")).toBe(false);
    expect(isListingId("")).toBe(false);
    expect(isListingId("550e8400-e29b-41d4-a716")).toBe(false);
  });
});

describe("nearestForwardedFor", () => {
  it("returns null for null header", () => {
    expect(nearestForwardedFor(null)).toBeNull();
  });

  it("returns the last (rightmost) entry", () => {
    expect(nearestForwardedFor("1.2.3.4, 5.6.7.8")).toBe("5.6.7.8");
  });

  it("returns single entry", () => {
    expect(nearestForwardedFor("10.0.0.1")).toBe("10.0.0.1");
  });

  it("handles IPv6", () => {
    expect(nearestForwardedFor("::1, 2001:db8::1")).toBe("2001:db8::1");
  });

  it("returns null for empty header", () => {
    expect(nearestForwardedFor("")).toBeNull();
  });
});

describe("whatsAppLink", () => {
  it("builds a wa.me link with Arabic text", () => {
    const link = whatsAppLink("https://wa.me/963912345678", "شقة في دمشق", "https://diyarak.app/listings/123");
    expect(link).toContain("wa.me/963912345678");
    expect(link).toContain("text=");
  });

  it("throws for non-wa.me URLs", () => {
    expect(() => whatsAppLink("https://evil.com/123", "test", "https://x.com")).toThrow();
  });
});

describe("displayPhone", () => {
  it("formats Syrian mobile number", () => {
    expect(displayPhone("+963912345678")).toBe("+963 912 345 678");
  });

  it("returns non-Syrian numbers unchanged", () => {
    expect(displayPhone("+4915112345678")).toBe("+4915112345678");
  });
});
