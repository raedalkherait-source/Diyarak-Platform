"use client";

import { useActionState } from "react";
import { deleteAccount, type DeleteAccountState } from "@/app/my/actions";

/** Permanently deletes the account after an explicit confirmation. */
export function DeleteAccountForm() {
  const [state, action, pending] = useActionState<DeleteAccountState, FormData>(deleteAccount, {});

  return (
    <section className="panel settings-section" aria-labelledby="delete-account-title">
      <h2 id="delete-account-title">حذف الحساب</h2>
      <p className="notice">
        يحذف هذا حسابك ورقم هاتفك نهائياً، ومعه إعلاناتك وصورها، وعقاراتك، والمفضلة، وعمليات البحث المحفوظة،
        وتقييماتك، وملف المقاول. لا يمكن التراجع عن الحذف. تبقى سجلات الدفع لأغراض المحاسبة دون ربطها بك.
      </p>
      <form action={action} className="delete-account-form">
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
