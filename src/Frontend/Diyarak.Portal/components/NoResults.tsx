import Link from "next/link";
import { AddListingLink } from "@/components/AddListing";
import { ListingCard } from "@/components/ListingCard";
import { searchListings } from "@/lib/api";
import { formatNumber } from "@/lib/format";
import { pageHref, savedSearchQuery, type RawSearchParams } from "@/lib/search";
import type { PublicListingPage } from "@/lib/types";
import { widerSearches } from "@/lib/widerSearch";

const listingsShown = 6;

/** What a search that found nothing says: which condition to drop, and what is there without it (ADR-0154). */
export async function NoResults({ params, page }: { params: RawSearchParams; page: number }) {
  if (page > 1)
    return (
      <div className="empty">
        <p>لا توجد نتائج في هذه الصفحة.</p>
        <Link className="button secondary" href={pageHref(params, 1)} rel="nofollow">إلى أول النتائج</Link>
      </div>
    );

  const filtered = savedSearchQuery(params) !== "";
  const { without, simpler } = filtered ? await widerSearches(params, searchListings) : { without: [], simpler: null };
  const closest = without[0] ?? simpler;

  if (!closest)
    return (
      <div className="empty">
        <p>{filtered ? "لا توجد نتائج مطابقة، ولا إعلانات قريبة من بحثك حالياً." : "لا توجد إعلانات منشورة بعد. كن أول من ينشر."}</p>
        {filtered ? <SaveIt /> : null}
        {filtered ? <Link className="button secondary" href="/search">كل الإعلانات</Link> : <AddListingLink />}
      </div>
    );

  return (
    <>
      <div className="empty">
        <p>لا توجد نتائج مطابقة لكل شروطك.</p>
        {without.length > 0 ? (
          <>
            <p>احذف شرطاً واحداً لترى نتائج:</p>
            <ul className="wider-searches">
              {without.map(({ href, text, result }) => (
                <li key={href}>
                  <Link className="button secondary" href={href} rel="nofollow">بلا «{text}» ({count(result)})</Link>
                </li>
              ))}
            </ul>
          </>
        ) : (
          <>
            <p>هذا أقرب بحث فيه نتائج:</p>
            <Link className="button secondary" href={closest.href} rel="nofollow">{closest.text} ({count(closest.result)})</Link>
          </>
        )}
        <SaveIt />
      </div>
      <h2>{without.length > 0 ? <>إعلانات بلا «{closest.text}»</> : closest.text}</h2>
      <div className="grid">
        {closest.result.items.slice(0, listingsShown).map((listing) => (
          <ListingCard key={listing.listingId} listing={listing} />
        ))}
      </div>
    </>
  );
}

function SaveIt() {
  return <p>اضغط «احفظ هذا البحث» في أعلى الصفحة لتتابع الإعلانات الجديدة التي تناسبه.</p>;
}

/** The API says only whether there are more than one page of them. */
function count(result: PublicListingPage): string {
  const number = formatNumber(result.items.length);
  return result.hasMore ? `أكثر من ${number}` : number;
}
