import type { Metadata } from "next";
import Link from "next/link";
import { stopAlerts } from "@/app/alerts/stop/actions";
import { StopAlertsForm } from "@/components/StopAlertsForm";
import { firstParams } from "@/lib/pageParams";

export const metadata: Metadata = { title: "إيقاف تنبيهات البحث", robots: { index: false }, referrer: "no-referrer" };

type Props = { searchParams: Promise<{ t?: string }> };

/** Where a link in an alert leads. It asks first: mailboxes open links by themselves to look for harm (ADR-0291). */
export default async function StopAlertsPage({ searchParams }: Props) {
  const { t } = await firstParams(searchParams);

  return (
    <div className="container section narrow">
      <div className="panel">
        <h1>إيقاف تنبيهات البحث</h1>
        <p>لن نرسل إليك بعدها رسائل عن إعلانات جديدة تطابق عمليات بحثك المحفوظة. تبقى رسائل حسابك وإعلاناتك كما هي.</p>
        <StopAlertsForm
          action={stopAlerts.bind(null, t ?? "")}
          label="أوقف التنبيهات"
          done="أوقفنا تنبيهات كل عمليات بحثك المحفوظة. العمليات نفسها باقية في حسابك."
        />
        <p className="notice">تريد إيقاف تنبيه بحث واحد فقط؟ <Link href="/my/searches">افتح عمليات بحثك المحفوظة</Link></p>
      </div>
    </div>
  );
}
