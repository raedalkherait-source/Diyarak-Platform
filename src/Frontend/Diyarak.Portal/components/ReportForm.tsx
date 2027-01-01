"use client";

import { useId, useState } from "react";
import { useEarlyPress } from "@/lib/useEarlyPress";

interface ReportFormProps {
  /** The same-origin route the report is posted to. */
  url: string;
  /** API reason names and their Arabic labels. */
  reasons: Record<string, string>;
  /** The text that opens the form. */
  summary: string;
  className?: string;
}

/** A folded report form for anonymous visitors, posted with fetch so the page is not refreshed. */
export function ReportForm({ url, reasons, summary, className = "report" }: ReportFormProps) {
  const [state, setState] = useState<"idle" | "sending" | "sent" | "error" | "limited">("idle");
  const id = useId();
  const early = useEarlyPress<HTMLFormElement>();

  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setState("sending");
    try {
      const response = await fetch(url, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ reason: form.get("reason"), comment: form.get("comment") || undefined }),
      });
      setState(response.ok ? "sent" : response.status === 429 ? "limited" : "error");
    } catch {
      setState("error");
    }
  }

  if (state === "sent") return <p className="success" role="status">شكراً، وصل بلاغك وسيراجعه فريق ديارك.</p>;

  return (
    <details className={className}>
      <summary>{summary}</summary>
      <form ref={early} data-early="" onSubmit={submit} className="report-form">
        <label className="field" htmlFor={`${id}-reason`}>
          السبب
          <select id={`${id}-reason`} name="reason" required defaultValue="">
            <option value="" disabled>اختر السبب</option>
            {Object.entries(reasons).map(([value, text]) => (
              <option key={value} value={value}>{text}</option>
            ))}
          </select>
        </label>
        <label className="field" htmlFor={`${id}-comment`}>
          تفاصيل (اختياري)
          <textarea id={`${id}-comment`} name="comment" maxLength={500} rows={3} />
        </label>
        <button className="button secondary" type="submit" disabled={state === "sending"}>
          {state === "sending" ? "جارٍ الإرسال…" : "إرسال البلاغ"}
        </button>
        {state === "error" ? <p className="form-error" role="alert">تعذر إرسال البلاغ. حاول مجدداً.</p> : null}
        {state === "limited" ? <p className="form-error" role="alert">أرسلت بلاغات كثيرة. حاول لاحقاً.</p> : null}
      </form>
    </details>
  );
}
