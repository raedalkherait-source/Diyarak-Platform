"use client";

import Link from "next/link";
import { AvailableFromField } from "@/components/AvailableFromField";
import { DescriptionField } from "@/components/DescriptionField";
import { KeepEdits, type EditsHelp } from "@/components/KeepEdits";
import { Options } from "@/components/Options";
import { RentPeriodField } from "@/components/RentPeriodField";
import { newPoundHint } from "@/lib/format";
import { useFormPost } from "@/lib/formClient";
import { useShownAnswer } from "@/lib/formErrors";
import { listingFormFailed, listingFormUrl, type ListingFormState } from "@/lib/listingFormStates";
import { publishingRoleLabels, transactionIntentLabels } from "@/lib/labels";
import { isRent, listingEditValues } from "@/lib/listingForm";
import { useSaveFirst } from "@/lib/saveFirst";
import { useChoice } from "@/lib/useChoice";
import type { ManagementListing } from "@/lib/managementApi";

/** Edits offer, headline, price and contact of a listing that is not closed. */
export function EditListingForm({ listing }: { listing: ManagementListing }) {
  return (
    <KeepEdits listingId={listing.listingId} form="edit" saved={listingEditValues(listing)}>
      {(edits) => <ListingForm listing={listing} edits={edits} />}
    </KeepEdits>
  );
}

function ListingForm({ listing, edits }: { listing: ManagementListing; edits: EditsHelp }) {
  const post = useFormPost<ListingFormState>(listingFormUrl(listing.listingId, "edit"), listingFormFailed, {
    onSaved: edits.onSaved,
  });
  const { state, pending, onSubmit } = post;
  const form = useShownAnswer(state);
  const version = useSaveFirst(listing.listingId, "edit", listing.version, form, edits, post);

  const values = state.values ?? edits.values;
  const value = (name: string) => (typeof values[name] === "string" ? (values[name] as string) : "");
  const { chosen: priceMode, field: priceModeField } = useChoice(value("priceMode"));
  const { chosen: intent, field: intentField } = useChoice(value("transactionIntent"));
  const error = (name: string) =>
    state.errors?.[name] ? <span className="field-error">{state.errors[name]}</span> : null;

  return (
    <form ref={form} method="post" action={listingFormUrl(listing.listingId, "edit")} onSubmit={onSubmit} className="listing-form" noValidate>
      <input type="hidden" name="version" value={version} />
      {state.formError ? <p className="form-error" role="alert">{state.formError}</p> : null}
      <div className="form-grid">
        <label className="field">
          نوع العرض
          <select name="transactionIntent" defaultValue={value("transactionIntent")} {...intentField}>
            <Options labels={transactionIntentLabels} placeholder="اختر" />
          </select>
          {error("transactionIntent")}
        </label>
        <label className="field">
          صفتك
          <select name="publishingRole" defaultValue={value("publishingRole")}>
            <Options labels={publishingRoleLabels} placeholder="اختر" />
          </select>
          {error("publishingRole")}
        </label>
        <label className="field wide">
          عنوان الإعلان
          <input name="headline" maxLength={120} defaultValue={value("headline")} />
          {error("headline")}
        </label>
        <AvailableFromField value={value("availableFromDate")} error={error("availableFromDate")} />
        <DescriptionField value={value("description")} error={error("description")} />
      </div>

      <div className="intent-tabs" role="radiogroup" aria-label="طريقة عرض السعر">
        <label>
          <input type="radio" name="priceMode" value="known" defaultChecked={value("priceMode") === "known"} {...priceModeField} />
          <span>سعر محدد</span>
        </label>
        <label>
          <input type="radio" name="priceMode" value="onRequest" defaultChecked={value("priceMode") === "onRequest"} {...priceModeField} />
          <span>عند الاتصال</span>
        </label>
      </div>
      {priceMode === "known" ? (
        <div className="form-grid">
          <label className="field">
            السعر
            <input name="priceAmount" inputMode="decimal" maxLength={20} defaultValue={value("priceAmount")} />
            {error("priceAmount")}
          </label>
          <label className="field">
            العملة
            <select name="priceCurrency" defaultValue={value("priceCurrency") || "USD"}>
              <option value="USD">دولار أمريكي</option>
              <option value="SYP">ليرة سورية جديدة</option>
            </select>
            {error("priceCurrency")}
          </label>
          {isRent(intent) ? <RentPeriodField value={value("rentPeriod")} error={error("rentPeriod")} /> : null}
          <label className="checkbox wide">
            <input type="checkbox" name="priceNegotiable" defaultChecked={value("priceNegotiable") === "on"} /> السعر قابل للتفاوض
          </label>
          <p className="notice wide">{newPoundHint}</p>
        </div>
      ) : null}

      <label className="checkbox">
        <input type="checkbox" name="allowCalls" defaultChecked={value("allowCalls") === "on"} /> السماح بالاتصال الهاتفي
      </label>
      <label className="checkbox">
        <input type="checkbox" name="allowWhatsApp" defaultChecked={value("allowWhatsApp") === "on"} /> السماح بالمراسلة عبر واتساب
      </label>
      <p className="notice">يظهر للزوار رقم التواصل الذي كتبته في <Link className="text-link" href="/my/settings#contact-phone">الإعدادات</Link>.</p>

      <button className="button" type="submit" disabled={pending}>
        {pending ? "جارٍ الحفظ…" : "حفظ التعديلات"}
      </button>
    </form>
  );
}
