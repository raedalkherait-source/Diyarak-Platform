"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";

/** Friendly state shown when the API is down or too slow; the page stays usable and can retry. */
export function ServiceUnavailable() {
  const router = useRouter();
  return (
    <div className="container section">
      {/* Hoisted into <head>: a temporary outage must never be indexed as the page's content. */}
      <meta name="robots" content="noindex" />
      <div className="error-page" role="alert">
        <h1>الخدمة غير متاحة مؤقتاً</h1>
        <p>تعذر تحميل هذه الصفحة حالياً لأن الخدمة لا تستجيب. حاول مرة أخرى بعد قليل.</p>
        <div className="error-actions">
          <button type="button" className="button" onClick={() => router.refresh()}>إعادة المحاولة</button>
          <Link className="button secondary" href="/">الصفحة الرئيسية</Link>
        </div>
      </div>
    </div>
  );
}
