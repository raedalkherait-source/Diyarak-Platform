import { beforeEach, describe, expect, it, vi } from "vitest";
import { appearsWithinMs, createNavigationGuard, leadsToAnotherPage } from "@/lib/stuckNavigation";

const here = "https://diyarak.app/search?q=%D8%AD%D9%84%D8%A8&beds=50";
const there = "https://diyarak.app/search?q=%D8%AD%D9%84%D8%A8";

describe("a pressed link", () => {
  it.each([
    [there, true],
    [`${here}#photos`, false],
    ["https://wa.me/963", false],
  ])("%s leads to another page of the site: %s", (href, expected) => {
    expect(leadsToAnotherPage(here, href)).toBe(expected);
  });
});

describe("a pressed link whose page does not appear", () => {
  let now: number;
  const assign = vi.fn();
  const location = { href: here, assign };
  let guard: ReturnType<typeof createNavigationGuard>;

  beforeEach(() => {
    vi.useFakeTimers();
    now = 1000;
    assign.mockReset();
    location.href = here;
    guard = createNavigationGuard({ location, setTimeout: (handler, ms) => setTimeout(handler, ms) });
  });

  it("is opened by the browser once its data has been there for a while", () => {
    guard.pressed(there, now);
    guard.received(`${there}&_rsc=1a2b`, now + 5);
    vi.advanceTimersByTime(appearsWithinMs - 1);
    expect(assign).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1);
    expect(assign).toHaveBeenCalledExactlyOnceWith(there);
  });

  it("is not opened again when somebody went back at once (ADR-0251)", () => {
    guard.pressed(there, now);
    guard.received(`${there}&_rsc=1`, now + 5);
    // The page of an earlier press can be noticed only now.
    guard.moved();
    location.href = there;
    guard.moved();
    location.href = here;
    guard.moved();
    vi.advanceTimersByTime(appearsWithinMs);
    expect(assign).not.toHaveBeenCalled();
  });

  it("is waited for while its data is on the way, however long that takes", () => {
    guard.pressed(there, now);
    vi.advanceTimersByTime(60_000);
    expect(assign).not.toHaveBeenCalled();
  });

  it("is left alone when a page appeared, or another link was pressed meanwhile", () => {
    guard.pressed(there, now);
    guard.received(`${there}&_rsc=1`, now + 5);
    location.href = there;
    vi.advanceTimersByTime(appearsWithinMs);
    location.href = here;
    guard.pressed(there, now);
    guard.received(`${there}&_rsc=1`, now + 5);
    guard.pressed("https://diyarak.app/my", now);
    vi.advanceTimersByTime(appearsWithinMs);
    expect(assign).not.toHaveBeenCalled();
  });

  it.each([
    ["data asked for before the press", there, `${there}&_rsc=1`, -5],
    ["data of another page", there, "https://diyarak.app/my?_rsc=1", 5],
    ["something else at the address", there, there, 5],
    ["a link to a place on the same page", `${here}#list`, `${here}&_rsc=1`, 5],
    ["a link to another site", "https://wa.me/963", "https://wa.me/963?_rsc=1", 5],
  ])("is not mistaken for %s", (_, pressed, received, after) => {
    guard.pressed(pressed, now);
    guard.received(received, now + after);
    vi.advanceTimersByTime(appearsWithinMs);
    expect(assign).not.toHaveBeenCalled();
  });
});
