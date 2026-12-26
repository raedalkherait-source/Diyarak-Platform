"use client";

import { PropertyFields } from "@/components/PropertyFields";
import { useFormPost } from "@/lib/formClient";
import { useShownAnswer } from "@/lib/formErrors";
import { listingFormFailed, listingFormUrl, type ListingFormState } from "@/lib/listingFormStates";
import type { FormValues } from "@/lib/listingForm";
import type { MapConfig } from "@/lib/map";

interface Props {
  listingId: string;
  propertyId: string;
  version: number;
  category: string;
  initialValues: FormValues;
  mapConfig: MapConfig;
}

/** Edits location and property details; fields not shown here are preserved by the form's route. */
export function EditPropertyForm({ listingId, propertyId, version, category, initialValues, mapConfig }: Props) {
  const { state, pending, onSubmit } = useFormPost<ListingFormState>(listingFormUrl(listingId, "property"), listingFormFailed);
  const form = useShownAnswer(state);

  const values = state.values ?? initialValues;
  const value = (name: string) => (typeof values[name] === "string" ? (values[name] as string) : "");
  const selectedFeatures = Array.isArray(values.features) ? values.features : [];
  const error = (name: string) =>
    state.errors?.[name] ? <span className="field-error">{state.errors[name]}</span> : null;

  return (
    <form ref={form} onSubmit={onSubmit} className="listing-form" noValidate>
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
