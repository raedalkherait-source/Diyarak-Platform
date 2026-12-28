import Link from "next/link";
import { Estimator } from "@/components/Estimator";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getPriceReport, orUnavailable, unavailable } from "@/lib/api";
import { estimatorStart, type EstimatorStart } from "@/lib/estimator";
import { firstParams } from "@/lib/pageParams";

/** Loads the governorate price report on the server; the form estimates from it in the browser (ADR-0088). */
export default async function EstimatorPage({ searchParams }: { searchParams: Promise<Partial<EstimatorStart>> }) {
  const start = estimatorStart(await firstParams(searchParams));
  const report = await orUnavailable(getPriceReport());
  if (report === unavailable) return <ServiceUnavailable />;

  return (
    <div className="container section">
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link><span>›</span>
        <Link href="/tools">أدوات عقارية</Link><span>›</span>
        <span>تقدير قيمة العقار</span>
      </nav>
      <h1>تقدير قيمة العقار</h1>
      <p className="notice">
        تقدير تقريبي بناءً على السعر الوسيط للمتر المربع في الإعلانات المنشورة في محافظتك. القيمة الفعلية تعتمد على عوامل كثيرة.
      </p>
      <Estimator key={JSON.stringify(start)} entries={report?.entries ?? []} start={start} />
    </div>
  );
}
