"use client";

import { useEffect, useLayoutEffect, useRef, useState } from "react";
import Link from "next/link";
import { createListing, savedHeadline, type CreateListingState } from "@/app/my/actions";
import { AvailableFromField } from "@/components/AvailableFromField";
import { DescriptionField } from "@/components/DescriptionField";
import { Options } from "@/components/Options";
import { RentPeriodField } from "@/components/RentPeriodField";
import { PropertyFields } from "@/components/PropertyFields";
import { newId } from "@/lib/newId";
import { keepInput } from "@/lib/keepInput";
import { useShownAnswer } from "@/lib/formErrors";
import type { MapConfig } from "@/lib/map";
import { publishingRoleLabels, transactionIntentLabels } from "@/lib/labels";
import { newPoundHint } from "@/lib/format";
import { useFormAction } from "@/lib/formAction";
import { isRent, readValues, type FormValues } from "@/lib/listingForm";
import { forgetUnsent, keepUnsent, mayBeSaved, readUnsent, unsentWasAnswered, type UnsentListing } from "@/lib/unsentListing";
import { useChoice } from "@/lib/useChoice";

/** The ids of what this form will save, the same however often it is sent (ADR-0140). */
const newListingIds = () => ({ propertyId: newId(), listingId: newId() });

/** A listing of the same publisher that the new one starts from (ADR-0241). */
export interface LikeListing {
  headline: string;
  values: FormValues;
}

/** The form for a new listing. What was typed comes back after a reload or a new sign-in (ADR-0142). */
export function ListingForm({ mapConfig, owner, contactPhone, like }: { mapConfig: MapConfig; owner: string; contactPhone: string | null; like: LikeListing | null }) {
  const [start, setStart] = useState<{ round: number; unsent: UnsentListing | null }>({ round: 0, unsent: null });
  const [saved, setSaved] = useState<{ id: string; headline: string } | null>(null);
  const [checking, setChecking] = useState(false);
  // Before anything is typed: a later step could put back what was there a moment ago.
  useLayoutEffect(() => {
    const unsent = readUnsent(owner);
    if (!unsent) return;
    setStart({ round: 1, unsent });
    if (!mayBeSaved(unsent)) return;
    let here = true;
    setChecking(true);
    // Without a connection the form is still there to read and to correct.
    const longEnough = setTimeout(() => setChecking(false), 10_000);
    savedHeadline(unsent.ids.listingId).then((headline) => {
      // Typing over a saved listing would replace it. Whoever has changed something means the same listing.
      if (!here || !headline || !mayBeSaved(readUnsent(owner))) return;
      forgetUnsent();
      setSaved({ id: unsent.ids.listingId, headline });
      setStart({ round: 2, unsent: null });
    }, () => undefined).finally(() => { if (here) setChecking(false); });
    return () => {
      here = false;
      clearTimeout(longEnough);
    };
  }, [owner]);

  const startOver = () => {
    forgetUnsent();
    setStart(({ round }) => ({ round: round + 1, unsent: null }));
  };

  return (
    <>
      {saved ? (
        <div className="panel toolbar" role="status">
          <span>إعلانك السابق «{saved.headline}» محفوظ. هذا النموذج لإعلان جديد.</span>
          <Link className="button secondary" href={`/my/listings/${saved.id}`}>افتح الإعلان المحفوظ</Link>
        </div>
      ) : null}
      {checking ? <p className="panel" role="status">نتحقق هل حُفظ إعلانك السابق…</p> : start.unsent ? (
        <div className="panel toolbar" role="status">
          <span>أعدنا ما كتبته في هذا النموذج ولم يُحفظ بعد.</span>
          <button type="button" className="button secondary" onClick={startOver}>{like ? `ابدأ من بيانات «${like.headline}»` : "ابدأ من جديد"}</button>
        </div>
      ) : like ? (
        <p className="panel" role="status">
          نسخنا بيانات إعلانك «{like.headline}» من دون صوره. اكتب عنواناً جديداً، وعدّل ما يختلف، كالسعر والطابق والوصف.
        </p>
      ) : null}
      <div inert={checking}>
        <NewListingForm key={start.round} mapConfig={mapConfig} owner={owner} contactPhone={contactPhone} unsent={start.unsent} like={like} />
      </div>
    </>
  );
}

