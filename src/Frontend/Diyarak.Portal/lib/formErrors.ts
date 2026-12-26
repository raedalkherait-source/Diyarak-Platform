import { useEffect, useRef, type RefObject } from "react";

const controls = "input:not([type=hidden]), select, textarea";

/**
 * Brings people to what a form answered (ADR-0138): the first wrong field, or else the message. On a
 * phone both can be several screens above the button. Marks every wrong field for screen readers,
 * which read the error with it, because it stands in the field's label.
 *
 * @returns Takes the marks away again.
 */
export function showAnswer(form: HTMLElement): () => void {
  const errors = [...form.querySelectorAll<HTMLElement>(".field-error")];
  const fields = errors.map((error) => error.closest("label")?.querySelector<HTMLElement>(controls) ?? null);
  for (const field of fields) field?.setAttribute("aria-invalid", "true");

  const target = fields[0] ?? errors[0] ?? form.querySelector<HTMLElement>(".form-error, .form-success");
  if (target) {
    if (target !== fields[0]) target.tabIndex = -1;
    // Not at the edge, where the page's header would cover it.
    target.scrollIntoView({ block: "center" });
    target.focus({ preventScroll: true });
  }

  return () => {
    for (const field of fields) field?.removeAttribute("aria-invalid");
  };
}

/** For the form that shows the errors in state: call it with each new state. */
export function useShownAnswer(state: object): RefObject<HTMLFormElement | null> {
  const form = useRef<HTMLFormElement>(null);

  useEffect(() => (form.current ? showAnswer(form.current) : undefined), [state]);

  return form;
}
