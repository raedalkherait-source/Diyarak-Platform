import { RulesLink } from "@/components/RulesLink";
import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { OffPlanProjectForm, type ManagedOffPlanProject } from "@/components/OffPlanProjectForm";
import { errorMessage } from "@/lib/errors";
import { formatNumber } from "@/lib/format";
import { projectCompletion } from "@/lib/projectCompletion";
import { constructionStatusLabels, governorateLabels, label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { firstParams, textFor } from "@/lib/pageParams";
import { accountId } from "@/lib/session";
import { numberRequestsText } from "@/lib/statistics";
import { deleteOffPlanProject, requestProjectReview, toggleOffPlanPublish } from "../actions";

export const metadata: Metadata = { title: "مشاريعي على المخطط", robots: { index: false } };

type Props = { searchParams: Promise<{ notice?: string; error?: string }> };

const notices: Record<string, string> = {
  created: "أُنشئ المشروع كمسودة. انشره ليظهر في صفحة المشاريع.",
  published: "نُشر المشروع، ويظهر الآن في صفحة المشاريع.",
  submitted: "أُرسل المشروع إلى فريق ديارك. يُنشر بعد الموافقة، وستجد القرار هنا.",
  unpublished: "لم يعد المشروع منشوراً، وعاد مسودة.",
  "review-requested": "أُرسل طلب المراجعة. ستجد القرار هنا.",
  deleted: "حُذف المشروع.",
};

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

/** The style and the text of the badge. */
function projectStatus(project: ManagedOffPlanProject): [string, string] {
  if (project.isPublished) return ["published", "منشور"];
  if (project.suspensionReason) return ["suspended", project.reviewRequestedAt ? "موقوف · بانتظار المراجعة" : "موقوف"];
  if (project.isAwaitingApproval) return ["draft", "بانتظار موافقة الإدارة"];
  return ["draft", project.rejectionReason ? "مسودة · لم توافق الإدارة على نشرها" : "مسودة"];
}

function priceRange(project: ManagedOffPlanProject): string | null {
  const { minPriceUsd: min, maxPriceUsd: max } = project;
  if (min !== null && max !== null) return `${formatNumber(min)} – ${formatNumber(max)} $`;
  if (min !== null) return `من ${formatNumber(min)} $`;
  if (max !== null) return `حتى ${formatNumber(max)} $`;
  return null;
}

/** An agency's off-plan projects, loaded on the server with the session token (ADR-0087). */
export default async function MyProjectsPage({ searchParams }: Props) {
  const { notice, error } = await firstParams(searchParams);
  const [account, result, contact] = await Promise.all([
    accountId(),
    managementFetch<{ items: ManagedOffPlanProject[] }>("/api/market/offplan"),
    managementFetch<{ phoneNumber: string | null }>("/api/market/contact-phone"),
  ]);

  if (!result.ok && result.code === "market.offplan.not_an_agency") {
    return (
      <div className="container section narrow">
        <Link href="/my" className="notice">→ إعلاناتي</Link>
        <h1>مشاريعي على المخطط</h1>
        <p className="notice">
          المشاريع على المخطط متاحة للمكاتب العقارية. أنشئ صفحة لمكتبك أولاً، ثم أضف مشاريعك من هنا.
        </p>
        <Link href="/my/agency" className="button">إنشاء مكتب عقاري</Link>
      </div>
    );
  }

  const projects = result.ok ? result.value.items : [];

  return (
    <div className="container section narrow">
      <Link href="/my" className="notice">→ إعلاناتي</Link>
      <h1>مشاريعي على المخطط</h1>
      {textFor(notices, notice) ? <p className="success" role="status" data-answer>{textFor(notices, notice)}</p> : null}
      {error ? <p className="form-error" role="alert">{errorMessage(error)}</p> : null}
      {contact.ok && !contact.value.phoneNumber ? (
        <p className="panel warning">لم تكتب رقم تواصل بعد، فلا يستطيع الزوار الاتصال بك. <Link href="/my/settings#contact-phone">اكتبه في الإعدادات</Link>.</p>
      ) : null}

      {!result.ok ? (
        <p className="form-error" role="alert">تعذر تحميل مشاريعك الآن. حدّث الصفحة بعد قليل.</p>
      ) : (
        <>
          <details className="panel new-project" open={projects.length === 0}>
            <summary>مشروع جديد</summary>
            {/* A new form after each project, so that the last one is not sent twice. */}
            <OffPlanProjectForm key={projects[0]?.id ?? "first"} account={account} projectIds={projects.map((project) => project.id)} />
          </details>

          {projects.length === 0 ? (
            <p className="notice">لا توجد مشاريع بعد. أنشئ مشروعك الأول، ثم انشره ليظهر في صفحة المشاريع.</p>
          ) : (
            <ul className="my-list" role="list">
              {projects.map((project) => {
                const range = priceRange(project);
                const completion = projectCompletion(project.expectedCompletion, new Date());
                return (
                  <li key={project.id} className="panel">
                    <span className={`status status-${projectStatus(project)[0]}`}>
                      {projectStatus(project)[1]}
                    </span>
                    <h2>
                      {project.isPublished ? <Link href={`/projects/${project.id}`}>{project.name}</Link> : project.name}
                    </h2>
                    <p className="notice">
                      {[
                        `${label(governorateLabels, project.governorate)} — ${project.district}`,
                        label(constructionStatusLabels, project.constructionStatus),
                        `${formatNumber(project.totalUnits)} وحدة`,
                        range,
                      ].filter(Boolean).join(" · ")}
                    </p>
                    {project.isPublished && project.numberRequests !== null ? <p className="notice">{numberRequestsText(project.numberRequests)}</p> : null}
                    {completion?.passed ? (
                      <p className="warning">مضى موعد التسليم الذي أعلنته: {completion.day}. حدّثه إن تغيّر، أو ألغِ نشر المشروع إن انتهى.</p>
                    ) : null}
                    {project.suspensionReason ? (
                      <>
                        <p className="warning">أوقفت الإدارة هذا المشروع. السبب: {project.suspensionReason}</p>
                        <RulesLink />
                        {project.reviewRequestedAt ? (
                          <p className="notice">
                            أرسلت طلب المراجعة في <time dateTime={project.reviewRequestedAt}>{dateFormat.format(new Date(project.reviewRequestedAt))}</time>.
                            {" "}سيراجع فريق ديارك المشروع، وستجد القرار هنا.
                          </p>
                        ) : (
                          <>
                            <p className="notice">صحّح المشكلة بتعديل المشروع، ثم اطلب المراجعة ليعيد فريق ديارك النظر فيه.</p>
                            <div className="card-actions">
                              <ActionForm action={requestProjectReview.bind(null, project.id)}>
                                <button type="submit" className="button">اطلب المراجعة</button>
                              </ActionForm>
                            </div>
                          </>
                        )}
                      </>
                    ) : null}
                    {project.rejectionReason ? (
                      <>
                        <p className="warning">لم توافق الإدارة على نشر هذا المشروع. السبب: {project.rejectionReason}</p>
                        <RulesLink />
                      </>
                    ) : null}
                    {project.isAwaitingApproval ? (
                      <p className="notice">يراجع فريق ديارك هذا المشروع قبل نشره، وستجد القرار هنا. يمكنك تعديله أو سحبه حتى ذلك الحين.</p>
                    ) : null}
                    {project.needsReview && !project.isAwaitingApproval ? (
                      <p className="notice">يراجع فريق ديارك المشروع قبل نشره أول مرة.</p>
                    ) : null}
                    {project.suspensionReason ? null : <div className="card-actions">
                      <ActionForm action={toggleOffPlanPublish.bind(null, project.id, project.version, !project.isPublished && !project.isAwaitingApproval)}>
                        <button type="submit" className={`button${project.isPublished || project.isAwaitingApproval ? " secondary" : ""}`}>
                          {project.isPublished ? "إلغاء النشر" : project.isAwaitingApproval ? "سحب من المراجعة" : project.needsReview ? "إرسال للمراجعة" : "نشر"}
                        </button>
                      </ActionForm>
                    </div>}
                    <p>
                      <Link href={`/my/projects/${project.id}`}>
                        {project.photoCount ? `صور المشروع (${project.photoCount})` : "أضف صوراً للمشروع"}
                      </Link>
                    </p>
                    <details className="manage-disclosure">
                      <summary>تعديل المشروع</summary>
                      <OffPlanProjectForm account={account} project={project} />
                    </details>
                    {project.isPublished || project.suspensionReason ? null : (
                      <details className="close-listing">
                        <summary>حذف المشروع…</summary>
                        <ActionForm action={deleteOffPlanProject.bind(null, project.id)} className="danger-confirm-form">
                          <label className="checkbox-field">
                            <input type="checkbox" name="confirm" value="yes" required />
                            أفهم أن حذف المشروع نهائي
                          </label>
                          <button type="submit" className="button secondary danger">احذف المشروع</button>
                        </ActionForm>
                      </details>
                    )}
                  </li>
                );
              })}
            </ul>
          )}
        </>
      )}
    </div>
  );
}
