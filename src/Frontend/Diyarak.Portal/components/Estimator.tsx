"use client";

import { useState } from "react";
import Link from "next/link";
import type { PriceReportEntry } from "@/lib/api";
import { estimate, estimatorCategories, parseArea, type Estimate } from "@/lib/estimator";
import { formatAmount, formatNumber } from "@/lib/format";
import { categoryLabels, governorateLabels } from "@/lib/labels";

function EstimateResult({ title, result }: { title: string; result: Estimate | null }) {
  return (
    <div className="estimate-result">
      <h3>{title}</h3>
      {result ? (
        <dl className="calculator-summary">
          <div>
            <dt>القيمة التقديرية</dt>
            <dd className="price">{formatAmount(result.total, result.currency)}</dd>
          </div>
          <div>
            <dt>السعر الوسيط للمتر المربع</dt>
            <dd>{formatAmount(result.perSquareMeter, result.currency)}/م²</dd>
          </div>
          <div>
            <dt>الإعلانات المرجعية</dt>
            <dd>{formatNumber(result.listings)}</dd>
          </div>
        </dl>
      ) : (
        <p className="notice">لا تتوفر بيانات كافية: يلزم 3 إعلانات منشورة على الأقل من هذا النوع في المحافظة، مذكورة مساحتها.</p>
      )}
    </div>
  );
}

/** The estimator form; `entries` is the governorate price report loaded by the page. */
export function Estimator({ entries }: { entries: PriceReportEntry[] }) {
  const [governorate, setGovernorate] = useState("Damascus");
  const [category, setCategory] = useState<string>("Apartment");
  const [areaText, setAreaText] = useState("100");
  const area = parseArea(areaText);

  return (
    <div className="calculator-layout">
      <div className="calculator-inputs">
        <label className="field">
          المحافظة
          <select value={governorate} onChange={(e) => setGovernorate(e.target.value)}>
            {Object.entries(governorateLabels).map(([key, name]) => <option key={key} value={key}>{name}</option>)}
          </select>
        </label>
        <label className="field">
          نوع العقار
          <select value={category} onChange={(e) => setCategory(e.target.value)}>
            {estimatorCategories.map((key) => <option key={key} value={key}>{categoryLabels[key]}</option>)}
          </select>
        </label>
        <label className="field">
          المساحة (م²)
          <input
            type="text"
            inputMode="decimal"
            dir="ltr"
            maxLength={9}
            value={areaText}
            aria-invalid={area === null}
            aria-describedby="estimator-area-error"
            onChange={(e) => setAreaText(e.target.value)}
          />
        </label>
        {area === null ? (
          <p id="estimator-area-error" className="form-error" role="alert">أدخل مساحة بين 1 و{formatNumber(100_000)} م².</p>
        ) : null}
      </div>

      <div className="calculator-results panel" aria-live="polite">
        <h2>التقدير</h2>
        <EstimateResult title="قيمة البيع" result={estimate(entries, governorate, category, "Sell", area)} />
        <EstimateResult title="الإيجار الشهري" result={estimate(entries, governorate, category, "Rent", area)} />
        <p className="notice disclaimer">
          تقدير تقريبي من السعر الوسيط للمتر في الإعلانات المنشورة حالياً، وليس تقييماً رسمياً. تعتمد القيمة الفعلية على
          الموقع الدقيق والإكساء والطابق وعوامل أخرى.{" "}
          <Link href={`/prices?governorate=${governorate}`}>أسعار المناطق في {governorateLabels[governorate]}</Link>
        </p>
      </div>
    </div>
  );
}
