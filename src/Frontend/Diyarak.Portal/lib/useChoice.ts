import { useCallback, useState, type ChangeEvent } from "react";

type Field = HTMLInputElement | HTMLSelectElement;

/**
 * A field that other parts of the page depend on. On a slow line somebody chooses before React has the page, which
 * then hears of no change: this reads what the field holds at that moment (ADR-0232). The field gets a defaultValue
 * and never a value, so that what is shown is what is sent. Radio buttons share one choice.
 */
export function useChoice(initial: string) {
  const [chosen, choose] = useState(initial);
  const ref = useCallback((field: Field | null) => {
    if (field && (field.type !== "radio" || (field as HTMLInputElement).checked)) choose(field.value);
  }, []);
  const onChange = useCallback((event: ChangeEvent<Field>) => choose(event.target.value), []);
  return { chosen, field: { ref, onChange } };
}

export type ChoiceField = ReturnType<typeof useChoice>["field"];
