"use client";

import { useRef, type FormEvent, type ReactNode } from "react";
import { useFormAction } from "@/lib/formAction";
import { keepInput } from "@/lib/keepInput";

export interface ActionAnswer {
  error?: string;
}

/**
 * A button that asks the server to do something, with its fields if it has any (ADR-0141). A failure
 * shows below it and keeps what was typed. A second press waits for the answer to the first.
 */
export function ActionForm({ action, className, children }: {
  action: (form: FormData) => Promise<ActionAnswer | void>;
  className?: string;
  children: ReactNode;
}) {
  const element = useRef<HTMLFormElement>(null);
  const [state, send, pending] = useFormAction<ActionAnswer>(
    async (_previous, form) => {
      const answer = (await action(form)) ?? {};
      if (!answer.error) element.current?.reset();
      return answer;
    },
    (error) => ({ error }),
  );
  const submit = (event: FormEvent<HTMLFormElement>) => (pending ? event.preventDefault() : keepInput(send)(event));

  return (
    <form ref={element} action={send} onSubmit={submit} className={className} aria-busy={pending}>
      {children}
      {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
    </form>
  );
}
