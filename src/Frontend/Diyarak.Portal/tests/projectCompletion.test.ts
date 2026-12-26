import { describe, expect, it } from "vitest";
import { projectCompletion } from "@/lib/projectCompletion";

describe("the day a project is to be handed over", () => {
  it("is expected until it has passed in Damascus", () => {
    // 22:30 on 1 March in UTC is 01:30 on 2 March in Damascus.
    const before = projectCompletion("2027-03-01", new Date("2027-03-01T20:30:00Z"))!;
    const after = projectCompletion("2027-03-01", new Date("2027-03-01T22:30:00Z"))!;
    expect(before).toMatchObject({ name: "التسليم المتوقع", passed: false });
    expect(before.day).toMatch(/^1 .+ 2027$/);
    expect(after).toEqual({ name: "موعد التسليم المعلن", day: before.day, passed: true });
  });

  it("is left out without a date", () => {
    expect(projectCompletion(null, new Date())).toBeNull();
    expect(projectCompletion("soon", new Date())).toBeNull();
  });
});
