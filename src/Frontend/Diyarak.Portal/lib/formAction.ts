import { useActionState } from "react";
import { unstable_isUnrecognizedActionError, unstable_rethrow } from "next/navigation";

const connectionLost = "انقطع الاتصال قبل أن يصل الرد. تحقق من الاتصال وحاول مجدداً.";
/** The request was given up (ADR-0248). It can have arrived all the same. */
const noAnswer = "طال الانتظار ولم يصل الرد، وقد يكون ما أرسلته قد وصل. تحقق من الاتصال وحاول مجدداً.";
const siteUpdated = "حدّثنا الموقع بعد أن فتحت هذه الصفحة. انسخ ما كتبته، ثم حدّث الصفحة.";

/**
 * Runs a form's action, and turns a lost connection into an answer (ADR-0139). Otherwise React would
 * replace the whole page with the error page, and what somebody typed would be gone.
 */
export async function answerOrFailure<State>(
  run: () => State | Promise<State>,
  failed: (message: string) => State,
): Promise<State> {
  try {
    return await run();
  } catch (error) {
    // Redirects are errors too, which Next.js has to see.
    unstable_rethrow(error);
    return failed(unstable_isUnrecognizedActionError(error) ? siteUpdated : error instanceof Error && error.name === "AbortError" ? noAnswer : connectionLost);
  }
}

/**
 * useActionState for a form that sends to the server. There is no answer when the browser is on its
 * way to another page, such as the sign-in page.
 */
export function useFormAction<State extends object>(
  action: (state: State, form: FormData) => Promise<State>,
  failed: (message: string, state: State, form: FormData) => State,
  initial: State = {} as State,
) {
  return useActionState<State, FormData>(
    (state, form) => answerOrFailure(async () => (await action(state as State, form)) ?? (state as State), (message) => failed(message, state as State, form)),
    initial as Awaited<State>,
  );
}
