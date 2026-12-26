"use client";

import { useEffect } from "react";
import { reportFailedPage } from "@/lib/pageErrors";

export default function GlobalError({ error }: { error: Error }) {
  useEffect(() => reportFailedPage(error), [error]);

  return (
    <html lang="ar" dir="rtl">
      <head>
        <meta charSet="utf-8" />
        <meta name="viewport" content="width=device-width, initial-scale=1" />
        <title>خطأ — ديارك</title>
      </head>
      <body style={{ fontFamily: "system-ui, sans-serif", margin: 0, padding: "60px 16px", textAlign: "center" }}>
        <div role="alert">
        <h1 style={{ fontSize: "1.5rem", margin: "0 0 8px" }}>حدث خطأ غير متوقع</h1>
        <p style={{ color: "#666", margin: "0 0 24px" }}>نعتذر عن هذا الخلل. يمكنك إعادة المحاولة.</p>
        <button type="button" onClick={() => window.location.reload()} style={{ padding: "10px 24px", fontSize: "1rem", cursor: "pointer" }}>
          إعادة المحاولة
        </button>
        </div>
      </body>
    </html>
  );
}
