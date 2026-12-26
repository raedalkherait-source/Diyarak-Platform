"use client";

import { useEffect, useState } from "react";
import { createListing, type CreateListingState } from "@/app/my/actions";
import { Options } from "@/components/Options";
import { PropertyFields } from "@/components/PropertyFields";
import { newId } from "@/lib/newId";
import { keepInput } from "@/lib/keepInput";
import { useShownAnswer } from "@/lib/formErrors";
import type { MapConfig } from "@/lib/map";
import { publishingRoleLabels, transactionIntentLabels } from "@/lib/labels";
import { useFormAction } from "@/lib/formAction";
import { readValues } from "@/lib/listingForm";
import { forgetUnsent, keepUnsent, readUnsent, type UnsentListing } from "@/lib/unsentListing";

/** The ids of what this form will save, the same however often it is sent (ADR-0140). */
const newListingIds = () => ({ propertyId: newId(), listingId: newId() });

/** The form for a new listing. What was typed comes back after a reload or a new sign-in (ADR-0142). */
export function ListingForm({ mapConfig, owner }: { mapConfig: MapConfig; owner: string }) {
  const [start, setStart] = useState<{ round: number; unsent: UnsentListing | null }>({ round: 0, unsent: null });
  useEffect(() => {
    const unsent = readUnsent(owner);
    if (unsent) setStart({ round: 1, unsent });
  }, [owner]);

  const startOver = () => {
    forgetUnsent();
    setStart(({ round }) => ({ round: round + 1, unsent: null }));
  };

  return (
    <>
      {start.unsent ? (
        <div className="panel toolbar" role="status">
          <span>أعدنا ما كتبته في هذا النموذج ولم يُحفظ بعد.</span>
          <button type="button" className="button secondary" onClick={startOver}>ابدأ من جديد</button>
        </div>
      ) : null}
      <NewListingForm key={start.round} mapConfig={mapConfig} owner={owner} unsent={start.unsent} />
    </>
  );
}

function NewListingForm({ mapConfig, owner, unsent }: { mapConfig: MapConfig; owner: string; unsent: UnsentListing | null }) {
  const [ids] = useState(() => unsent?.ids ?? newListingIds());
  const send = (previous: CreateListingState, form: FormData) => {
    for (const [name, id] of Object.entries(ids)) form.set(name, id);
    return createListing(previous, form);
  };
  const [state, action, pending] = useFormAction<CreateListingState>(send, (formError, { values }) => ({ formError, values }));
  const form = useShownAnswer(state);
  const keep = () => {
    if (form.current) keepUnsent({ owner, ids, values: readValues(new FormData(form.current)) });
  };
  const given = state.values ?? unsent?.values;
  const values = given ?? {};
  const value = (name: string) => (typeof values[name] === "string" ? (values[name] as string) : "");
  const [category, setCategory] = useState(value("category"));
  const [priceMode, setPriceMode] = useState(value("priceMode") || "known");
  const selectedFeatures = Array.isArray(values.features) ? values.features : [];

  const error = (name: string) =>
    state.errors?.[name] ? <span className="field-error">{state.errors[name]}</span> : null;

  return (
    <form ref={form} action={action} onSubmit={keepInput(action)} onChange={keep} onClick={() => setTimeout(keep)} className="listing-form" noValidate>
      {state.formError ? <p className="form-error" role="alert">{state.formError}</p> : null}

      <fieldset className="panel">
        <legend>العرض</legend>
        <div className="form-grid">
          <label className="field">
            نوع العرض *
            <select name="transactionIntent" defaultValue={value("transactionIntent")} required>
              <Options labels={transactionIntentLabels} placeholder="اختر" />
            </select>
            {error("transactionIntent")}
          </label>
          <label className="field">
            صفتك *
            <select name="publishingRole" defaultValue={value("publishingRole") || "Owner"} required>
              <Options labels={publishingRoleLabels} placeholder="اختر" />
            </select>
            {error("publishingRole")}
          </label>
          <label className="field wide">
            عنوان الإعلان *
            <input name="headline" defaultValue={value("headline")} maxLength={120} placeholder="مثال: شقة سوبر ديلوكس في المزة مع إطلالة" required />
            {error("headline")}
          </label>
        </div>
      </fieldset>

      <PropertyFields
        value={value}
        error={error}
        selectedFeatures={selectedFeatures}
        category={category}
        onCategoryChange={setCategory}
        mapConfig={mapConfig}
      />

      <fieldset className="panel">
        <legend>السعر</legend>
        <div className="intent-tabs" role="radiogroup" aria-label="طريقة عرض السعر">
          <label>
            <input type="radio" name="priceMode" value="known" checked={priceMode === "known"} onChange={() => setPriceMode("known")} />
            <span>سعر محدد</span>
          </label>
          <label>
            <input type="radio" name="priceMode" value="onRequest" checked={priceMode === "onRequest"} onChange={() => setPriceMode("onRequest")} />
            <span>عند الاتصال</span>
          </label>
        </div>
        {priceMode === "known" ? (
          <div className="form-grid">
            <label className="field">
              السعر *
              <input name="priceAmount" inputMode="decimal" maxLength={20} defaultValue={value("priceAmount")} />
              {error("priceAmount")}
            </label>
            <label className="field">
              العملة
              <select name="priceCurrency" defaultValue={value("priceCurrency") || "USD"}>
                <option value="USD">دولار أمريكي</option>
                <option value="SYP">ليرة سورية</option>
              </select>
              {error("priceCurrency")}
            </label>
          </div>
        ) : null}
      </fieldset>

      <fieldset className="panel">
        <legend>التواصل</legend>
        <p className="notice">يظهر للزوار رقمك الموثّق الذي سجّلت الدخول به، فقط عند ضغطهم على زر إظهار الرقم.</p>
        <label className="checkbox">
          <input type="checkbox" name="allowCalls" defaultChecked={value("allowCalls") === "on" || !given} /> السماح بالاتصال الهاتفي
        </label>
        <label className="checkbox">
          <input type="checkbox" name="allowWhatsApp" defaultChecked={value("allowWhatsApp") === "on" || !given} /> السماح بالمراسلة عبر واتساب
        </label>
      </fieldset>

      <button className="button" type="submit" disabled={pending}>
        {pending ? "جارٍ الحفظ…" : "حفظ كمسودة والمتابعة لإضافة الصور"}
      </button>
    </form>
  );
}
