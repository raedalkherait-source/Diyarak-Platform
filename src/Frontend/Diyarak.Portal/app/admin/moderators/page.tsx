import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { addModerator, removeModerator } from "./actions";
import { managementFetch } from "@/lib/managementApi";
import { moderatorNotice, type ModeratorList } from "@/lib/moderators";
import { firstParams } from "@/lib/pageParams";

export const metadata: Metadata = { title: "المشرفون", robots: { index: false } };

type Props = { searchParams: Promise<{ result?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium" });

export default async function ModeratorsPage({ searchParams }: Props) {
  const { result } = await firstParams(searchParams);
  const list = await managementFetch<ModeratorList>("/api/moderation/moderators/", { allowForbidden: true });

  if (!list.ok && list.status === 403) {
    return (
      <div className="container section">
        <div className="empty">إدارة المشرفين لمديري المنصة فقط.</div>
      </div>
    );
  }

  const notice = moderatorNotice(result);

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>المشرفون</h1>
      <p className="notice">
        المشرف يراجع الإعلانات والتقييمات والمكاتب والمدفوعات. مديرو المنصة وحدهم يضيفون المشرفين ويزيلونهم، وكل إضافة
        وإزالة تظهر في <Link href="/admin/log">سجل المراجعة</Link>.
      </p>

      {notice ? (
        <p className={notice.ok ? "success" : "form-error"} role={notice.ok ? "status" : "alert"}>{notice.text}</p>
      ) : null}

      <section>
        <h2>إضافة مشرف</h2>
        <ActionForm action={addModerator} className="panel toolbar">
          <label className="field">
            البريد الإلكتروني{" "}
            <input name="email" type="email" inputMode="email" dir="ltr" required maxLength={254} placeholder="name@example.com" autoComplete="off" autoCapitalize="off" />
          </label>
          <button className="button" type="submit">إضافة</button>
        </ActionForm>
        <p className="notice">يجب أن يكون صاحب البريد قد سجّل الدخول إلى ديارك مرة واحدة على الأقل. تنتهي صلاحيته إذا حذف حسابه.</p>
      </section>

      {!list.ok ? <div className="form-error" role="alert">تعذّر تحميل المشرفين. حاول مرة أخرى بعد قليل.</div> : null}

      {list.ok ? (
        <>
          <section>
            <h2>المشرفون المضافون ({list.value.added.length})</h2>
            {list.value.added.length === 0 ? <div className="empty">لم يُضف مشرفون من هنا بعد.</div> : null}
            {list.value.added.length > 0 ? (
              <ul className="my-list" role="list">
                {list.value.added.map((moderator) => (
                  <li key={moderator.userId} className="panel moderation-item">
                    <div>
                      <h3 className="address" dir="ltr" translate="no">{moderator.email ?? "—"}</h3>
                      <p className="notice">
                        أُضيف <time dateTime={moderator.addedAt}>{dateFormat.format(new Date(moderator.addedAt))}</time>
                      </p>
                    </div>
                    <ActionForm action={removeModerator.bind(null, moderator.userId)} className="toolbar">
                      <label>
                        <input type="checkbox" name="confirm" required /> تأكيد الإزالة
                      </label>
                      <button className="button secondary danger" type="submit">إزالة</button>
                    </ActionForm>
                  </li>
                ))}
              </ul>
            ) : null}
          </section>

          <section>
            <h2>مديرو المنصة ({list.value.configured.length})</h2>
            <p className="notice">أرقامهم في إعدادات الخادم، ولا تتغير إلا هناك.</p>
            {list.value.configured.length > 0 ? (
              <ul className="my-list" role="list">
                {list.value.configured.map((email) => (
                  <li key={email} className="panel">
                    <strong className="address" dir="ltr" translate="no">{email}</strong>
                  </li>
                ))}
              </ul>
            ) : null}
          </section>
        </>
      ) : null}
    </div>
  );
}
