import Link from "next/link";
import { ExchangeRateButton } from "@/components/ExchangeRate";

/** What a visitor can set for themselves: only what the site then really does (ADR-0212). */
export function PreferencesForm() {
  return (
    <>
      <section className="panel settings-section">
        <h2>تحويل العملة</h2>
        <p className="notice">
          اكتب سعر الدولار بالليرة الجديدة، فيظهر تحت سعر كل إعلان ما يقابله تقريباً بالعملة الأخرى. ديارك لا يحدد سعر الصرف، والسعر الذي تكتبه يبقى في هذا المتصفح فقط.
        </p>
        <ExchangeRateButton />
      </section>

      <section className="panel settings-section">
        <h2>تنبيهات البحث</h2>
        <p className="notice">لكل بحث محفوظ تنبيه خاص به، تفعّله أو توقفه من صفحة عمليات البحث المحفوظة.</p>
        <Link className="button secondary" href="/my/searches">عمليات البحث المحفوظة</Link>
      </section>
    </>
  );
}
