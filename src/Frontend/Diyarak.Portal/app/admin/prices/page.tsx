import type { Metadata } from "next";
import Link from "next/link";
import { acceptPrice } from "@/app/admin/actions";
import { ActionForm } from "@/components/ActionForm";
import { formatPrice } from "@/lib/format";
import { label, transactionIntentLabels } from "@/lib/labels";
import { moderationListingHref } from "@/lib/listingModeration";
import { managementFetch } from "@/lib/managementApi";
import { unusualPriceText, type UnusualPrice } from "@/lib/unusualPrices";

export const metadata: Metadata = { title: "أسعار غير معتادة", robots: { index: false } };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeZone: "Asia/Damascus" });

/** Published listings whose price is far from comparable ones: bait, or a typing mistake (ADR-0247). */
export default async function UnusualPricesPage() {
  const prices = await managementFetch<{ items: UnusualPrice[] }>("/api/moderation/unusual-prices", { allowForbidden: true });

  if (!prices.ok && prices.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>أسعار غير معتادة</h1>
      <p className="notice">
        إعلانات منشورة سعر المتر فيها أربعة أضعاف الوسيط أو أكثر، أو ربعه أو أقل، ونُشرت أو عُدّلت أو أكّدها المعلن خلال آخر 30 يوماً.
        السعر المنخفض جداً قد يكون طُعماً، والمرتفع جداً خطأ في الكتابة غالباً. وقد يكون السعر صحيحاً، فافتح الإعلان قبل أن تقرر.
        إن وجدته صحيحاً فاضغط «السعر صحيح»، فلا يظهر هنا من جديد ما لم يتغير سعر المتر.
      </p>

      {!prices.ok ? <div className="form-error" role="alert">تعذّر تحميل الأسعار. حاول مرة أخرى بعد قليل.</div> : null}
      {prices.ok && prices.value.items.length === 0 ? <div className="empty">لا توجد أسعار بعيدة عن المعتاد الآن.</div> : null}
      {prices.ok && prices.value.items.length > 0 ? (
        <ul className="my-list" role="list">
          {prices.value.items.map((item) => (
            <li key={item.listingId} className="panel moderation-item">
              <div>
                <h2><Link href={moderationListingHref(item.listingId)}>{item.headline ?? "بدون عنوان"}</Link></h2>
                <p>{unusualPriceText(item)}</p>
                <p className="notice">
                  {label(transactionIntentLabels, item.transactionIntent)} · {formatPrice(item.price)} ·{" "}
                  <time dateTime={item.since}>{dateFormat.format(new Date(item.since))}</time>
                </p>
              </div>
              {item.price.currency ? (
                <ActionForm action={acceptPrice.bind(null, item.listingId, item.transactionIntent, item.price.currency, item.pricePerSquareMeter)}>
                  <button className="button secondary" type="submit">السعر صحيح</button>
                </ActionForm>
              ) : null}
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
