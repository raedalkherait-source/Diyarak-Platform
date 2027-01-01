import type { Metadata } from "next";
import Link from "next/link";
import { label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import {
  moderationLogActionLabels,
  moderationLogPage,
  moderationLogSubjectHref,
  moderationLogSubjectLabels,
  parseModerationDetails,
  shortenId,
} from "@/lib/moderation";
import { firstParams } from "@/lib/pageParams";

export const metadata: Metadata = { title: "سجل المراجعة", robots: { index: false } };

interface ModerationLogItem {
  id: string;
  occurredAt: string;
  moderatorEmail: string | null;
  action: string;
  subjectType: string;
  subjectId: string;
  note: string | null;
  details: string | null;
  /** For a moderator added or removed: their address, or null once their account is deleted. */
  subjectEmail: string | null;
}

interface ModerationLogResponse {
  items: ModerationLogItem[];
  page: number;
  hasMore: boolean;
}

type Props = { searchParams: Promise<{ page?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

export default async function ModerationLogPage({ searchParams }: Props) {
  const current = moderationLogPage((await firstParams(searchParams)).page);
  const log = await managementFetch<ModerationLogResponse>(`/api/moderation/log?page=${current}`, { allowForbidden: true });

  if (!log.ok && log.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>سجل المراجعة</h1>
      <p className="notice">كل قرار يتخذه فريق المراجعة: من اتخذه ومتى وعلى ماذا. الأحدث أولاً.</p>

      {!log.ok ? <div className="form-error" role="alert">تعذّر تحميل السجل. حاول مرة أخرى بعد قليل.</div> : null}
      {log.ok && log.value.items.length === 0 ? <div className="empty">لا توجد قرارات مسجلة بعد.</div> : null}

      {log.ok && log.value.items.length > 0 ? (
        <ol className="my-list" role="list">
          {log.value.items.map((item) => {
            const href = moderationLogSubjectHref(item.subjectType, item.subjectId);
            const subject = label(moderationLogSubjectLabels, item.subjectType);
            const details = parseModerationDetails(item.details);
            return (
              <li key={item.id} className="panel moderation-log-item">
                <div className="moderation-log-head">
                  <strong>{label(moderationLogActionLabels, item.action)}</strong>
                  <time dateTime={item.occurredAt} className="notice">{dateFormat.format(new Date(item.occurredAt))}</time>
                </div>
                <p className="notice">
                  {href ? (
                    <Link href={href} target="_blank" rel="noopener noreferrer">{subject}</Link>
                  ) : item.subjectType === "moderator" || item.subjectType === "account" ? (
                    <>{subject} {!item.subjectEmail ? "(حساب محذوف)" : item.action.startsWith("publishing") ? (
                      <Link href={`/admin/publishers/${item.subjectId}`}><bdi className="address" dir="ltr" translate="no">{item.subjectEmail}</bdi></Link>
                    ) : <bdi className="address" dir="ltr" translate="no">{item.subjectEmail}</bdi>}</>
                  ) : (
                    <>{subject} <span dir="ltr" translate="no" title={item.subjectId}>{shortenId(item.subjectId)}</span></>
                  )}
                  {" · "}
                  {item.moderatorEmail ? (
                    <>بواسطة <bdi className="address" dir="ltr" translate="no">{item.moderatorEmail}</bdi></>
                  ) : (
                    "بواسطة حساب محذوف"
                  )}
                </p>
                {item.note ? <p className="moderation-log-note">{item.note}</p> : null}
                {details.length > 0 ? (
                  <dl className="moderation-log-details">
                    {details.map((detail) => (
                      <div key={detail.key}>
                        <dt>{detail.label}</dt>
                        <dd dir="auto" translate="no" title={detail.value}>{shortenId(detail.value)}</dd>
                      </div>
                    ))}
                  </dl>
                ) : null}
              </li>
            );
          })}
        </ol>
      ) : null}

      {log.ok ? (
        <nav className="pagination" aria-label="الصفحات">
          {current > 1 ? <Link className="button secondary" href={`/admin/log?page=${current - 1}`}>→ الأحدث</Link> : null}
          {log.value.hasMore ? <Link className="button secondary" href={`/admin/log?page=${current + 1}`}>الأقدم ←</Link> : null}
        </nav>
      ) : null}
    </div>
  );
}
