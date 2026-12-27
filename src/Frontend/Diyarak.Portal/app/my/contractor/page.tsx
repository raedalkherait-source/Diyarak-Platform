import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { ContractorForm, type OwnerContractor } from "@/components/ContractorForm";
import { errorMessage } from "@/lib/errors";
import { managementFetch } from "@/lib/managementApi";
import { firstParams, textFor } from "@/lib/pageParams";
import { deleteContractor, toggleContractorPublish } from "../actions";

export const metadata: Metadata = { title: "ملف المقاول", robots: { index: false } };

type Props = { searchParams: Promise<{ notice?: string; error?: string }> };

const notices: Record<string, string> = {
  created: "أُنشئ ملفك كمسودة. انشره ليظهر في دليل المقاولين.",
  published: "نُشر ملفك، ويظهر الآن في دليل المقاولين.",
  unpublished: "أُلغي نشر ملفك.",
  deleted: "حُذف ملفك.",
};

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
            <span className={`status status-${contractor.isPublished ? "published" : "draft"}`}>
              {contractor.isPublished ? "منشور في دليل المقاولين" : "مسودة — لا يظهر في الدليل"}
            </span>
            {contractor.isPublished ? <Link href={`/contractors/${contractor.id}`}>عرض صفحتك العامة</Link> : null}
            <ActionForm action={toggleContractorPublish.bind(null, contractor.id, contractor.version, !contractor.isPublished)}>
              <button type="submit" className={`button${contractor.isPublished ? " secondary" : ""}`}>
                {contractor.isPublished ? "إلغاء النشر" : "انشر ملفك"}
              </button>
            </ActionForm>
          </div>
          <section className="panel">
            <h2>بيانات الملف</h2>
            <ContractorForm existing={contractor} />
          </section>
          {contractor.isPublished ? null : (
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
