import Link from "next/link";
import { Estimator } from "@/components/Estimator";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getPriceReport, orNull, orUnavailable, unavailable } from "@/lib/api";
import { estimatorStart, type EstimatorStart } from "@/lib/estimator";
import { firstParams } from "@/lib/pageParams";
import { reportedDistrict } from "@/lib/placeName";

/** Loads the price reports on the server; the form estimates from it in the browser (ADR-0088). */
export default async function EstimatorPage({ searchParams }: { searchParams: Promise<Partial<EstimatorStart>> }) {
  const asked = estimatorStart(await firstParams(searchParams));
  const [report, districts] = await Promise.all([
    orUnavailable(getPriceReport()),
    // Without them the estimate comes from the whole governorate.
    orNull(getPriceReport(asked.governorate)),
  ]);
  if (report === unavailable) return <ServiceUnavailable />;

  const districtEntries = districts?.entries ?? [];
  const start = { ...asked, district: reportedDistrict(districtEntries, asked.district) };

  return (
    <div className="container section">
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link><span>›</span>
        <Link href="/tools">أدوات عقارية</Link><span>›</span>
        <span>تقدير قيمة العقار</span>
      </nav>
      <h1>تقدير قيمة العقار</h1>
      <p className="notice">
        تقدير تقريبي بناءً على السعر الوسيط للمتر المربع في الإعلانات المنشورة في حيّك، أو في محافظتك كلها إن كانت إعلانات الحي قليلة. القيمة الفعلية تعتمد على عوامل كثيرة.
      </p>
      <Estimator key={JSON.stringify(start)} entries={report?.entries ?? []} districtEntries={districtEntries} start={start} />
    </div>
  );
}
