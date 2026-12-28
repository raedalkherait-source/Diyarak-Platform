import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { fileDeadlineMs, postDeadlineMs, withPostDeadline } from "@/lib/postDeadline";

/** Never answers, and ends when it is told to, as fetch does. */
const silent = vi.fn((_input: unknown, init?: RequestInit) => new Promise<Response>((_resolve, reject) => {
  init?.signal?.addEventListener("abort", () => reject(new DOMException("Aborted", "AbortError")));
}));

describe("a post without an answer", () => {
  beforeEach(() => { vi.useFakeTimers(); });
  afterEach(() => { vi.useRealTimers(); });

  const endsAfter = async (init: RequestInit, limit: number) => {
    const ended = vi.fn();
    withPostDeadline(silent as typeof fetch)("/my/new", init).catch((error: Error) => ended(error.name));
    await vi.advanceTimersByTimeAsync(limit - 1);
    expect(ended).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(1);
    return ended.mock.calls[0]?.[0] as string | undefined;
  };

  it("ends, and one with a file later", async () => {
    const text = new FormData();
    text.set("headline", "شقة");
    const photo = new FormData();
    photo.set("photo", new Blob(["x"]));
    expect(await endsAfter({ method: "POST", body: text }, postDeadlineMs)).toBe("AbortError");
    expect(await endsAfter({ method: "POST", body: "[]" }, postDeadlineMs)).toBe("AbortError");
    expect(await endsAfter({ method: "POST", body: photo }, fileDeadlineMs)).toBe("AbortError");
  });

  it("leaves other requests alone, and one that was answered", async () => {
    expect(await endsAfter({}, fileDeadlineMs)).toBeUndefined();
    const answer = new Response("saved");
    let signal: AbortSignal | null | undefined;
    const answers = async (_input: unknown, init?: RequestInit) => { signal = init?.signal; return answer; };
    expect(await withPostDeadline(answers as typeof fetch)("/my/new", { method: "POST" })).toBe(answer);
    await vi.advanceTimersByTimeAsync(fileDeadlineMs);
    expect(signal?.aborted).toBe(false);
  });
});
