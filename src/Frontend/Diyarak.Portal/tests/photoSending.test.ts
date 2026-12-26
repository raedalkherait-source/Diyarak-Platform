import { describe, expect, it, vi } from "vitest";
import type { FormReply } from "@/lib/formReply";
import { photoUploadFailed, type PhotoUploadState } from "@/lib/listingFormStates";
import { pauses, sendWithRetries } from "@/lib/photoSending";

async function send(...replies: FormReply<PhotoUploadState>[]) {
  const post = vi.fn(async () => replies.shift()!);
  const attempts: boolean[] = [];
  const waited: number[] = [];
  const reply = await sendWithRetries(post, (again) => attempts.push(again), async (milliseconds) => void waited.push(milliseconds));
  return { reply, sent: post.mock.calls.length, attempts, waited };
}

describe("sending a photo (ADR-0146)", () => {
  it("tries again after a lost connection", async () => {
    expect(await send(photoUploadFailed, photoUploadFailed, { ok: true })).toEqual({ reply: { ok: true }, sent: 3, attempts: [false, true, true], waited: pauses });
  });

  it("gives up after the last attempt", async () => {
    expect(await send(photoUploadFailed, photoUploadFailed, photoUploadFailed)).toMatchObject({ reply: { ok: false, retry: true }, sent: 3 });
  });

  it("does not send a refused photo again, nor after the sign-in has ended", async () => {
    const refused = { ok: false, error: "الملف ليس صورة صالحة." };
    expect(await send(refused)).toMatchObject({ reply: refused, sent: 1, waited: [] });
    expect(await send({ location: "/login" })).toMatchObject({ reply: { location: "/login" }, sent: 1 });
  });
});
