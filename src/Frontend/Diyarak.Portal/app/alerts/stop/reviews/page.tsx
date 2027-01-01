import type { Metadata } from "next";
import Link from "next/link";
import { stopReviewEmails } from "@/app/alerts/stop/actions";
import { StopAlertsForm } from "@/components/StopAlertsForm";
import { firstParams } from "@/lib/pageParams";

export const metadata: Metadata = { title: "إيقاف رسائل التقييمات", robots: { index: false }, referrer: "no-referrer" };

type Props = { searchParams: Promise<{ t?: string }> };

/** Where a link in an email about reviews leads. It asks first, like the one for alerts (ADR-0326). */
export default async function StopReviewEmailsPage({ searchParams }: Props) {
  const { t } = await firstParams(searchParams);

  return (
    <div className="container section narrow">
      <div className="panel">
        <h1>إيقاف رسائل التقييمات</h1>
        <p>لن نرسل إليك بعدها بريداً عند وصول تقييم جديد. تبقى التقييمات ظاهرة في صفحتك وفي إشعارات الموقع، وتبقى رسائل حسابك وإعلاناتك كما هي.</p>
        <StopAlertsForm
          action={stopReviewEmails.bind(null, t ?? "")}
          label="أوقف رسائل التقييمات"
          done="أوقفنا رسائل التقييمات. يمكنك تفعيلها من إعدادات حسابك."
        />
        <p className="notice">تريد تفعيلها من جديد؟ <Link href="/my/settings#review-emails">افتح إعدادات حسابك</Link></p>
      </div>
    </div>
  );
}
