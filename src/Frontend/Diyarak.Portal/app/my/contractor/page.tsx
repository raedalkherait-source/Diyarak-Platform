import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { ContractorForm, type OwnerContractor } from "@/components/ContractorForm";
import { errorMessage } from "@/lib/errors";
import { managementFetch } from "@/lib/managementApi";
import { firstParams, textFor } from "@/lib/pageParams";
import { deleteContractor, requestContractorReview, toggleContractorPublish } from "../actions";

export const metadata: Metadata = { title: "ملف المقاول", robots: { index: false } };

type Props = { searchParams: Promise<{ notice?: string; error?: string }> };

const notices: Record<string, string> = {
  created: "أُنشئ ملفك كمسودة. انشره ليظهر في دليل المقاولين.",
  published: "نُشر ملفك، ويظهر الآن في دليل المقاولين.",
  unpublished: "أُلغي نشر ملفك.",
  "review-requested": "أُرسل طلب المراجعة. ستجد القرار هنا.",
  deleted: "حُذف ملفك.",
};

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

/** The signed-in user's contractor profile, loaded on the server with the session token (ADR-0087). */
export default async function ContractorManagementPage({ searchParams }: Props) {
  const { notice, error } = await firstParams(searchParams);
  const result = await managementFetch<OwnerContractor>("/api/market/contractor");
  const contractor = result.ok ? result.value : null;
  const unavailable = !result.ok && result.status !== 404;

  return (
    <div className="container section narrow-form">
      <Link href="/my" className="notice">→ إعلاناتي</Link>
      <h1>ملف المقاول</h1>
      {textFor(notices, notice) ? <p className="success" role="status" data-answer>{textFor(notices, notice)}</p> : null}
      {error ? <p className="form-error" role="alert">{errorMessage(error)}</p> : null}

      {unavailable ? (
        <p className="form-error" role="alert">تعذر تحميل ملفك الآن. حدّث الصفحة بعد قليل.</p>
      ) : contractor ? (
        <>
          <div className="toolbar profile-status">
            <span className={`status status-${contractor.isPublished ? "published" : contractor.suspensionReason ? "suspended" : "draft"}`}>
              {contractor.isPublished ? "منشور في دليل المقاولين" : contractor.suspensionReason ? (contractor.reviewRequestedAt ? "موقوف · بانتظار المراجعة" : "موقوف") : "مسودة — لا يظهر في الدليل"}
            </span>
            {contractor.isPublished ? <Link href={`/contractors/${contractor.id}`}>عرض صفحتك العامة</Link> : null}
            {contractor.suspensionReason ? null : (
              <ActionForm action={toggleContractorPublish.bind(null, contractor.id, contractor.version, !contractor.isPublished)}>
                <button type="submit" className={`button${contractor.isPublished ? " secondary" : ""}`}>
                  {contractor.isPublished ? "إلغاء النشر" : "انشر ملفك"}
                </button>
              </ActionForm>
            )}
          </div>
          {contractor.suspensionReason ? (
            <section className="panel" aria-labelledby="suspended-title">
              <h2 id="suspended-title">أوقفت الإدارة ملفك</h2>
              <p className="warning">السبب: {contractor.suspensionReason}</p>
              {contractor.reviewRequestedAt ? (
                <p className="notice">
                  أرسلت طلب المراجعة في <time dateTime={contractor.reviewRequestedAt}>{dateFormat.format(new Date(contractor.reviewRequestedAt))}</time>.
                  {" "}سيراجع فريق ديارك ملفك، وستجد القرار هنا.
                </p>
              ) : (
                <>
                  <p className="notice">صحّح بيانات الملف واحفظها، ثم اطلب المراجعة ليعيد فريق ديارك النظر فيه.</p>
                  <ActionForm action={requestContractorReview.bind(null, contractor.id)}>
                    <button type="submit" className="button">اطلب المراجعة</button>
                  </ActionForm>
                </>
              )}
            </section>
          ) : null}
          <section className="panel">
            <h2>بيانات الملف</h2>
            <ContractorForm existing={contractor} />
          </section>
          {contractor.isPublished || contractor.suspensionReason ? null : (
            <section className="panel" aria-labelledby="delete-contractor-title">
              <h2 id="delete-contractor-title">حذف الملف</h2>
              <p className="notice">يُزال ملفك والتقييمات المكتوبة عنه من ديارك نهائياً، ولا يمكن استرجاعها. لإخفائه مؤقتاً يكفي إلغاء نشره.</p>
              <ActionForm action={deleteContractor.bind(null, contractor.id)} className="danger-confirm-form">
                <label className="checkbox-field">
                  <input type="checkbox" name="confirm" value="yes" required />
                  أفهم أن حذف الملف نهائي
                </label>
                <button type="submit" className="button secondary danger">احذف الملف نهائياً</button>
              </ActionForm>
            </section>
          )}
        </>
      ) : (
        <>
          <p className="notice">أنشئ ملفك كمقاول أو متعهد، ثم انشره ليظهر في دليل المقاولين.</p>
          <section className="panel">
            <h2>بيانات الملف</h2>
            <ContractorForm existing={null} />
          </section>
        </>
      )}
    </div>
  );
}
