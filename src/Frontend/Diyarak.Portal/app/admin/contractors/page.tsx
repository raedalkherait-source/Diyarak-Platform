import type { Metadata } from "next";
import Link from "next/link";
import { moderateContractor } from "../actions";
import { ActionForm } from "@/components/ActionForm";
import { ProfileChangesPanel } from "@/components/ProfileChangesPanel";
import { contractorTelHref } from "@/lib/contact";
import { contractorSpecialtyLabels, governorateLabels, label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { moderationLogPage, contractorReportReasonLabels } from "@/lib/moderation";
import { firstParams } from "@/lib/pageParams";
import { photoGridSizes, previewSources } from "@/lib/photoPreview";
import type { ProfileChanges } from "@/lib/profileChanges";
import { reportCountText } from "@/lib/reviewReports";

export const metadata: Metadata = { title: "مراجعة المقاولين", robots: { index: false } };

interface ModerationContractor {
  contractorId: string;
  ownerUserId: string;
  name: string;
  description: string | null;
  governorate: string;
  district: string | null;
  specialty: string;
  phone: string;
  isPublished: boolean;
  suspensionReason: string | null;
  /** A draft that waits for its first publication (ADR-0202). */
  isAwaitingApproval: boolean;
  reviewRequestedAt: string | null;
  createdAt: string;
  /** What its owner changed after publication (ADR-0208). */
  changes: ProfileChanges | null;
  photoIds: string[];
  /** Other contractors with the same photos, and stopped accounts that had them (ADR-0327). */
  photoCopies: { contractorId: string; name: string; isPublished: boolean; photos: number }[];
  stoppedPhotos: { userId: string; email: string | null }[];
  reportCount: number;
  reports: { reportId: string; reason: string; comment: string | null; createdAt: string }[];
}

type Contractors = { items: ModerationContractor[]; hasMore: boolean };

type Props = { searchParams: Promise<{ page?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

function ContractorItem({ contractor }: { contractor: ModerationContractor }) {
  const decide = moderateContractor.bind(null, contractor.contractorId);
  return (
    <li className="panel moderation-item">
      <div>
        <h3>{contractor.isPublished ? <Link href={`/contractors/${contractor.contractorId}`} target="_blank" rel="noopener noreferrer">{contractor.name}</Link> : contractor.name}</h3>
        <p className="notice">
          {label(contractorSpecialtyLabels, contractor.specialty)}
          {" · "}{[label(governorateLabels, contractor.governorate), contractor.district].filter(Boolean).join(" — ")}
          {" · "}<a href={contractorTelHref(contractor.phone)} dir="ltr" translate="no">{contractor.phone}</a>
          {" · "}<time dateTime={contractor.createdAt}>{dateFormat.format(new Date(contractor.createdAt))}</time>
          {" · "}<Link href={`/admin/publishers/${contractor.ownerUserId}`}>كل ما نشره الحساب</Link>
        </p>
        {contractor.suspensionReason ? <p className="warning">السبب: {contractor.suspensionReason}</p> : null}
        {contractor.reviewRequestedAt ? (
          <p><strong>{contractor.isAwaitingApproval ? "أُرسل للموافقة على نشره" : "طلب المقاول المراجعة"}</strong> · <time dateTime={contractor.reviewRequestedAt}>{dateFormat.format(new Date(contractor.reviewRequestedAt))}</time></p>
        ) : null}
        {contractor.description ? <p className="project-description">{contractor.description}</p> : null}
        {contractor.photoIds.length > 0 ? (
          <ul className="photo-grid" role="list">
            {contractor.photoIds.map((photoId, index) => (
              <li key={photoId} className="photo-frame">
                {/* Opens the full photo in a new tab, to check details the thumbnail crops. */}
                <a href={`/admin/contractor-photo/${contractor.contractorId}/${photoId}`} target="_blank" rel="noopener noreferrer">
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img {...previewSources(`/admin/contractor-photo/${contractor.contractorId}/${photoId}`)} sizes={photoGridSizes} alt={`الصورة ${index + 1}`} width={280} height={187} loading="lazy" decoding="async" />
                </a>
              </li>
            ))}
          </ul>
        ) : null}
        {contractor.stoppedPhotos.length > 0 ? (
          <p className="warning">
            في هذا الملف صور كانت عند حساب أوقفنا نشره:{" "}
            {contractor.stoppedPhotos.map(({ userId, email }, index) => (
              <span key={userId}>{index > 0 ? "، " : null}<Link href={`/admin/publishers/${userId}`}>{email ? <bdi dir="ltr" translate="no">{email}</bdi> : "افتح الحساب"}</Link></span>
            ))}
            . قد يكون صاحبه عاد ببريد آخر، أو كان هو من أخذ صور غيره.
          </p>
        ) : null}
        {contractor.photoCopies.length > 0 ? (
          <>
            <p className="warning">مقاولون آخرون لديهم الصور نفسها:</p>
            <ul className="report-list" role="list">
              {contractor.photoCopies.map((copy) => (
                <li key={copy.contractorId}>
                  {copy.isPublished ? <Link href={`/contractors/${copy.contractorId}`} target="_blank" rel="noopener noreferrer">{copy.name}</Link> : copy.name}
                  {" · "}{copy.isPublished ? "منشور" : "غير منشور"}{" · "}الصور المتشابهة: {copy.photos}
                </li>
              ))}
            </ul>
          </>
        ) : null}
        {contractor.changes ? <ProfileChangesPanel kind="contractors" id={contractor.contractorId} changes={contractor.changes} /> : null}
        {contractor.reportCount > 0 ? (
          <>
            <p className="review-report-count"><strong>{reportCountText(contractor.reportCount)}</strong></p>
            <ul className="report-list" role="list">
              {contractor.reports.map((report) => (
                <li key={report.reportId}>
                  <strong>{label(contractorReportReasonLabels, report.reason)}</strong>{" "}
                  <time dateTime={report.createdAt} className="notice">{dateFormat.format(new Date(report.createdAt))}</time>
                  {report.comment ? <p>{report.comment}</p> : null}
                </li>
              ))}
            </ul>
          </>
        ) : null}
      </div>
      <div className="review-report-actions">
        {contractor.isPublished && contractor.reportCount > 0 ? (
          <ActionForm action={decide}>
            <button className="button secondary" type="submit" name="action" value="dismiss-reports">إبقاء الملف ورفض البلاغات</button>
          </ActionForm>
        ) : null}
        {contractor.isPublished ? (
          <ActionForm action={decide} className="suspend-form">
            <label className="field">
              سبب الإيقاف (يظهر للمقاول)
              <input name="note" required maxLength={500} />
            </label>
            <button className="button secondary danger" type="submit" name="action" value="suspend">إيقاف الملف</button>
          </ActionForm>
        ) : (
          <>
            <ActionForm action={decide}>
              <button className="button" type="submit" name="action" value={contractor.isAwaitingApproval ? "approve" : "reinstate"}>
                {contractor.isAwaitingApproval ? "الموافقة والنشر" : "إعادة النشر"}
              </button>
            </ActionForm>
            <ActionForm action={decide} className="suspend-form">
              <label className="field">
                {contractor.isAwaitingApproval ? "سبب الرفض (يظهر للمقاول)" : "ما الذي ما زال خطأ؟ (يظهر للمقاول)"}
                <input name="note" required maxLength={500} />
              </label>
              <button className="button secondary" type="submit" name="action" value={contractor.isAwaitingApproval ? "reject" : "keep-suspended"}>
                {contractor.isAwaitingApproval ? "رفض النشر" : "إبقاء الملف موقوفاً"}
              </button>
            </ActionForm>
          </>
        )}
      </div>
    </li>
  );
}

function ContractorSection({ id, title, contractors }: { id: string; title: string; contractors: Contractors }) {
  if (contractors.items.length === 0) return null;
  return (
    <section aria-labelledby={id}>
      <h2 id={id}>{title} ({contractors.items.length}{contractors.hasMore ? "+" : ""})</h2>
      <ul className="my-list" role="list">
        {contractors.items.map((contractor) => <ContractorItem key={contractor.contractorId} contractor={contractor} />)}
      </ul>
    </section>
  );
}

/** Contractors for moderators: waiting for approval, reported, taken down, and all published ones (ADR-0194, ADR-0202). */
export default async function ContractorModerationPage({ searchParams }: Props) {
  const current = moderationLogPage((await firstParams(searchParams)).page);
  const load = (show: string, page = 1) =>
    managementFetch<Contractors>(`/api/moderation/contractors?show=${show}&page=${page}`, { allowForbidden: true });
  const [published, pending, reported, changed, suspended] = await Promise.all([load("published", current), load("pending"), load("reported"), load("changed"), load("suspended")]);

  if (!published.ok && published.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  // Each contractor once: a reported or changed one is decided above.
  const shownAbove = new Set(
    current === 1 ? [reported, changed].flatMap((answer) => (answer.ok ? answer.value.items.map((contractor) => contractor.contractorId) : [])) : [],
  );

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>مراجعة المقاولين</h1>
      <p className="notice">
        الملف الموقوف يختفي من الموقع فوراً، ولا يستطيع المقاول نشره من جديد. تُسجَّل قراراتك في <Link href="/admin/log">سجل المراجعة</Link>.
      </p>
      {!published.ok || !pending.ok || !reported.ok || !changed.ok || !suspended.ok ? (
        <div className="form-error" role="alert">تعذّر تحميل بعض الملفات. حاول مرة أخرى بعد قليل.</div>
      ) : null}
      {current === 1 && pending.ok ? <ContractorSection id="pending" title="بانتظار الموافقة على النشر" contractors={pending.value} /> : null}
      {current === 1 && reported.ok ? <ContractorSection id="reported" title="ملفات مبلّغ عنها" contractors={reported.value} /> : null}
      {current === 1 && changed.ok ? <ContractorSection id="changed" title="ملفات غيّرها أصحابها بعد النشر" contractors={changed.value} /> : null}
      {current === 1 && suspended.ok ? <ContractorSection id="suspended" title="ملفات موقوفة" contractors={suspended.value} /> : null}
      {published.ok ? (
        <>
          <ContractorSection
            id="published"
            title="ملفات منشورة"
            contractors={{ ...published.value, items: published.value.items.filter((contractor) => !shownAbove.has(contractor.contractorId)) }}
          />
          {published.value.items.length === 0 ? <div className="empty">لا توجد ملفات منشورة.</div> : null}
          <nav className="pagination" aria-label="الصفحات">
            {current > 1 ? <Link className="button secondary" href={`/admin/contractors?page=${current - 1}`}>→ الأحدث</Link> : null}
            {published.value.hasMore ? <Link className="button secondary" href={`/admin/contractors?page=${current + 1}`}>الأقدم ←</Link> : null}
          </nav>
        </>
      ) : null}
    </div>
  );
}