function NewListingForm({ mapConfig, owner, contactPhone, unsent, like }: { mapConfig: MapConfig; owner: string; contactPhone: string | null; unsent: UnsentListing | null; like: LikeListing | null }) {
  const [ids] = useState(() => unsent?.ids ?? newListingIds());
  const send = async (previous: CreateListingState, form: FormData) => {
    keepUnsent({ owner, ids, values: readValues(form) }, true);
    for (const [name, id] of Object.entries(ids)) form.set(name, id);
    const answer = await createListing(previous, form);
    // Nothing comes back when it was saved and its page is on the way.
    if (answer?.errors || answer?.formError) unsentWasAnswered();
    return answer;
  };
  const [state, action, pending] = useFormAction<CreateListingState>(send, (formError, { values }) => ({ formError, values }));
  const form = useShownAnswer(state);
  // Copied is not typed: only with a change does it come back in the next empty form.
  const copied = useRef("");
  useEffect(() => {
    if (like && !unsent && form.current) copied.current = JSON.stringify(readValues(new FormData(form.current)));
  }, [like, unsent, form]);
  const keep = () => {
    if (!form.current) return;
    const typed = readValues(new FormData(form.current));
    if (JSON.stringify(typed) !== copied.current) keepUnsent({ owner, ids, values: typed });
  };
  const given = state.values ?? unsent?.values ?? like?.values;
  const values = given ?? {};
  const value = (name: string) => (typeof values[name] === "string" ? (values[name] as string) : "");
  const { chosen: category, field: categoryField } = useChoice(value("category"));
  const { chosen: priceMode, field: priceModeField } = useChoice(value("priceMode") || "known");
  const { chosen: intent, field: intentField } = useChoice(value("transactionIntent"));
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
            <select name="transactionIntent" defaultValue={value("transactionIntent")} {...intentField} required>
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
          <AvailableFromField value={value("availableFromDate")} error={error("availableFromDate")} />
          <DescriptionField value={value("description")} error={error("description")} />
        </div>
      </fieldset>

      <PropertyFields
        value={value}
        error={error}
        selectedFeatures={selectedFeatures}
        category={category}
        categoryField={categoryField}
        mapConfig={mapConfig}
      />

      <fieldset className="panel">
        <legend>السعر</legend>
        <div className="intent-tabs" role="radiogroup" aria-label="طريقة عرض السعر">
          <label>
            <input type="radio" name="priceMode" value="known" defaultChecked={(value("priceMode") || "known") === "known"} {...priceModeField} />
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
              السعر *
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
      </fieldset>

      <fieldset className="panel">
        <legend>التواصل</legend>
        <label className="checkbox">
          <input type="checkbox" name="allowCalls" defaultChecked={value("allowCalls") === "on" || !given} /> السماح بالاتصال الهاتفي
        </label>
        <label className="checkbox">
          <input type="checkbox" name="allowWhatsApp" defaultChecked={value("allowWhatsApp") === "on" || !given} /> السماح بالمراسلة عبر واتساب
        </label>
        <label className="field">
          رقم التواصل
          <input name="contactPhone" type="tel" inputMode="tel" autoComplete="tel" spellCheck={false} dir="ltr" maxLength={30} placeholder="09xx xxx xxx" defaultValue={value("contactPhone") || (contactPhone ?? "")} aria-describedby="contact-phone-help" />
          {error("contactPhone")}
        </label>
        <p id="contact-phone-help" className="notice">
          يظهر للزوار فقط عند ضغطهم على زر إظهار الرقم. الرقم واحد في كل إعلاناتك، فتغييره هنا يغيّره فيها كلها. راجعه جيداً، فنحن لا نتحقق منه.
        </p>
      </fieldset>

      <button className="button" type="submit" disabled={pending}>
        {pending ? "جارٍ الحفظ…" : "حفظ كمسودة والمتابعة لإضافة الصور"}
      </button>
    </form>
  );
}
