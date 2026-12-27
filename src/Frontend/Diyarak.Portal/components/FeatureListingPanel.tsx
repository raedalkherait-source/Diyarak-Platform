"use client";

import { useState } from "react";
import { formatAmount, formatDays } from "@/lib/format";
import { useFormPost } from "@/lib/formClient";
import { useShownAnswer } from "@/lib/formErrors";
import { listingFormUrl, paymentFailed, type PaymentFormState } from "@/lib/listingFormStates";
import { label } from "@/lib/labels";

export interface PaymentCatalog {
  products: { product: string; days: number; amount: number; currency: string }[];
  methods: { method: string; instructions: string }[];
}

export interface PaymentOrderView {
  orderId: string;
  listingId: string;
  days: number;
  amount: number;
  currency: string;
  method: string;
  reference: string;
  status: "Pending" | "Paid" | "Rejected";
  decisionNote: string | null;
  createdAt: string;
  /** Only in the moderators' list; missing when the listing is gone (ADR-0115). */
  listingStatus?: string;
}

const methodLabels: Record<string, string> = {
  BankTransfer: "تحويل مصرفي",
  SyriatelCash: "Syriatel Cash",
  MtnCash: "MTN Cash",
};

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeZone: "Asia/Damascus" });

/** What the owner sees of a payment after its listing left the search results (ADR-0115). */
export function FeaturedPaymentStatus({ closed, featuredUntil, order }: { closed: boolean; featuredUntil: string | null; order?: PaymentOrderView }) {
  const running = featuredUntil && !closed;
  if (!running && order?.status !== "Pending" && order?.status !== "Rejected") return null;

  return (
    <section className="panel feature-panel">
      <h2>تمييز الإعلان</h2>
      {running ? (
        <p className="notice">
          مدة التمييز مستمرة حتى <time dateTime={featuredUntil}>{dateFormat.format(new Date(featuredUntil))}</time>، لكن الإعلان لا يظهر للزوار الآن.
        </p>
      ) : null}
      {order?.status === "Pending" ? (
        <p className="notice" role="status">
          <PendingOrderText order={order} />{" "}
          {closed
            ? "انتهى الإعلان، فلن يبدأ التمييز. ستجد رد فريق ديارك هنا."
            : "يبدأ التمييز بعد تأكيد وصول المبلغ وعودة إعلانك للظهور، فلا تضيع أيامه."}
        </p>
      ) : null}
      <RejectedOrder order={order} />
    </section>
  );
}

function PendingOrderText({ order }: { order: PaymentOrderView }) {
  return (
    <>
      طلب دفع قيد المراجعة: {formatDays(order.days)} · {formatAmount(order.amount, order.currency)} · {label(methodLabels, order.method)} · رقم
      العملية <bdi>{order.reference}</bdi>.
    </>
  );
}

/** Only the latest order: an old rejection means nothing after a later payment was accepted. */
function RejectedOrder({ order }: { order?: PaymentOrderView }) {
  return order?.status === "Rejected" ? <p className="form-error" role="alert">رُفض الطلب السابق: {order.decisionNote}</p> : null;
}

/** Order a featured period: choose a duration and a local payment method, pay, enter the reference. */
export function FeatureListingPanel({
  listingId,
  catalog,
  featuredUntil,
  order,
}: {
  listingId: string;
  catalog: PaymentCatalog;
  featuredUntil: string | null;
  /** The latest order for this listing. */
  order?: PaymentOrderView;
}) {
  const { state, pending, onSubmit } = useFormPost<PaymentFormState>(listingFormUrl(listingId, "payment"), paymentFailed);
  const form = useShownAnswer(state);
  const [method, setMethod] = useState(catalog.methods[0]?.method ?? "");
  const instructions = catalog.methods.find((item) => item.method === method)?.instructions;

  return (
    <section className="panel feature-panel">
      <h2>ميّز إعلانك</h2>
      {featuredUntil ? (
        <p className="success" role="status">★ إعلانك مميز ويظهر أولاً في نتائج البحث حتى <time dateTime={featuredUntil}>{dateFormat.format(new Date(featuredUntil))}</time>.</p>
      ) : (
        <p className="notice">الإعلانات المميزة تظهر أولاً في نتائج البحث وعليها شارة «مميز».</p>
      )}

      {order?.status === "Pending" ? (
        <p className="notice" role="status">
          <PendingOrderText order={order} /> سيُفعّل التمييز بعد تأكيد وصول المبلغ.
        </p>
      ) : (
        <>
          <RejectedOrder order={order} />
          {/* Closed at first: its fields look like something that the listing needs (ADR-0183). */}
          <details className="manage-disclosure" open={order?.status === "Rejected"}>
            <summary>{featuredUntil ? "مدّد التمييز" : "اختر المدة وطريقة الدفع"}</summary>
            <form ref={form} method="post" action={listingFormUrl(listingId, "payment")} onSubmit={onSubmit} className="listing-form" noValidate>
              {state.status === "error" ? <p className="form-error" role="alert">{state.message}</p> : null}
              <div className="intent-tabs" role="radiogroup" aria-label="مدة التمييز">
                {catalog.products.map((product, index) => (
                  <label key={product.product}>
                    <input type="radio" name="product" value={product.product} defaultChecked={index === 0} />
                    <span>
                      {formatDays(product.days)} — {formatAmount(product.amount, product.currency)}
                    </span>
                  </label>
                ))}
              </div>
              <label className="field">
                طريقة الدفع
                <select name="method" value={method} onChange={(event) => setMethod(event.target.value)}>
                  {catalog.methods.map((item) => (
                    <option key={item.method} value={item.method}>{label(methodLabels, item.method)}</option>
                  ))}
                </select>
              </label>
              {instructions ? <p className="payment-instructions">{instructions}</p> : null}
              <label className="field">
                رقم العملية أو الحوالة *
                <input name="reference" maxLength={60} enterKeyHint="done" required dir="ltr" spellCheck={false} autoCapitalize="off" />
              </label>
              <button className="button" type="submit" disabled={pending}>{pending ? "جارٍ الإرسال…" : "أرسلت المبلغ — تأكيد الطلب"}</button>
            </form>
          </details>
        </>
      )}
    </section>
  );
}
