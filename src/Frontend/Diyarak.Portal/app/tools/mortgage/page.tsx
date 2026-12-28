"use client";

import Link from "next/link";
import { typedNumber } from "@/lib/typedNumber";
import { useChoice } from "@/lib/useChoice";

const fmt = new Intl.NumberFormat("ar-SY-u-nu-latn", { maximumFractionDigits: 0 });
const fmtDec = new Intl.NumberFormat("ar-SY-u-nu-latn", { maximumFractionDigits: 2 });

export default function MortgagePage() {
  const { chosen: amount, field: amountField } = useChoice("50000");
  const typed = Number(typedNumber(amount) ?? NaN);
  const readable = typed >= 0;
  const principal = readable ? typed : 0;
  const { chosen: typedYears, field: yearsField } = useChoice("20");
  const years = Number(typedYears);
  const { chosen: typedRate, field: rateField } = useChoice("5");
  const rate = Number(typedRate);

  const monthlyRate = rate / 100 / 12;
  const months = years * 12;
  const monthly = monthlyRate > 0
    ? (principal * monthlyRate * Math.pow(1 + monthlyRate, months)) / (Math.pow(1 + monthlyRate, months) - 1)
    : principal / months;
  const totalPayment = monthly * months;
  const totalInterest = totalPayment - principal;

  return (
    <div className="container section">
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link><span>›</span>
        <Link href="/tools">أدوات عقارية</Link><span>›</span>
        <span>حاسبة الأقساط</span>
      </nav>
      <h1>حاسبة الأقساط الشهرية</h1>
      <p className="notice">
        احسب القسط الشهري لقرض عقاري. الحساب تقديري وقد يختلف حسب شروط البنك.
      </p>

      <div className="calculator-layout">
        <div className="calculator-inputs">
          <label className="field">
            مبلغ القرض ($)
            <input
              type="text"
              inputMode="numeric"
              maxLength={20}
              defaultValue="50000"
              {...amountField}
              aria-invalid={!readable}
            />
            {readable ? null : <span className="field-error" role="alert">أدخل المبلغ بالأرقام، مثل 50000.</span>}
          </label>
          <label className="field">
            مدة السداد (سنوات): {years}
            <input type="range" min={1} max={30} defaultValue={20} {...yearsField} />
          </label>
          <label className="field">
            نسبة الفائدة السنوية (%): {fmtDec.format(rate)}
            <input type="range" min={0} max={20} step={0.25} defaultValue={5} {...rateField} />
          </label>
        </div>

        <div className="calculator-results panel">
          <h2>النتائج</h2>
          <dl className="calculator-summary">
            <div>
              <dt>القسط الشهري</dt>
              <dd className="price">{fmtDec.format(monthly)} $</dd>
            </div>
            <div>
              <dt>إجمالي المدفوعات</dt>
              <dd>{fmt.format(totalPayment)} $</dd>
            </div>
            <div>
              <dt>إجمالي الفوائد</dt>
              <dd>{fmt.format(totalInterest)} $</dd>
            </div>
            <div>
              <dt>عدد الأقساط</dt>
              <dd>{months} قسط</dd>
            </div>
          </dl>
        </div>
      </div>
    </div>
  );
}
