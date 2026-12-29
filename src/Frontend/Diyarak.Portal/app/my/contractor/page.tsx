import { RulesLink } from "@/components/RulesLink";
import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { ContractorForm, type OwnerContractor } from "@/components/ContractorForm";
import { OwnerPhotos } from "@/components/OwnerPhotos";
import { errorMessage } from "@/lib/errors";
import { managementFetch, type ManagementPhoto } from "@/lib/managementApi";
import { firstParams, textFor } from "@/lib/pageParams";
import { accountId } from "@/lib/session";
import { confirmContractorPhone, deleteContractor, requestContractorReview, sendContractorPhoneCode, toggleContractorPublish } from "../actions";

export const metadata: Metadata = { title: "ملف المقاول", robots: { index: false } };

type Props = { searchParams: Promise<{ notice?: string; error?: string }> };

const notices: Record<string, string> = {
  created: "أُنشئ ملفك كمسودة. لا يظهر في دليل المقاولين قبل نشره.",
  "code-sent": "أرسلنا الرمز. اكتبه أدناه خلال 5 دقائق.",
  "phone-confirmed": "تأكد رقمك.",
  published: "نُشر ملفك، ويظهر الآن في دليل المقاولين.",
  submitted: "أُرسل ملفك إلى فريق ديارك. يُنشر بعد الموافقة، وستجد القرار هنا.",
  unpublished: "ملفك مسودة، ولا يظهر في دليل المقاولين.",
  "review-requested": "أُرسل طلب المراجعة. ستجد القرار هنا.",
  deleted: "حُذف ملفك.",
};

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

/** The style and the text of the badge. */
function profileStatus(contractor: OwnerContractor): [string, string] {
  if (contractor.isPublished) return ["published", "منشور في دليل المقاولين"];
  if (contractor.suspensionReason) return ["suspended", contractor.reviewRequestedAt ? "موقوف · بانتظار المراجعة" : "موقوف"];
  if (contractor.isAwaitingApproval) return ["draft", "بانتظار موافقة الإدارة"];
  return ["draft", contractor.rejectionReason ? "مسودة · لم توافق الإدارة على نشرها" : "مسودة — لا يظهر في الدليل"];
}

/** The signed-in user's contractor profile, loaded on the server with the session token (ADR-0087). */
export default async function ContractorManagementPage({ searchParams }: Props) {
  const { notice, error } = await firstParams(searchParams);
  const account = await accountId();
  const result = await managementFetch<OwnerContractor>("/api/market/contractor");
  const contractor = result.ok ? result.value : null;
  const photos = contractor ? await managementFetch<{ items: ManagementPhoto[] }>(`/api/market/contractor/${contractor.id}/photos`) : null;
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
            <span className={`status status-${profileStatus(contractor)[0]}`}>{profileStatus(contractor)[1]}</span>
            {contractor.isPublished ? <Link href={`/contractors/${contractor.id}`}>عرض صفحتك العامة</Link> : null}
            {contractor.isPublished ? <Link href={`/contractors/${contractor.id}#reviews`}>اقرأ تقييماتك ورُدّ عليها</Link> : null}
            {contractor.suspensionReason || (!contractor.isPublished && !contractor.isAwaitingApproval && !contractor.isPhoneConfirmed) ? null : (
              <ActionForm action={toggleContractorPublish.bind(null, contractor.id, contractor.version, !contractor.isPublished && !contractor.isAwaitingApproval)}>
                <button type="submit" className={`button${contractor.isPublished || contractor.isAwaitingApproval ? " secondary" : ""}`}>
                  {contractor.isPublished ? "إلغاء النشر" : contractor.isAwaitingApproval ? "سحب من المراجعة" : contractor.needsReview ? "إرسال للمراجعة" : "انشر ملفك"}
                </button>
              </ActionForm>
            )}
          </div>
          {contractor.rejectionReason ? (
            <>
              <p className="warning">لم توافق الإدارة على نشر ملفك. السبب: {contractor.rejectionReason}</p>
              <RulesLink />
            </>
          ) : null}
          {contractor.isAwaitingApproval ? (
            <p className="notice">يراجع فريق ديارك ملفك قبل نشره، وستجد القرار هنا. يمكنك تعديله أو سحبه حتى ذلك الحين.</p>
          ) : contractor.needsReview ? (
            <p className="notice">يراجع فريق ديارك الملف قبل نشره أول مرة.</p>
          ) : null}
          {contractor.isPhoneConfirmed ? null : (
            <section className="panel" aria-labelledby="confirm-phone-title">
              <h2 id="confirm-phone-title">أكّد رقم جوالك</h2>
              <p className="notice">
                الرقم <span dir="ltr" translate="no">{contractor.phone}</span> ليس رقم حسابك. نرسل إليه رمزاً من 6 أرقام
                لنتأكد أنه لك، ثم تستطيع نشر ملفك.
              </p>
              <div className="listing-form">
                <ActionForm action={sendContractorPhoneCode.bind(null, contractor.id)}>
                  <button type="submit" className="button">أرسل الرمز</button>
                </ActionForm>
                <ActionForm action={confirmContractorPhone.bind(null, contractor.id)} className="listing-form">
                  <label className="field">
                    رمز التأكيد
                    <input name="code" inputMode="numeric" autoComplete="one-time-code" enterKeyHint="done" spellCheck={false} autoCapitalize="off" maxLength={300} dir="ltr" required />
                  </label>
                  <button type="submit" className="button secondary">أكّد الرقم</button>
                </ActionForm>
              </div>
            </section>
          )}
          {contractor.suspensionReason ? (
            <section className="panel" aria-labelledby="suspended-title">
              <h2 id="suspended-title">أوقفت الإدارة ملفك</h2>
              <p className="warning">السبب: {contractor.suspensionReason}</p>
              <RulesLink />
              {contractor.reviewRequestedAt ? (
                <p className="notice">
                  أرسلت طلب المراجعة في <time dateTime={contractor.reviewRequestedAt}>{dateFormat.format(new Date(contractor.reviewRequestedAt))}</time>.
                  {" "}سيراجع فريق ديارك ملفك، وستجد القرار هنا.
                </p>
              ) : (
                <>
                  <p className="notice">صحّح بيانات الملف واحفظها، وأكّد رقمك إن غيّرته، ثم اطلب المراجعة ليعيد فريق ديارك النظر فيه.</p>
                  <ActionForm action={requestContractorReview.bind(null, contractor.id)}>
                    <button type="submit" className="button">اطلب المراجعة</button>
                  </ActionForm>
                </>
              )}
            </section>
          ) : null}
          <section className="panel">
            <h2>بيانات الملف</h2>
            <ContractorForm existing={contractor} account={account} />
          </section>
          <OwnerPhotos owner="contractors" id={contractor.id} items={photos?.ok ? photos.value.items : null} editable notice={notice}>
            <p className="notice">أضف صوراً من أعمال نفّذتها ليرى الزوار جودة عملك.{contractor.isPublished ? " تظهر في صفحتك العامة فور رفعها." : null}</p>
          </OwnerPhotos>
          {contractor.isPublished || contractor.suspensionReason ? null : (
            <section className="panel" aria-labelledby="delete-contractor-title">
              <h2 id="delete-contractor-title">حذف الملف</h2>
              <p className="notice">يُزال ملفك وصوره والتقييمات المكتوبة عنه من ديارك نهائياً، ولا يمكن استرجاعها. لإخفائه مؤقتاً يكفي إلغاء نشره.</p>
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
            <ContractorForm existing={null} account={account} />
          </section>
        </>
      )}
    </div>
  );
}
