"use client";

import { useEffect, useState } from "react";

/** Offers the download of everything stored about the account (ADR-0082). */
export function ExportDataSection() {
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    setFailed(new URLSearchParams(window.location.search).get("export") === "failed");
  }, []);

  return (
    <section className="panel settings-section" aria-labelledby="export-data-title">
      <h2 id="export-data-title">تنزيل بياناتك</h2>
      <p className="notice">
        ملف JSON فيه بياناتك المحفوظة لدينا: بريدك ورقم تواصلك وجلساتك وعقاراتك وإعلاناتك وإحصاءاتها والمفضلة وعمليات البحث
        المحفوظة وتقييماتك وملف المقاول ومكتبك العقاري وطلبات الدفع. لا يتضمن ملفات الصور نفسها.
      </p>
      {failed ? <p className="form-error" role="alert">تعذّر تجهيز الملف الآن. حاول مرة أخرى بعد قليل.</p> : null}
      <a className="button secondary" href="/my/export">تنزيل نسخة من بياناتي</a>
    </section>
  );
}
