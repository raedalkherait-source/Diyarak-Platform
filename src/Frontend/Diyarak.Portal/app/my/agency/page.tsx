import { RulesLink } from "@/components/RulesLink";
import type { Metadata } from "next";
import Link from "next/link";
import { ActionForm } from "@/components/ActionForm";
import { AgencyProfileForm, VerificationRequestForm } from "@/components/AgencyForms";
import { CloseAgencyForm } from "@/components/CloseAgencyForm";
import { awaitsApproval, verificationStatusLabels, type OwnerAgency } from "@/lib/agency";
import { errorMessage } from "@/lib/errors";
import { managementFetch } from "@/lib/managementApi";
import { firstParams, textFor } from "@/lib/pageParams";
import { accountId } from "@/lib/session";
import { requestAgencyReview } from "../actions";

export const metadata: Metadata = { title: "مكتبي العقاري", robots: { index: false } };

type Props = { searchParams: Promise<{ notice?: string; error?: string }> };

const notices: Record<string, string> = {
  saved: "تم حفظ بيانات المكتب.",
  requested: "تم إرسال طلب التوثيق. سنراجعه قريباً.",
  "review-requested": "أُرسل طلب المراجعة. ستجد القرار هنا.",
  closed: "أُغلق المكتب. بقيت إعلاناتك منشورة كإعلانات شخصية.",
};

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

type QuotaInfo = { activePackage: { listingQuota: number; expiresAt: string } | null };

export default async function MyAgencyPage({ searchParams }: Props) {
  const { notice, error } = await firstParams(searchParams);
  const account = await accountId();
  const result = await managementFetch<OwnerAgency>("/api/market/agency");
  const agency = result.ok ? result.value : null;
  // Only the API can say that there is no agency yet; any other failure says nothing about it (ADR-0201).
  const unavailable = !result.ok && result.status !== 404;
  const quota = agency ? await managementFetch<QuotaInfo>("/api/market/quota") : null;

  return (
    <div className="container section narrow">
      <Link href="/my" className="notice">→ إعلاناتي</Link>
      <h1>مكتبي العقاري</h1>
      {textFor(notices, notice) ? <p className="success" role="status" data-answer>{textFor(notices, notice)}</p> : null}
      {error ? <p className="form-error" role="alert">{errorMessage(error)}</p> : null}
      {unavailable ? (
        <p className="form-error" role="alert">تعذر تحميل بيانات مكتبك الآن. حدّث الصفحة بعد قليل.</p>
      ) : !agency ? (
        <p className="notice">إن كنت مكتباً عقارياً، أنشئ صفحة لمكتبك تظهر عليها كل إعلاناتك، ويظهر اسم المكتب على كل إعلان. يمكنك بعدها طلب التوثيق.</p>
      ) : agency.suspensionReason ? (
        <>
          <p>
            <span className="status status-suspended">{agency.reviewRequestedAt ? "موقوف · بانتظار المراجعة" : "موقوف"}</span>
          </p>
          <section className="panel" aria-labelledby="suspended-title">
            <h2 id="suspended-title">أوقفت الإدارة مكتبك</h2>
            <p className="warning">السبب: {agency.suspensionReason}</p>
            <RulesLink />
            <p className="notice">لا تظهر صفحة المكتب ومشاريعه للزوار الآن. إعلاناتك باقية، لكن دون اسم المكتب.</p>
            {agency.reviewRequestedAt ? (
              <p className="notice">
                أرسلت طلب المراجعة في <time dateTime={agency.reviewRequestedAt}>{dateFormat.format(new Date(agency.reviewRequestedAt))}</time>.
                {" "}سيراجع فريق ديارك مكتبك، وستجد القرار هنا.
              </p>
            ) : (
              <>
                <p className="notice">صحّح بيانات المكتب واحفظها، ثم اطلب المراجعة ليعيد فريق ديارك النظر فيه.</p>
                <ActionForm action={requestAgencyReview}>
                  <button type="submit" className="button">اطلب المراجعة</button>
                </ActionForm>
              </>
            )}
          </section>
        </>
      ) : (
        <p>
          <span className={`verification verification-${agency.verificationStatus.toLowerCase()}`}>
            {agency.verificationStatus === "Verified" ? "✓ " : ""}{verificationStatusLabels[agency.verificationStatus]}
          </span>{" "}
          {awaitsApproval(agency) ? (
            <span className="status status-draft">بانتظار موافقة الإدارة على الاسم</span>
          ) : (
            <>
              <Link href={`/agencies/${agency.agencyId}`}>عرض صفحة المكتب العامة</Link>{" · "}
              <Link href={`/agencies/${agency.agencyId}#reviews`}>اقرأ تقييمات المكتب ورُدّ عليها</Link>
            </>
          )}
        </p>
      )}

      {agency && awaitsApproval(agency) ? (
        <p className="notice">يراجع فريق ديارك اسم مكتبك قبل أن يراه الزوار، وستجد القرار هنا. تظهر إعلاناتك دون اسم المكتب حتى ذلك الحين، ولا تظهر مشاريعه.</p>
      ) : null}

      {unavailable ? null : (
        <section className="panel">
          <h2>بيانات المكتب</h2>
          <AgencyProfileForm agency={agency} account={account} />
        </section>
      )}

      {agency && !agency.suspensionReason && (agency.verificationStatus === "None" || agency.verificationStatus === "Rejected") ? (
        <section className="panel">
          <h2>التوثيق</h2>
          {agency.verificationStatus === "Rejected" && agency.verificationNote ? (
            <p className="form-error" role="alert">سبب الرفض: {agency.verificationNote}</p>
          ) : null}
          <p className="notice">المكاتب الموثّقة تظهر بعلامة ✓ على صفحتها وعلى كل إعلاناتها، ما يزيد ثقة الزوار.</p>
          <VerificationRequestForm agency={agency} />
        </section>
      ) : null}

      {agency && !agency.suspensionReason ? <CloseAgencyForm version={agency.version} activePackage={quota?.ok ? quota.value.activePackage : "unknown"} /> : null}
    </div>
  );
}
