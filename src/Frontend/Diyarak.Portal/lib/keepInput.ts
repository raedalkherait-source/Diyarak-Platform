import { startTransition, type FormEvent } from "react";

/**
 * Submits a form to its action without the reset that React does afterwards, so that what somebody
 * typed is still there next to the error (ADR-0127). Without JavaScript the form posts as usual.
 */
export function keepInput(action: (form: FormData) => void) {
  return (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const pressed = (event.nativeEvent as SubmitEvent).submitter as HTMLButtonElement | null;
    if (pressed?.name) form.append(pressed.name, pressed.value);
    startTransition(() => action(form));
  };
}
