import { describe, expect, it } from "vitest";
import { normalizePhone } from "@/lib/phone";

describe("normalizePhone", () => {
  it("normalizes local mobile 09xxxxxxxx", () => {
    expect(normalizePhone("0912345678")).toBe("+963912345678");
  });

  it("normalizes short local 9xxxxxxxx", () => {
    expect(normalizePhone("912345678")).toBe("+963912345678");
  });

  it("normalizes +963 prefix", () => {
    expect(normalizePhone("+963912345678")).toBe("+963912345678");
  });

  it("normalizes 00963 prefix", () => {
    expect(normalizePhone("00963912345678")).toBe("+963912345678");
  });

  it("normalizes 963 prefix without +", () => {
    expect(normalizePhone("963912345678")).toBe("+963912345678");
  });

  it("strips spaces and dashes", () => {
    expect(normalizePhone("091 234 5678")).toBe("+963912345678");
    expect(normalizePhone("091-234-5678")).toBe("+963912345678");
  });

  it("converts Arabic-Indic digits", () => {
    expect(normalizePhone("٠٩١٢٣٤٥٦٧٨")).toBe("+963912345678");
  });

  it("converts Eastern Arabic-Indic digits", () => {
    expect(normalizePhone("۰۹۱۲۳۴۵۶۷۸")).toBe("+963912345678");
  });

  it("accepts international numbers with +", () => {
    expect(normalizePhone("+12025551234")).toBe("+12025551234");
  });

  it("accepts international numbers with 00", () => {
    expect(normalizePhone("0012025551234")).toBe("+12025551234");
  });

  it("rejects Syrian landline numbers", () => {
    expect(normalizePhone("0111234567")).toBeNull();
  });

  it("rejects too-short input", () => {
    expect(normalizePhone("091234")).toBeNull();
  });

  it("rejects empty string", () => {
    expect(normalizePhone("")).toBeNull();
  });

  it("rejects non-numeric input", () => {
    expect(normalizePhone("hello")).toBeNull();
  });

  it("strips parentheses and dots", () => {
    expect(normalizePhone("(091) 234.5678")).toBe("+963912345678");
  });
});
