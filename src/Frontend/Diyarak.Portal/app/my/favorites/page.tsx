import type { Metadata } from "next";
import Link from "next/link";
import { ListingCard } from "@/components/ListingCard";
import { managementFetch } from "@/lib/managementApi";
import { firstParams, textFor } from "@/lib/pageParams";
import { closureReasonLabels } from "@/lib/status";
import type { PublicListingPage } from "@/lib/types";

export const metadata: Metadata = { title: "المفضلة", robots: { index: false } };

/** A saved listing that was sold or rented in the last 90 days (ADR-0113). */
interface EndedFavorite {
  listingId: string;
  headline: string;
  reason: "Sold" | "Rented";
  savedAt: string;
}

const notices: Record<string, [string, "success" | "form-error"]> = {
  removed: ["تمت إزالة الإعلان من المفضلة.", "success"],
  "remove-failed": ["تعذرت إزالة الإعلان. حاول مجدداً.", "form-error"],
};

export default async function FavoritesPage({ searchParams }: { searchParams: Promise<{ notice?: string }> }) {
  const { notice } = await firstParams(searchParams);
  const [first, endedResult] = await Promise.all([
    managementFetch<PublicListingPage>("/api/market/favorites?pageSize=100"),
    managementFetch<{ items: EndedFavorite[] }>("/api/market/favorites/ended"),
  ]);
  // Up to 200 can be saved, and a page of the API holds 100.
  const second = first.ok && first.value.hasMore ? await managementFetch<PublicListingPage>("/api/market/favorites?page=2&pageSize=100") : null;
  const items = first.ok ? [...first.value.items, ...(second?.ok ? second.value.items : [])] : [];
  const ended = endedResult.ok ? endedResult.value.items : [];
  const shownNotice = textFor(notices, notice);

  return (
    <div className="container section">
      <div className="section-title">
        <h1>المفضلة</h1>
        <Link className="button secondary" href="/my">إعلاناتي</Link>
      </div>
      {!first.ok ? (
        <div className="empty">تعذر تحميل المفضلة. حاول مجدداً.</div>
      ) : items.length === 0 ? (
        <div className="empty">
          <p>لا إعلانات متاحة في مفضلتك الآن. اضغط «احفظ الإعلان» في صفحة أي عقار يعجبك.</p>
          <Link className="button" href="/search">تصفح العقارات</Link>
        </div>
      ) : (
        <>
          <p className="notice">الإعلانات المتوقفة مؤقتاً لا تظهر هنا، وتعود إن أُعيد نشرها.</p>
          <div className="grid">
            {items.map((listing) => (
              <ListingCard key={listing.listingId} listing={listing} />
            ))}
          </div>
          {second?.ok === false ? <p className="form-error" role="alert">تعذر تحميل بقية المفضلة. حدّث الصفحة.</p> : null}
        </>
      )}

      {shownNotice ? <p id="notice" className={shownNotice[1]} role="status" data-answer>{shownNotice[0]}</p> : null}
      {first.ok && !endedResult.ok ? <p className="form-error" role="alert">تعذر تحميل ما بيع أو أُجّر من مفضلتك. حدّث الصفحة.</p> : null}
      {ended.length > 0 ? (
        <section className="ended-favorites" aria-labelledby="ended-title">
          <h2 id="ended-title">بيعت أو أُجّرت</h2>
          <p className="notice">إعلانات حفظتها وانتهت. لا تُحتسب من الحد الأقصى للمحفوظات، وتختفي من هنا بعد 90 يوماً من انتهائها.</p>
          <ul className="my-list" role="list">
            {ended.map((listing) => (
              <li key={listing.listingId} className="panel my-item">
                <div>
                  <span className="status status-closed">{closureReasonLabels[listing.reason]}</span>
                  <h3><Link href={`/listings/${listing.listingId}`}>{listing.headline}</Link></h3>
                </div>
                <form method="post" action="/my/favorites/remove">
                  <button className="button secondary" type="submit" name="listingId" value={listing.listingId}>
                    إزالة<span className="sr-only"> «{listing.headline}» من المفضلة</span>
                  </button>
                </form>
              </li>
            ))}
          </ul>
        </section>
      ) : null}
    </div>
  );
}
