"use client";

import { deleteAccount, type DeleteAccountState } from "@/app/my/actions";
import { useFormAction } from "@/lib/formAction";

/** Permanently deletes the account after an explicit confirmation. */
export function DeleteAccountForm() {
  const [state, action, pending] = useFormAction<DeleteAccountState>(deleteAccount, (error) => ({ error }));

  return (
    <section className="panel settings-section" aria-labelledby="delete-account-title">
      <h2 id="delete-account-title">حذف الحساب</h2>
      <p className="notice">
        يحذف هذا حسابك وبريدك ورقم تواصلك نهائياً، ومعه إعلاناتك وصورها، وعقاراتك، والمفضلة، وعمليات البحث المحفوظة،
        وتقييماتك، وملف المقاول. ونمسح من هذا المتصفح ملاحظاتك وآخر ما بحثت عنه وفتحته. لا يمكن التراجع عن الحذف. تبقى سجلات الدفع لأغراض المحاسبة دون ربطها بك.
      </p>
      <form action={action} className="danger-confirm-form">
        <label className="checkbox-field">
          <input type="checkbox" name="confirm" value="yes" required />
          أفهم أن حذف الحساب نهائي
        </label>
        {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
        <button type="submit" className="button secondary danger" disabled={pending}>
          {pending ? "جارٍ الحذف…" : "احذف حسابي نهائياً"}
        </button>
      </form>
    </section>
  );
}
