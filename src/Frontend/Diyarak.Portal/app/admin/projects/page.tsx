import type { Metadata } from "next";
import Link from "next/link";
import { moderateProject } from "../actions";
import { ActionForm } from "@/components/ActionForm";
import { CopiedPhotos, type PageCopy, type StoppedPhotos } from "@/components/CopiedPhotos";
import { ProfileChangesPanel } from "@/components/ProfileChangesPanel";
import { governorateLabels, label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { moderationLogPage, projectReportReasonLabels } from "@/lib/moderation";
import { firstParams } from "@/lib/pageParams";
import { photoGridSizes, previewSources } from "@/lib/photoPreview";
import type { ProfileChanges } from "@/lib/profileChanges";
import { reportCountText } from "@/lib/reviewReports";

export const metadata: Metadata = { title: "مراجعة المشاريع", robots: { index: false } };

interface ModerationProject {
  projectId: string;
  name: string;
  description: string | null;
  governorate: string;
  district: string;
  agencyId: string;
  agencyName: string;
  isPublished: boolean;
  suspensionReason: string | null;
  reviewRequestedAt: string | null;
  /** A draft that waits for its first publication (ADR-0193). */
  isAwaitingApproval: boolean;
  createdAt: string;
  /** What its owner changed after publication (ADR-0208). */
  changes: ProfileChanges | null;
  photoIds: string[];
  /** Projects of other agencies with the same photos, and stopped accounts that had them (ADR-0328). */
  photoCopies: PageCopy[];
  stoppedPhotos: StoppedPhotos;
  reportCount: number;
  reports: { reportId: string; reason: string; comment: string | null; createdAt: string }[];
}

type Projects = { items: ModerationProject[]; hasMore: boolean };

type Props = { searchParams: Promise<{ page?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

function ProjectItem({ project }: { project: ModerationProject }) {
  const decide = moderateProject.bind(null, project.projectId);
  return (
    <li className="panel moderation-item">
      <div>
        <h3>{project.isPublished ? <Link href={`/projects/${project.projectId}`} target="_blank" rel="noopener noreferrer">{project.name}</Link> : project.name}</h3>
        <p className="notice">
          <Link href={`/admin/agencies/${project.agencyId}`}>{project.agencyName}</Link>
          {" · "}{label(governorateLabels, project.governorate)} — {project.district}
          {" · "}<time dateTime={project.createdAt}>{dateFormat.format(new Date(project.createdAt))}</time>
        </p>
        {project.suspensionReason ? <p className="warning">السبب: {project.suspensionReason}</p> : null}
        {project.reviewRequestedAt ? (
          <p><strong>{project.isAwaitingApproval ? "أُرسل للموافقة على نشره" : "طلب المكتب المراجعة"}</strong> · <time dateTime={project.reviewRequestedAt}>{dateFormat.format(new Date(project.reviewRequestedAt))}</time></p>
        ) : null}
        {project.description ? <p className="project-description">{project.description}</p> : null}
        {project.photoIds.length > 0 ? (
          <ul className="photo-grid" role="list">
            {project.photoIds.map((photoId, index) => (
              <li key={photoId} className="photo-frame">
                {/* Opens the full photo in a new tab, to check details the thumbnail crops. */}
                <a href={`/admin/project-photo/${project.projectId}/${photoId}`} target="_blank" rel="noopener noreferrer">
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img {...previewSources(`/admin/project-photo/${project.projectId}/${photoId}`)} sizes={photoGridSizes} alt={`الصورة ${index + 1}`} width={280} height={187} loading="lazy" decoding="async" />
                </a>
              </li>
            ))}
          </ul>
        ) : null}
        <CopiedPhotos kind="projects" copies={project.photoCopies} stopped={project.stoppedPhotos} />
        {project.changes ? <ProfileChangesPanel kind="projects" id={project.projectId} changes={project.changes} /> : null}
        {project.reportCount > 0 ? (
          <>
            <p className="review-report-count"><strong>{reportCountText(project.reportCount)}</strong></p>
            <ul className="report-list" role="list">
              {project.reports.map((report) => (
                <li key={report.reportId}>
                  <strong>{label(projectReportReasonLabels, report.reason)}</strong>{" "}
                  <time dateTime={report.createdAt} className="notice">{dateFormat.format(new Date(report.createdAt))}</time>
                  {report.comment ? <p>{report.comment}</p> : null}
                </li>
              ))}
            </ul>
          </>
        ) : null}
      </div>
      <div className="review-report-actions">
        {project.isPublished && project.reportCount > 0 ? (
          <ActionForm action={decide}>
            <button className="button secondary" type="submit" name="action" value="dismiss-reports">إبقاء المشروع ورفض البلاغات</button>
          </ActionForm>
        ) : null}
        {project.isPublished ? (
          <ActionForm action={decide} className="suspend-form">
            <label className="field">
              سبب الإيقاف (يظهر للمكتب)
              <input name="note" required maxLength={500} />
            </label>
            <button className="button secondary danger" type="submit" name="action" value="suspend">إيقاف المشروع</button>
          </ActionForm>
        ) : (
          <>
            <ActionForm action={decide}>
              <button className="button" type="submit" name="action" value={project.isAwaitingApproval ? "approve" : "reinstate"}>
                {project.isAwaitingApproval ? "الموافقة والنشر" : "إعادة النشر"}
              </button>
            </ActionForm>
            <ActionForm action={decide} className="suspend-form">
              <label className="field">
                {project.isAwaitingApproval ? "سبب الرفض (يظهر للمكتب)" : "ما الذي ما زال خطأ؟ (يظهر للمكتب)"}
                <input name="note" required maxLength={500} />
              </label>
              <button className="button secondary" type="submit" name="action" value={project.isAwaitingApproval ? "reject" : "keep-suspended"}>
                {project.isAwaitingApproval ? "رفض النشر" : "إبقاء المشروع موقوفاً"}
              </button>
            </ActionForm>
          </>
        )}
      </div>
    </li>
  );
}

function ProjectSection({ id, title, projects }: { id: string; title: string; projects: Projects }) {
  if (projects.items.length === 0) return null;
  return (
    <section aria-labelledby={id}>
      <h2 id={id}>{title} ({projects.items.length}{projects.hasMore ? "+" : ""})</h2>
      <ul className="my-list" role="list">
        {projects.items.map((project) => <ProjectItem key={project.projectId} project={project} />)}
      </ul>
    </section>
  );
}

/** Off-plan projects for moderators: waiting for approval, reported, taken down, and all published ones (ADR-0191, ADR-0193). */
export default async function ProjectModerationPage({ searchParams }: Props) {
  const current = moderationLogPage((await firstParams(searchParams)).page);
  const load = (show: string, page = 1) =>
    managementFetch<Projects>(`/api/moderation/projects?show=${show}&page=${page}`, { allowForbidden: true });
  const [published, pending, reported, changed, suspended] = await Promise.all([load("published", current), load("pending"), load("reported"), load("changed"), load("suspended")]);

  if (!published.ok && published.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  // Each project once: a reported or changed one is decided above.
  const shownAbove = new Set(
    current === 1 ? [reported, changed].flatMap((answer) => (answer.ok ? answer.value.items.map((project) => project.projectId) : [])) : [],
  );

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>مراجعة المشاريع</h1>
      <p className="notice">
        المشروع الموقوف يختفي من الموقع فوراً، ولا يستطيع المكتب نشره من جديد. تُسجَّل قراراتك في <Link href="/admin/log">سجل المراجعة</Link>.
      </p>
      {!published.ok || !pending.ok || !reported.ok || !changed.ok || !suspended.ok ? (
        <div className="form-error" role="alert">تعذّر تحميل بعض المشاريع. حاول مرة أخرى بعد قليل.</div>
      ) : null}
      {current === 1 && pending.ok ? <ProjectSection id="pending" title="بانتظار الموافقة على النشر" projects={pending.value} /> : null}
      {current === 1 && reported.ok ? <ProjectSection id="reported" title="مشاريع مبلّغ عنها" projects={reported.value} /> : null}
      {current === 1 && changed.ok ? <ProjectSection id="changed" title="مشاريع غيّرتها مكاتبها بعد النشر" projects={changed.value} /> : null}
      {current === 1 && suspended.ok ? <ProjectSection id="suspended" title="مشاريع موقوفة" projects={suspended.value} /> : null}
      {published.ok ? (
        <>
          <ProjectSection
            id="published"
            title="مشاريع منشورة"
            projects={{ ...published.value, items: published.value.items.filter((project) => !shownAbove.has(project.projectId)) }}
          />
          {published.value.items.length === 0 ? <div className="empty">لا توجد مشاريع منشورة.</div> : null}
          <nav className="pagination" aria-label="الصفحات">
            {current > 1 ? <Link className="button secondary" href={`/admin/projects?page=${current - 1}`}>→ الأحدث</Link> : null}
            {published.value.hasMore ? <Link className="button secondary" href={`/admin/projects?page=${current + 1}`}>الأقدم ←</Link> : null}
          </nav>
        </>
      ) : null}
    </div>
  );
}
