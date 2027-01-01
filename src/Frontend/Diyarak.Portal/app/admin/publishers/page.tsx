import type { Metadata } from "next";
import Link from "next/link";
import { managementFetch } from "@/lib/managementApi";

export const metadata: Metadata = { title: "حسابات أوقف نشرها", robots: { index: false } };

interface StoppedPublishers {
  items: { userId: string; email: string | null; stoppedAt: string; reason: string }[];
}

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short", timeZone: "Asia/Damascus" });

/** Accounts that may publish nothing (ADR-0310). */
export default async function StoppedPublishersPage() {
  const stopped = await managementFetch<StoppedPublishers>("/api/moderation/publishers/stopped", { allowForbidden: true });
  if (!stopped.ok && stopped.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>حسابات أوقف نشرها</h1>
      <p className="notice">
        لإيقاف حساب افتح أحد إعلاناته أو مكتبه أو ملفه كمقاول، ثم «كل ما نشره».
      </p>
      {!stopped.ok ? <div className="form-error" role="alert">تعذّر تحميل القائمة. حاول مرة أخرى بعد قليل.</div> : null}
      {stopped.ok && stopped.value.items.length === 0 ? <div className="empty">لا يوجد حساب موقوف.</div> : null}
      {stopped.ok && stopped.value.items.length > 0 ? (
        <ul className="my-list" role="list">
          {stopped.value.items.map((item) => (
            <li key={item.userId} className="panel moderation-item">
              <div>
                <h2><Link href={`/admin/publishers/${item.userId}`}><bdi className="address" dir="ltr" translate="no">{item.email ?? "—"}</bdi></Link></h2>
                <p className="notice">منذ <time dateTime={item.stoppedAt}>{dateFormat.format(new Date(item.stoppedAt))}</time></p>
                <p>السبب: {item.reason}</p>
              </div>
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
