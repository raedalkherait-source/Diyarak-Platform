"use client";

import Link from "next/link";
import { importColumns, importProblemText, importRepeatedText } from "@/lib/importFile";
import { bulkImportCsv, type BulkImportState } from "../actions";
import { useFormAction } from "@/lib/formAction";

export default function ImportPage() {
  const [state, action, pending] = useFormAction<BulkImportState>(bulkImportCsv, (message) => ({ status: "error", message }));
  const problems = state.problems ?? [];
  const repeated = state.repeated ?? [];

  return (
    <div className="container section">
      <div className="section-title">
        <h1>استيراد إعلانات من Excel</h1>
        <Link className="button secondary" href="/my">العودة</Link>
      </div>

      <div className="panel">
        <a className="button secondary" href="/my/import/template" download>حمّل الملف الجاهز</a>
        <ol>
          <li>حمّل الملف الجاهز وافتحه في Excel.</li>
          <li>اكتب كل إعلان في صف، واحذف صف المثال. في بعض الأعمدة تختار من قائمة، والأعمدة المطلوبة عنوانها أخضر. الحد الأقصى 200 إعلان في الملف.</li>
          <li>احفظ الملف وارفعه هنا. نقرأ ملفات Excel ‏(xlsx) وملفات CSV. تُحفظ الإعلانات مسودات، ثم تنشرها أنت.</li>
          <li>يظهر للزوار <Link href="/my/settings#contact-phone">رقم التواصل المكتوب في إعداداتك</Link>، فاكتبه إن لم تكتبه بعد.</li>
        </ol>
        <details>
          <summary>ماذا أكتب في كل عمود؟</summary>
          <ul>
            {Object.entries(importColumns).map(([name, { label, required, hint }]) => (
              <li key={name}><strong>{label}</strong>{required ? " (مطلوب)" : ""}: {hint}</li>
            ))}
          </ul>
        </details>

        <form action={action} className="import-form">
          <label htmlFor="csv">ملف Excel أو CSV</label>
          <input type="file" id="csv" name="csv" accept=".xlsx,.csv,.txt,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet,text/csv,text/plain" required />
          <button className="button" type="submit" disabled={pending}>
            {pending ? "جارٍ الاستيراد..." : "استيراد"}
          </button>
        </form>

        {state.status === "error" ? (
          <p className="form-error" role="alert">{state.message}</p>
        ) : null}

        {state.status === "success" ? (
          <p className="form-success" role="status">{state.message}</p>
        ) : null}

        {repeated.length > 0 ? <p className="notice">{importRepeatedText(repeated)}</p> : null}

        {problems.length > 0 ? (
          <section className="import-result" aria-labelledby="import-problems">
            <h2 id="import-problems">صفوف لم تُحفظ: {state.failed}</h2>
            <p>صحّحها في ملفك وارفعه كاملاً مرة أخرى. الإعلانات التي حُفظت لن تتكرر.</p>
            <ul>
              {problems.map((problem, i) => <li key={i}>{importProblemText(problem)}</li>)}
            </ul>
          </section>
        ) : null}

        {state.created || repeated.length > 0 ? <Link className="button" href="/my">عرض إعلاناتي</Link> : null}
      </div>
    </div>
  );
}
