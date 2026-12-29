"use client";

import { requestAgencyVerification, saveAgency, type AgencyFormState } from "@/app/my/actions";
import { KeepEdits } from "@/components/KeepEdits";
import { Options } from "@/components/Options";
import type { OwnerAgency } from "@/lib/agency";
import { keepInput } from "@/lib/keepInput";
import { useShownAnswer } from "@/lib/formErrors";
import { governorateLabels } from "@/lib/labels";
import type { FormValues } from "@/lib/listingForm";
import { readFields } from "@/lib/unsavedEdits";
import { useFormAction } from "@/lib/formAction";

export function AgencyProfileForm({ agency, account }: { agency: OwnerAgency | null; account: string }) {
  const saved = Object.fromEntries((["name", "governorate", "city", "description"] as const).map((name) => [name, agency?.[name] ?? ""]));
  return (
    <KeepEdits listingId={account} form="agency" saved={saved} read={readFields}>
      {({ values }) => <ProfileFields agency={agency} values={values} />}
    </KeepEdits>
  );
}

function ProfileFields({ agency, values }: { agency: OwnerAgency | null; values: FormValues }) {
  const [state, action, pending] = useFormAction<AgencyFormState>(
    (previous, form) => saveAgency(agency?.version ?? null, previous, form),
    (message) => ({ status: "error", message }),
  );
  const answered = useShownAnswer(state);
  const value = (name: string) => state.values?.[name] ?? String(values[name] ?? "");

  return (
    <form ref={answered} action={action} onSubmit={keepInput(action)} className="listing-form" noValidate>
      {state.status === "error" ? <p className="form-error" role="alert">{state.message}</p> : null}
      <div className="form-grid">
        <label className="field wide">
          اسم المكتب *
          <input name="name" defaultValue={value("name")} maxLength={80} required />
        </label>
        <label className="field">
          المحافظة
          <select name="governorate" defaultValue={value("governorate")}>
            <Options labels={governorateLabels} placeholder="اختر" />
          </select>
        </label>
        <label className="field">
          المدينة *
          <input name="city" defaultValue={value("city")} maxLength={100} required />
        </label>
        <label className="field wide">
          نبذة عن المكتب
          <textarea name="description" defaultValue={value("description")} maxLength={1000} rows={4} />
        </label>
      </div>
      {agency?.verificationStatus === "Verified" ? (
        <p className="notice">تغيير اسم المكتب يلغي التوثيق ويتطلب طلباً جديداً.</p>
      ) : null}
      {agency?.newNamesWait && !agency.suspensionReason ? (
        <p className="notice">يراجع فريق ديارك كل اسم جديد: إذا غيّرت الاسم لا يظهر المكتب ومشاريعه للزوار حتى الموافقة.</p>
      ) : null}
      <button className="button" type="submit" disabled={pending}>
        {pending ? "جارٍ الحفظ…" : agency ? "حفظ التعديلات" : "إنشاء صفحة المكتب"}
      </button>
    </form>
  );
}

export function VerificationRequestForm({ agency }: { agency: OwnerAgency }) {
  const [state, action, pending] = useFormAction<AgencyFormState>(
    (previous, form) => requestAgencyVerification(agency.version, previous, form),
    (message) => ({ status: "error", message }),
  );
  const answered = useShownAnswer(state);

  return (
    <form ref={answered} action={action} onSubmit={keepInput(action)} className="listing-form" noValidate>
      {state.status === "error" ? <p className="form-error" role="alert">{state.message}</p> : null}
      <label className="field">
        رقم السجل التجاري أو ترخيص المكتب *
        <input name="registrationNumber" maxLength={60} enterKeyHint="done" defaultValue={agency.registrationNumber ?? ""} required spellCheck={false} dir="ltr" autoCapitalize="off" />
      </label>
      <p className="notice">يراجع فريق ديارك الطلب وقد يتواصل معك لطلب صورة عن الترخيص. لا يظهر الرقم للزوار.</p>
      <button className="button" type="submit" disabled={pending}>{pending ? "جارٍ الإرسال…" : "طلب التوثيق"}</button>
    </form>
  );
}
