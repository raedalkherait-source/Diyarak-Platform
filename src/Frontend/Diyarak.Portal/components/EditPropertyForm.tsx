"use client";

import { useEffect, useRef, useState } from "react";
import { KeepEdits, type EditsHelp } from "@/components/KeepEdits";
import { PropertyFields } from "@/components/PropertyFields";
import { loadPage, useFormPost } from "@/lib/formClient";
import { useShownAnswer } from "@/lib/formErrors";
import { listingFormFailed, listingFormUrl, type ListingFormState } from "@/lib/listingFormStates";
import type { FormValues } from "@/lib/listingForm";
import type { MapConfig } from "@/lib/map";
import { offerSave, type SaveResult } from "@/lib/unsavedEdits";

interface Props {
  listingId: string;
  propertyId: string;
  version: number;
  category: string;
  initialValues: FormValues;
  mapConfig: MapConfig;
}

/** Edits location and property details; fields not shown here are preserved by the form's route. */
export function EditPropertyForm(props: Props) {
  return (
    <KeepEdits listingId={props.listingId} form="property" saved={props.initialValues}>
      {(edits) => <PropertyForm {...props} edits={edits} />}
    </KeepEdits>
  );
}

function PropertyForm({ listingId, propertyId, version: shownVersion, category, mapConfig, edits }: Props & { edits: EditsHelp }) {
  const { state, pending, onSubmit, send, finish } = useFormPost<ListingFormState>(listingFormUrl(listingId, "property"), listingFormFailed, {
    onSaved: edits.onSaved,
  });
  const form = useShownAnswer(state);
  const [version, setVersion] = useState(shownVersion);

  async function saveFirst(): Promise<SaveResult> {
    if (pending) return "refused";
    if (!form.current || !edits.changed()) return "saved";
    const page = await send(new FormData(form.current));
    if (!page) return "refused";
    if (!page.saved || page.version === undefined) {
      loadPage(page.location);
      return "leaving";
    }
    // The listing may still be refused, and the form then saves again.
    setVersion(page.version);
    finish();
    return "saved";
  }
  const save = useRef(saveFirst);
  save.current = saveFirst;
  useEffect(() => offerSave(listingId, () => save.current()), [listingId]);

  const values = state.values ?? edits.values;
  const value = (name: string) => (typeof values[name] === "string" ? (values[name] as string) : "");
  const selectedFeatures = Array.isArray(values.features) ? values.features : [];
  const error = (name: string) =>
    state.errors?.[name] ? <span className="field-error">{state.errors[name]}</span> : null;

  return (
    <form ref={form} method="post" action={listingFormUrl(listingId, "property")} onSubmit={onSubmit} className="listing-form" noValidate>
      <input type="hidden" name="propertyId" value={propertyId} />
      <input type="hidden" name="version" value={version} />
      {state.formError ? <p className="form-error" role="alert">{state.formError}</p> : null}
      <PropertyFields value={value} error={error} selectedFeatures={selectedFeatures} category={category} mapConfig={mapConfig} />
      <button className="button" type="submit" disabled={pending}>
        {pending ? "جارٍ الحفظ…" : "حفظ تفاصيل العقار"}
      </button>
    </form>
  );
}
