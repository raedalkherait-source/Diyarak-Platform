"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import type { PriceReportEntry } from "@/lib/api";
import { dunumsText, maximumDunums, maximumSquareMeters } from "@/lib/area";
import { districtsFor, estimate, estimatorCategories, parseArea, type Estimate, type EstimateIntent, type EstimatorStart } from "@/lib/estimator";
import { formatAmount, formatNumber } from "@/lib/format";
import { areaUnitNames, categoryLabels, governorateLabels } from "@/lib/labels";
import { useChoice } from "@/lib/useChoice";

function EstimateResult({ title, result, place }: { title: string; result: Estimate | null; place: string }) {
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
          <div>
            <dt>من إعلانات</dt>
            <dd>{place}</dd>
          </div>
        </dl>
      ) : (
        <p className="notice">لا تتوفر بيانات كافية: يلزم 3 إعلانات منشورة على الأقل من هذا النوع في المحافظة، مذكورة مساحتها.</p>
      )}
    </div>
  );
}

/**
 * The estimator form; `entries` is the governorate price report loaded by the page, and `districtEntries` the one of
 * the governorate that it starts with. The districts of another governorate are fetched when it is chosen (ADR-0235).
 */
export function Estimator({ entries, districtEntries, start }: { entries: PriceReportEntry[]; districtEntries: PriceReportEntry[]; start: EstimatorStart }) {
  const { chosen: governorate, field: governorateField } = useChoice(start.governorate);
  const [near, setNear] = useState({ governorate: start.governorate, entries: districtEntries });
  const { chosen: district, field: districtField } = useChoice(start.district);
  const { chosen: category, field: categoryField } = useChoice(start.category);
  const { chosen: areaText, field: areaField } = useChoice(start.area);
  const { chosen: unit, field: unitField } = useChoice(start.unit);
  const area = parseArea(areaText, unit);
  const nearby = near.governorate === governorate ? near.entries : [];
  const districts = districtsFor(nearby, category);

  useEffect(() => {
    if (near.governorate === governorate) return;
    let cancelled = false;
    fetch(`/api/prices/${governorate}`)
      .then((response) => (response.ok ? response.json() : Promise.reject(new Error(`status ${response.status}`))))
      // Without the districts the estimate comes from the whole governorate.
      .then((body: { entries: PriceReportEntry[] }) => body.entries, () => [])
      .then((found) => !cancelled && setNear({ governorate, entries: found }));
    return () => {
      cancelled = true;
    };
  }, [governorate, near.governorate]);

  /** From the district when enough is known there, otherwise from the whole governorate. */
  const result = (title: string, intent: EstimateIntent) => {
    const local = districts.includes(district) ? estimate(nearby, district, category, intent, area) : null;
    return (
      <EstimateResult
        title={title}
        result={local ?? estimate(entries, governorate, category, intent, area)}
        place={local ? district : `كل محافظة ${governorateLabels[governorate]}`}
      />
    );
  };

  const converted = unit === "Dunum" ? dunumsText(areaText) : "";

  return (
    <div className="calculator-layout">
      <div className="calculator-inputs">
        <label className="field">
          المحافظة
          <select defaultValue={start.governorate} {...governorateField}>
            {Object.entries(governorateLabels).map(([key, name]) => <option key={key} value={key}>{name}</option>)}
          </select>
        </label>
        <label className="field">
          نوع العقار
          <select defaultValue={start.category} {...categoryField}>
            {estimatorCategories.map((key) => <option key={key} value={key}>{categoryLabels[key]}</option>)}
          </select>
        </label>
        {districts.length > 0 ? (
          <label className="field">
            الحي أو المدينة
            {/* Another list of districts is another field. */}
            <select key={`${governorate} ${category}`} defaultValue={district} {...districtField}>
              <option value="">كل المحافظة</option>
              {districts.map((name) => <option key={name} value={name}>{name}</option>)}
            </select>
          </label>
        ) : null}
        <label className="field">
          المساحة
          <input
            type="text"
            inputMode="decimal"
            dir="ltr"
            maxLength={20}
            defaultValue={start.area}
            aria-invalid={area === null}
            aria-describedby={area === null ? "estimator-area-error" : undefined}
            {...areaField}
          />
          {converted ? <span>{converted}</span> : null}
        </label>
        <label className="field">
          وحدة المساحة
          <select defaultValue={start.unit} {...unitField}>
            {Object.entries(areaUnitNames).map(([key, name]) => <option key={key} value={key}>{name}</option>)}
          </select>
        </label>
        {area === null ? (
          <p id="estimator-area-error" className="form-error" role="alert">أدخل مساحة {unit === "Dunum" ? `بين 0.01 و${formatNumber(maximumDunums)} دونم` : `بين 1 و${formatNumber(maximumSquareMeters)} م²`}.</p>
        ) : null}
      </div>

      <div className="calculator-results panel" aria-live="polite">
        <h2>التقدير</h2>
        {result("قيمة البيع", "Sell")}
        {result("الإيجار الشهري", "Rent")}
        <p className="notice disclaimer">
          تقدير تقريبي من السعر الوسيط للمتر في الإعلانات المنشورة حالياً، وليس تقييماً رسمياً. تعتمد القيمة الفعلية على
          الموقع الدقيق والإكساء والطابق وعوامل أخرى.{" "}
          <Link href={`/prices?governorate=${governorate}`}>أسعار المناطق في {governorateLabels[governorate]}</Link>
        </p>
      </div>
    </div>
  );
}
