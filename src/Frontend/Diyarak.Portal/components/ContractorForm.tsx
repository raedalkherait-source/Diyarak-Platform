"use client";

import { useShownAnswer } from "@/lib/formErrors";
import { keepInput } from "@/lib/keepInput";
import { createContractor, updateContractor, type ContractorFormState } from "@/app/my/actions";
import { contractorSpecialtyLabels, governorateLabels } from "@/lib/labels";
import { useFormAction } from "@/lib/formAction";
import { readFields } from "@/lib/unsavedEdits";
import { KeepEdits, type EditsHelp } from "@/components/KeepEdits";

/** The signed-in user's contractor profile (GET /api/market/contractor). */
export interface OwnerContractor {
  id: string;
  name: string;
  description: string | null;
  governorate: string;
  district: string | null;
  specialty: string;
  phone: string;
  isPublished: boolean;
  /** Confirmed by a code, or the number of the account (ADR-0195). Only then can the profile be published. */
  isPhoneConfirmed: boolean;
  /** Why moderators took it down, or null (ADR-0194). */
  suspensionReason: string | null;
  /** A draft that waits for moderators before its first publication (ADR-0202). */
  isAwaitingApproval: boolean;
  rejectionReason: string | null;
  /** Whether publishing sends it to moderators first. */
  needsReview: boolean;
  /** When the owner asked for a decision, or null. */
  reviewRequestedAt: string | null;
  version: number;
}

/** Creates the profile, or edits it when `existing` is given. */
export function ContractorForm({ existing, account }: { existing: OwnerContractor | null; account: string }) {
  const saved = {
    ...Object.fromEntries((["name", "description", "governorate", "district", "phone"] as const).map((name) => [name, existing?.[name] ?? ""])),
    specialty: existing?.specialty ?? "GeneralConstruction",
  };
  return (
    <KeepEdits listingId={account} form="contractor" saved={saved} read={readFields}>
      {({ values, onSaved }) => <ProfileFields existing={existing} values={values} onSaved={onSaved} />}
    </KeepEdits>
  );
}

function ProfileFields({ existing, values, onSaved }: { existing: OwnerContractor | null } & Pick<EditsHelp, "values" | "onSaved">) {
  const value = (name: string) => String(values[name] ?? "");
  const action = async (previous: ContractorFormState, form: FormData) => {
    const answer = await (existing ? updateContractor(existing.id, previous, form) : createContractor(previous, form));
    if (answer?.status === "saved") onSaved();
    return answer;
  };
  const [state, formAction, pending] = useFormAction<ContractorFormState>(action, (message) => ({ status: "error", message }));
  const form = useShownAnswer(state);

  return (
    <form ref={form} action={formAction} onSubmit={keepInput(formAction)} className="listing-form">
      {existing ? <input type="hidden" name="version" value={existing.version} /> : null}
      {state.status === "error" && <p className="form-error" role="alert">{state.message}</p>}
      {state.status === "saved" && <p className="form-success" role="status">{state.message}</p>}

      <label className="field">
        الاسم *
        <input name="name" autoComplete="organization" required minLength={2} maxLength={100} defaultValue={value("name")} />
      </label>

      <label className="field">
        الوصف
        <textarea name="description" maxLength={2000} rows={3} defaultValue={value("description")} />
      </label>

      <label className="field">
        المحافظة *
        <select name="governorate" required defaultValue={value("governorate")}>
          <option value="">اختر</option>
          {Object.entries(governorateLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
        </select>
      </label>

      <label className="field">
        المنطقة
        <input name="district" maxLength={100} defaultValue={value("district")} />
      </label>

      <label className="field">
        التخصص *
        <select name="specialty" required defaultValue={value("specialty")}>
          {Object.entries(contractorSpecialtyLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
        </select>
      </label>

      <label className="field">
        رقم الجوال *
        <input name="phone" type="tel" inputMode="tel" autoComplete="tel" enterKeyHint="done" spellCheck={false} required maxLength={20} defaultValue={value("phone")} dir="ltr" aria-describedby="contractor-phone-help" />
      </label>
      <p id="contractor-phone-help" className="notice">رقم حسابك يظهر دون تأكيد. أي رقم آخر نرسل إليه رمزاً لتأكيده قبل نشر الملف.</p>

      <button type="submit" className="button" disabled={pending}>
        {pending ? "جارٍ الحفظ…" : existing ? "حفظ التعديلات" : "إنشاء الملف"}
      </button>
    </form>
  );
}
