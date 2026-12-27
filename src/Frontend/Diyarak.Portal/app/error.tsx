"use client";

import { useEffect } from "react";
import { loadAgain } from "@/lib/lostFiles";
import { isConnectionLost, reportFailedPage } from "@/lib/pageErrors";

/**
 * The button loads the page again. The reset() of Next only draws it again: with the same missing file
 * or the same failed answer of the server, so that it never helped (ADR-0144).
 */
export default function ErrorPage({ error }: { error: Error }) {
  const incomplete = isConnectionLost(error);
  useEffect(() => reportFailedPage(error), [error]);

  return (
    <div className="container section">
      <meta name="robots" content="noindex" />
      <div className="error-page" role="alert">
        <h1>{incomplete ? "لم يكتمل تحميل الصفحة" : "حدث خطأ غير متوقع"}</h1>
        <p>
          {incomplete
            ? "انقطع الاتصال قبل أن تصل كل ملفاتها. تحقق من اتصالك ثم أعد المحاولة."
            : "نعتذر عن هذا الخلل. يمكنك إعادة المحاولة أو العودة إلى الصفحة الرئيسية."}
        </p>
        <div className="error-actions">
          <button type="button" className="button" onClick={() => void loadAgain()}>إعادة المحاولة</button>
          <a className="button secondary" href="/">الصفحة الرئيسية</a>
        </div>
      </div>
    </div>
  );
}
