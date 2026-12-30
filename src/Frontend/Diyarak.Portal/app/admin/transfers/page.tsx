import type { Metadata } from "next";
import Link from "next/link";
import { startTransfer, stopTransfer } from "./actions";
import { ActionForm } from "@/components/ActionForm";
import { managementFetch } from "@/lib/managementApi";
import { firstParams } from "@/lib/pageParams";

export const metadata: Metadata = { title: "نقل الحسابات", robots: { index: false } };

interface Transfers {
  items: { userId: string; oldEmail: string | null; newEmail: string; requestedAt: string; readyAt: string; expiresAt: string }[];
}

type Props = { searchParams: Promise<{ result?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short", timeZone: "Asia/Damascus" });
const results: Record<string, string> = {
  started: "بدأ النقل، وأرسلنا تنبيهاً إلى البريد القديم. أخبر صاحب الطلب أن يدخل بالبريد الجديد بعد أسبوع.",
  stopped: "توقف النقل، وبقي الحساب على بريده.",
};

/** Accounts of people who lost their number and every device, for administrators (ADR-0270). */
export default async function TransfersPage({ searchParams }: Props) {
  const { result } = await firstParams(searchParams);
  const transfers = await managementFetch<Transfers>("/api/moderation/transfers/", { allowForbidden: true });

  if (!transfers.ok && transfers.status === 403) {
    return (
      <div className="container section">
        <div className="empty">نقل الحسابات لمديري المنصة فقط.</div>
      </div>
    );
  }

  const done = result && Object.hasOwn(results, result) ? results[result] : null;

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>نقل الحسابات</h1>
      <p className="notice">
        لمن فقد بريده القديم ولم يبق له جهاز داخل حسابه. من بقي له جهاز ينقل حسابه بنفسه من الإعدادات.
      </p>
      <ul className="notice">
        <li>تأكد أولاً أن الحساب له: اسأله عما لا يراه الزوار، مثل إعلان لم يُنشر أو عمليات البحث المحفوظة، واتصل برقم التواصل في إعلاناته إن كان له رقم.</li>
        <li>نرسل تنبيهاً إلى البريد القديم، ثم ننتظر أسبوعاً. إن استخدم أحد الحساب قبل أن يتم النقل توقف وحده.</li>
        <li>بعد الأسبوع يفتح البريد الجديد الحساب عند أول دخول به، خلال شهر من بدء النقل.</li>
      </ul>

      {done ? <p className="success" role="status">{done}</p> : null}

      <section>
        <h2>نقل جديد</h2>
        <ActionForm action={startTransfer} className="panel danger-confirm-form">
          <label className="field">
            البريد القديم
            <input name="oldEmail" type="email" inputMode="email" dir="ltr" required maxLength={254} placeholder="name@example.com" autoComplete="off" autoCapitalize="off" />
          </label>
          <label className="field">
            البريد الجديد
            <input name="newEmail" type="email" inputMode="email" dir="ltr" required maxLength={254} placeholder="name@example.com" autoComplete="off" autoCapitalize="off" />
          </label>
          <label className="field">
            كيف تأكدت أن الحساب له؟ يبقى هذا في سجل المراجعة.
            <textarea name="reason" rows={3} required minLength={10} maxLength={500} />
          </label>
          <button className="button" type="submit">ابدأ النقل</button>
        </ActionForm>
      </section>

      <section>
        <h2>تنتظر الآن</h2>
        {!transfers.ok ? <div className="form-error" role="alert">تعذّر تحميل القائمة. حاول مرة أخرى بعد قليل.</div> : null}
        {transfers.ok && transfers.value.items.length === 0 ? <div className="empty">لا ينتظر أي حساب.</div> : null}
        {transfers.ok && transfers.value.items.length > 0 ? (
          <ul className="my-list" role="list">
            {transfers.value.items.map((transfer) => (
              <li key={transfer.userId} className="panel moderation-item">
                <div>
                  <h3>
                    من <bdi className="address" dir="ltr" translate="no">{transfer.oldEmail ?? "—"}</bdi> إلى <bdi className="address" dir="ltr" translate="no">{transfer.newEmail}</bdi>
                  </h3>
                  <p className="notice">
                    يفتح البريد الجديد الحساب من <time dateTime={transfer.readyAt}>{dateFormat.format(new Date(transfer.readyAt))}</time> إلى{" "}
                    <time dateTime={transfer.expiresAt}>{dateFormat.format(new Date(transfer.expiresAt))}</time>
                  </p>
                </div>
                <ActionForm action={stopTransfer.bind(null, transfer.userId)}>
                  <button className="button secondary danger" type="submit">أوقف النقل</button>
                </ActionForm>
              </li>
            ))}
          </ul>
        ) : null}
      </section>
    </div>
  );
}
