import { useEffect, useRef, useState, type RefObject } from "react";
import type { EditsHelp } from "@/components/KeepEdits";
import { loadPage, type useFormPost } from "@/lib/formClient";
import type { ListingFormState } from "@/lib/listingFormStates";
import { offerSave, type EditForm, type SaveResult } from "@/lib/unsavedEdits";

/**
 * Lets the publish button save what is typed in one of the forms below it (ADR-0157). Returns the version
 * that the form was last saved as: publishing may still be refused, and the form then saves again.
 */
export function useSaveFirst(
  listingId: string,
  kind: EditForm,
  shownVersion: number,
  form: RefObject<HTMLFormElement | null>,
  edits: EditsHelp,
  { pending, send, finish }: Pick<ReturnType<typeof useFormPost<ListingFormState>>, "pending" | "send" | "finish">,
): number {
  const [version, setVersion] = useState(shownVersion);

  async function saveFirst(): Promise<SaveResult> {
    if (pending) return { result: "refused" };
    if (!form.current || !edits.changed()) return { result: "saved" };
    const page = await send(new FormData(form.current));
    if (!page) return { result: "refused" };
    if (!page.saved || page.version === undefined) {
      loadPage(page.location);
      return { result: "leaving" };
    }
    setVersion(page.version);
    finish();
    return { result: "saved", version: page.version };
  }
  const save = useRef(saveFirst);
  save.current = saveFirst;
  useEffect(() => offerSave(listingId, kind, () => save.current()), [listingId, kind]);

  return version;
}
