import { isLocation, type FormReply } from "@/lib/formReply";
import type { PhotoUploadState } from "@/lib/listingFormStates";

/** How long to wait before the second and the third attempt. */
export const pauses = [2_000, 5_000];

const sleep = (milliseconds: number) => new Promise<void>((resolve) => setTimeout(resolve, milliseconds));

/**
 * Sends a photo until there is an answer that sending it again would not change, or the attempts are
 * used up (ADR-0146). The last answer then still has retry set.
 */
export async function sendWithRetries(
  send: () => Promise<FormReply<PhotoUploadState>>,
  onAttempt: (again: boolean) => void,
  wait: (milliseconds: number) => Promise<void> = sleep,
): Promise<FormReply<PhotoUploadState>> {
  for (let attempt = 0; ; attempt += 1) {
    onAttempt(attempt > 0);
    const reply = await send();
    if (isLocation(reply) || reply.ok || !reply.retry || attempt === pauses.length) return reply;
    await wait(pauses[attempt]!);
  }
}
