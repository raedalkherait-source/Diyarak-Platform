"use client";

import Link from "next/link";
import type { PriceReportEntry } from "@/lib/api";
import { dunumsText, maximumDunums, maximumSquareMeters } from "@/lib/area";
import { estimate, estimatorCategories, parseArea, type Estimate, type EstimatorStart } from "@/lib/estimator";
import { formatAmount, formatNumber } from "@/lib/format";
import { areaUnitNames, categoryLabels, governorateLabels } from "@/lib/labels";
import { useChoice } from "@/lib/useChoice";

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
export function Estimator({ entries, start }: { entries: PriceReportEntry[]; start: EstimatorStart }) {
  const { chosen: governorate, field: governorateField } = useChoice(start.governorate);
  const { chosen: category, field: categoryField } = useChoice(start.category);
  const { chosen: areaText, field: areaField } = useChoice(start.area);
  const { chosen: unit, field: unitField } = useChoice(start.unit);
  const area = parseArea(areaText, unit);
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
        <label className="field">
          المساحة
          <input
            type="text"
            inputMode="decimal"
            dir="ltr"
            maxLength={20}
            defaultValue={start.area}
            aria-invalid={area === null}
            aria-describedby="estimator-area-error"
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
