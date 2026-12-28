import type { Metadata } from "next";
import Link from "next/link";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getPriceReport, orNull, orUnavailable, unavailable, type PriceReportEntry } from "@/lib/api";
import { currencySymbol } from "@/lib/format";
import { governorateLabels, categoryLabels, transactionIntentLabels, label } from "@/lib/labels";
import { firstParams, textFor } from "@/lib/pageParams";
import { breadcrumbStructuredData, listPageMetadata } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";

type Props = { searchParams: Promise<{ governorate?: string }> };

export async function generateMetadata({ searchParams }: Props): Promise<Metadata> {
  const { governorate } = await firstParams(searchParams);
  const place = textFor(governorateLabels, governorate);
  const report = await orNull(getPriceReport(governorate));
  return listPageMetadata({
    title: `أسعار العقارات في ${place ?? "سوريا"}`,
    description: `أسعار العقارات ${place ? `في ${place} حسب المنطقة` : "حسب المحافظة والمنطقة في سوريا"}: السعر الوسيط وسعر المتر للشقق والبيوت والأراضي والمحلات التجارية.`,
    path: place ? `/prices?governorate=${governorate}` : "/prices",
    indexable: !governorate || (place !== undefined && report?.entries.length !== 0),
  });
}

const fmt = new Intl.NumberFormat("ar-SY-u-nu-latn", { maximumFractionDigits: 0 });
const fmtSmall = new Intl.NumberFormat("ar-SY-u-nu-latn", { maximumFractionDigits: 2 });

const columns = {
  median: "السعر الوسيط",
  perSquareMeter: "سعر المتر",
  lowest: "أقل سعر",
  highest: "أعلى سعر",
  count: "عدد الإعلانات",
};

const amount = (value: number, currency: string) => `${fmt.format(value)} ${currencySymbol(currency)}`;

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

export default async function PricesPage({ searchParams }: Props) {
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
        {" "}أسعار الإيجار كلها عن شهر واحد: السنوي مقسوم على 12، واليومي مضروب في 30.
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
              {/* The roles stay when the styles turn each row into a card on a phone (ADR-0178). */}
              <table className="price-table" role="table">
                <caption className="sr-only">أسعار العقارات في {isDistrict ? area : label(governorateLabels, area)}</caption>
                <thead role="rowgroup">
                  <tr role="row">
                    <th scope="col" role="columnheader">العقار</th>
                    <th scope="col" role="columnheader">{columns.median}</th>
                    <th scope="col" role="columnheader">{columns.perSquareMeter}</th>
                    <th scope="col" role="columnheader">{columns.lowest}</th>
                    <th scope="col" role="columnheader">{columns.highest}</th>
                    <th scope="col" role="columnheader">{columns.count}</th>
                  </tr>
                </thead>
                <tbody role="rowgroup">
                  {areaEntries.map((e) => (
                    <tr key={`${e.propertyCategory} ${e.transactionIntent} ${e.currency}`} role="row">
                      <th scope="row" role="rowheader">{label(categoryLabels, e.propertyCategory)} {label(transactionIntentLabels, e.transactionIntent)}</th>
                      <td role="cell" data-label={columns.median} className="price-avg">{amount(e.medianPrice, e.currency)}</td>
                      <td role="cell" data-label={columns.perSquareMeter}>{e.medianPricePerSquareMeter === null ? <><span aria-hidden="true">—</span><span className="sr-only">غير متوفر</span></> : `${formatPerSquareMeter(e.medianPricePerSquareMeter)} ${currencySymbol(e.currency)}`}</td>
                      <td role="cell" data-label={columns.lowest}>{amount(e.minPrice, e.currency)}</td>
                      <td role="cell" data-label={columns.highest}>{amount(e.maxPrice, e.currency)}</td>
                      <td role="cell" data-label={columns.count}>{fmt.format(e.listingCount)}</td>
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
