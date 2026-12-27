import type { Metadata } from "next";
import Link from "next/link";
import { moderateAgency } from "../../actions";
import { ActionForm } from "@/components/ActionForm";
import { AgencyNamesakes } from "@/components/AgencyNamesakes";
import type { AgencyNamesake } from "@/lib/agency";
import { governorateLabels, label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { agencyReportReasonLabels } from "@/lib/moderation";
import { reportCountText } from "@/lib/reviewReports";

export const metadata: Metadata = { title: "بلاغات المكاتب", robots: { index: false } };

interface ModerationAgency {
  agencyId: string;
  name: string;
  description: string | null;
  governorate: string | null;
  city: string;
  suspensionReason: string | null;
  reviewRequestedAt: string | null;
  reportCount: number;
  reports: { reportId: string; reason: string; comment: string | null; createdAt: string }[];
}

type Agencies = { items: ModerationAgency[]; hasMore: boolean; namesakes: Record<string, AgencyNamesake[]> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

function AgencyItem({ agency, namesakes }: { agency: ModerationAgency; namesakes: AgencyNamesake[] | undefined }) {
  const decide = moderateAgency.bind(null, agency.agencyId);
  return (
    <li className="panel moderation-item">
      <div>
        <h3>{!agency.suspensionReason ? <Link href={`/agencies/${agency.agencyId}`} target="_blank" rel="noopener noreferrer">{agency.name}</Link> : agency.name}</h3>
        <p className="notice">
          {[agency.city, label(governorateLabels, agency.governorate)].filter(Boolean).join("، ")}
          {" · "}<Link href={`/admin/agencies/${agency.agencyId}`}>المالك والباقات</Link>
        </p>
        <AgencyNamesakes agencies={namesakes} />
        {agency.suspensionReason ? <p className="warning">السبب: {agency.suspensionReason}</p> : null}
        {agency.reviewRequestedAt ? (
          <p><strong>طلب المكتب المراجعة</strong> · <time dateTime={agency.reviewRequestedAt}>{dateFormat.format(new Date(agency.reviewRequestedAt))}</time></p>
        ) : null}
        {agency.description ? <p className="project-description">{agency.description}</p> : null}
        {agency.reportCount > 0 ? (
          <>
            <p className="review-report-count"><strong>{reportCountText(agency.reportCount)}</strong></p>
            <ul className="report-list" role="list">
              {agency.reports.map((report) => (
                <li key={report.reportId}>
                  <strong>{label(agencyReportReasonLabels, report.reason)}</strong>{" "}
                  <time dateTime={report.createdAt} className="notice">{dateFormat.format(new Date(report.createdAt))}</time>
                  {report.comment ? <p>{report.comment}</p> : null}
                </li>
              ))}
            </ul>
          </>
        ) : null}
      </div>
      <div className="review-report-actions">
        {!agency.suspensionReason && agency.reportCount > 0 ? (
          <ActionForm action={decide}>
            <button className="button secondary" type="submit" name="action" value="dismiss-reports">إبقاء المكتب ورفض البلاغات</button>
          </ActionForm>
        ) : null}
        {!agency.suspensionReason ? (
          <ActionForm action={decide} className="suspend-form">
            <label className="field">
              سبب الإيقاف (يظهر للمكتب)
              <input name="note" required maxLength={500} />
            </label>
            <button className="button secondary danger" type="submit" name="action" value="suspend">إيقاف المكتب</button>
          </ActionForm>
        ) : (
          <>
            <ActionForm action={decide}>
              <button className="button" type="submit" name="action" value="reinstate">
                إعادة الإظهار
              </button>
            </ActionForm>
            <ActionForm action={decide} className="suspend-form">
              <label className="field">
                ما الذي ما زال خطأ؟ (يظهر للمكتب)
                <input name="note" required maxLength={500} />
              </label>
              <button className="button secondary" type="submit" name="action" value="keep-suspended">
                إبقاء المكتب موقوفاً
              </button>
            </ActionForm>
          </>
        )}
      </div>
    </li>
  );
}

function AgencySection({ id, title, agencies }: { id: string; title: string; agencies: Agencies }) {
  if (agencies.items.length === 0) return null;
  return (
    <section aria-labelledby={id}>
      <h2 id={id}>{title} ({agencies.items.length}{agencies.hasMore ? "+" : ""})</h2>
      <ul className="my-list" role="list">
        {agencies.items.map((agency) => <AgencyItem key={agency.agencyId} agency={agency} namesakes={agencies.namesakes[agency.agencyId]} />)}
      </ul>
    </section>
  );
}

/** Agencies for moderators: reported and taken down (ADR-0196). */
export default async function AgencyReportsPage() {
  const load = (show: string) =>
    managementFetch<Agencies>(`/api/moderation/agency-reports?show=${show}&page=1`, { allowForbidden: true });
  const [reported, suspended] = await Promise.all([load("reported"), load("suspended")]);

  if (!reported.ok && reported.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>بلاغات المكاتب</h1>
      <p className="notice">
        المكتب الموقوف يختفي من الموقع مع مشاريعه، ويفقد شارة التوثيق. تبقى إعلانات مالكه دون اسم المكتب؛ أوقفها من بلاغاتها إن لزم. تُسجَّل قراراتك في <Link href="/admin/log">سجل المراجعة</Link>.
      </p>
      {!reported.ok || !suspended.ok ? (
        <div className="form-error" role="alert">تعذّر تحميل بعض المكاتب. حاول مرة أخرى بعد قليل.</div>
      ) : null}
      {reported.ok ? <AgencySection id="reported" title="مكاتب مبلّغ عنها" agencies={reported.value} /> : null}
      {suspended.ok ? <AgencySection id="suspended" title="مكاتب موقوفة" agencies={suspended.value} /> : null}
      {reported.ok && suspended.ok && reported.value.items.length + suspended.value.items.length === 0 ? (
        <div className="empty">لا بلاغات على المكاتب، ولا مكاتب موقوفة. لإيقاف مكتب دون بلاغ افتحه من <Link href="/admin/agencies">المكاتب والباقات</Link>.</div>
      ) : null}
    </div>
  );
}
