import type { Metadata } from "next";
import Link from "next/link";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getPriceReport, orUnavailable, unavailable, type PriceReportEntry } from "@/lib/api";
import { governorateLabels, categoryLabels, transactionIntentLabels, label } from "@/lib/labels";
import { firstParams } from "@/lib/pageParams";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";

export const metadata: Metadata = {
  title: "أسعار العقارات في سوريا",
  description: "أسعار العقارات حسب المحافظة والمنطقة في سوريا: السعر الوسيط وسعر المتر للشقق والبيوت والأراضي والمحلات التجارية.",
  alternates: { canonical: "/prices" },
  openGraph: {
    title: "أسعار العقارات في سوريا — ديارك",
    description: "أسعار العقارات حسب المحافظة والمنطقة في سوريا: السعر الوسيط وسعر المتر.",
  },
};

const fmt = new Intl.NumberFormat("ar-SY-u-nu-latn", { maximumFractionDigits: 0 });
const fmtSmall = new Intl.NumberFormat("ar-SY-u-nu-latn", { maximumFractionDigits: 2 });

/** Rents per square metre are small: keep cents below 100 so 4.33 does not read as 4. */
function formatPerSquareMeter(value: number): string {
  return value < 100 ? fmtSmall.format(value) : fmt.format(value);
}

function groupByArea(entries: PriceReportEntry[]): Map<string, PriceReportEntry[]> {
  const map = new Map<string, PriceReportEntry[]>();
  for (const e of entries) {
    const list = map.get(e.area);
    if (list) list.push(e);
    else map.set(e.area, [e]);
  }
  return map;
}

export default async function PricesPage({
  searchParams,
}: {
  searchParams: Promise<{ governorate?: string }>;
}) {
  const { governorate } = await firstParams(searchParams);
  const report = await orUnavailable(getPriceReport(governorate));
  if (report === unavailable) return <ServiceUnavailable />;
  const entries = report?.entries ?? [];
  const grouped = groupByArea(entries);
  const isDistrict = !!governorate;
  const governorates = Object.keys(governorateLabels);

  return (
    <div className="container section">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "أسعار العقارات" },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        {isDistrict ? (
          <>
            <Link href="/prices">أسعار العقارات</Link>
            <span>›</span>
            <span>{label(governorateLabels, governorate)}</span>
          </>
        ) : (
          <span>أسعار العقارات</span>
        )}
      </nav>

      <h1>
        {isDistrict
          ? `أسعار العقارات في ${label(governorateLabels, governorate)}`
          : "أسعار العقارات حسب المحافظة"}
      </h1>
      <p className="notice">
        {isDistrict
          ? "الأسعار حسب المنطقة — بناءً على الإعلانات المنشورة حالياً."
          : "الأسعار حسب المحافظة — بناءً على الإعلانات المنشورة حالياً. اضغط على المحافظة لعرض التفاصيل حسب المنطقة."}
        {" "}«السعر الوسيط»: نصف الإعلانات أرخص منه ونصفها أغلى، فلا يرفعه سعر مبالغ فيه أو خاطئ في إعلان واحد.
        {" "}«سعر المتر» هو الوسيط أيضاً، محسوب من الإعلانات التي ذُكرت مساحتها، ويظهر عند توفر 3 منها على الأقل.
      </p>

      {isDistrict && (
        <p className="back-link">
          <Link href="/prices">← جميع المحافظات</Link>
        </p>
      )}

      {!isDistrict && (
        <div className="filter-chips">
          {governorates.map((g) => (
            <Link key={g} href={`/prices?governorate=${g}`} className="chip">
              {label(governorateLabels, g)}
            </Link>
          ))}
        </div>
      )}

      {entries.length === 0 ? (
        <div className="empty">
          لا تتوفر بيانات كافية لعرض الأسعار حالياً. يلزم 3 إعلانات على الأقل لكل فئة.
        </div>
      ) : (
        [...grouped.entries()].map(([area, areaEntries]) => (
          <section key={area} className="price-section">
            <h2 className="price-area-title">
              {isDistrict ? area : (
                <Link href={`/prices?governorate=${area}`}>
                  {label(governorateLabels, area)}
                </Link>
              )}
            </h2>
            <div className="table-wrap" role="region" aria-label={`جدول أسعار ${isDistrict ? area : label(governorateLabels, area)}`} tabIndex={0}>
              <table className="price-table">
                <caption className="sr-only">أسعار العقارات في {isDistrict ? area : label(governorateLabels, area)}</caption>
                <thead>
                  <tr>
                    <th scope="col">نوع العقار</th>
                    <th scope="col">نوع المعاملة</th>
                    <th scope="col">عدد الإعلانات</th>
                    <th scope="col">السعر الوسيط</th>
                    <th scope="col">أقل سعر</th>
                    <th scope="col">أعلى سعر</th>
                    <th scope="col">سعر المتر</th>
                    <th scope="col">العملة</th>
                  </tr>
                </thead>
                <tbody>
                  {areaEntries.map((e, i) => (
                    <tr key={i}>
                      <td>{label(categoryLabels, e.propertyCategory)}</td>
                      <td>{label(transactionIntentLabels, e.transactionIntent)}</td>
                      <td>{fmt.format(e.listingCount)}</td>
                      <td className="price-avg">{fmt.format(e.medianPrice)}</td>
                      <td>{fmt.format(e.minPrice)}</td>
                      <td>{fmt.format(e.maxPrice)}</td>
                      <td>{e.medianPricePerSquareMeter === null ? <span aria-label="غير متوفر">—</span> : formatPerSquareMeter(e.medianPricePerSquareMeter)}</td>
                      <td>{e.currency}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        ))
      )}
    </div>
  );
}
