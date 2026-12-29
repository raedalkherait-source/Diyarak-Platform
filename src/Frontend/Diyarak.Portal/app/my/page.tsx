import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { logout } from "./actions";
import { ChooseAll } from "@/components/ChooseAll";
import { bulkResultText } from "@/lib/bulkListings";
import { formatArea, formatLocation, formatPrice } from "@/lib/format";
import { label, transactionIntentLabels } from "@/lib/labels";
import { isExpired, needsConfirmationSoon } from "@/lib/listingExpiry";
import { managementFetch, type ManagementListing } from "@/lib/managementApi";
import { awaitingConfirmation, myListingFilters, myListingsApiPath, myListingsHref, myListingsPageSize, parseMyListingsView } from "@/lib/myListings";
import { firstValue, type RawSearchParams } from "@/lib/search";
import { farOffPriceText, loadPriceReports } from "@/lib/nearbyPrices";
import { notificationsFrom, type DecisionNews, type FavoriteNews, type FeaturedNews, type ReviewNews, type SearchNews } from "@/lib/notifications";
import { ownerListingStatusLabel } from "@/lib/status";
import { MoreMenu } from "@/components/MoreMenu";
import { NotificationBell } from "@/components/NotificationCenter";

export const metadata: Metadata = { title: "إعلاناتي", robots: { index: false } };

const dayFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeZone: "Asia/Damascus" });

/** When the page starts saying that the package ends; its owner gets an SMS then too (ADR-0163). */
const packageReminderMs = 7 * 86_400_000;

type Props = { searchParams: Promise<RawSearchParams> };

type MyListingsPage = { items: ManagementListing[]; hasMore: boolean; total: number; statusCounts: Record<string, number>; foundCounts: Record<string, number>; awaitingConfirmation: number };

type QuotaInfo = { quota: number; activeListings: number; remaining: number; activePackage: { packageId: string; listingQuota: number; expiresAt: string } | null };

export default async function MyListingsPage({ searchParams }: Props) {
  const params = await searchParams;
  const notice = firstValue(params.notice);
  const view = parseMyListingsView(params);
  // Independent calls, made at once so the page waits for the slowest, not for their sum (ADR-0105).
  const [result, totals, quotaResult, savedSearches, reviewNews, favoriteNews, featuredNews, decisionNews, moderation, review] = await Promise.all([
    managementFetch<MyListingsPage>(myListingsApiPath(view)),
    managementFetch<{ items: { listingId: string; views: number; contactReveals: number }[] }>("/api/market/listings/statistics?days=30"),
    managementFetch<QuotaInfo>("/api/market/quota"),
    managementFetch<{ items: SearchNews[] }>("/api/market/saved-searches"),
    managementFetch<ReviewNews>("/api/market/reviews/news"),
    managementFetch<FavoriteNews>("/api/market/favorites/news"),
    managementFetch<FeaturedNews>("/api/market/payments/news"),
    managementFetch<DecisionNews>("/api/market/decisions/news"),
    // 204 for moderators, 403 for everyone else.
    managementFetch<{ administrator: boolean }>("/api/moderation/access", { allowForbidden: true }),
    managementFetch<{ required: boolean }>("/api/market/listings/review-before-publication"),
  ]);
  const listings = result.ok ? result.value.items : [];
  const total = result.ok ? result.value.total : 0;
  const statusCounts = result.ok ? result.value.statusCounts : {};
  // Everything the owner has, whatever this page shows.
  const owned = Object.values(statusCounts).reduce((sum, count) => sum + count, 0);
  // Where the words of the search are found; without a search, the same as above.
  const foundCounts = result.ok ? result.value.foundCounts : {};
  const found = Object.values(foundCounts).reduce((sum, count) => sum + count, 0);
  const filterCounts: Record<string, number> = { ...foundCounts, [awaitingConfirmation]: result.ok ? result.value.awaitingConfirmation : 0 };
  const pages = Math.max(1, Math.ceil(total / myListingsPageSize));
  const drafts = listings.filter((listing) => listing.status === "Draft").length;
  const reviewed = review.ok && review.value.required === true;
  const bulk = bulkResultText(params);
  const now = new Date();
  const unconfirmed = listings.filter((listing) => needsConfirmationSoon(listing, now)).length;
  const expired = listings.filter(isExpired).length;
  const totalsById = new Map((totals.ok ? totals.value.items : []).map((item) => [item.listingId, item]));
  const quota = quotaResult.ok ? quotaResult.value : null;
  const isModerator = moderation.ok;
  // A closed listing keeps the price it had.
  const priced = listings.flatMap(({ listingId, status, price, context, property }) =>
    property && status !== "Closed" ? [{ listingId, status, price, transactionIntent: context?.transactionIntent, property }] : []);
  const priceReports = await loadPriceReports(priced);
  const farOff = new Map(priced.map((listing) => [listing.listingId, farOffPriceText(listing, priceReports)] as const).filter(([, text]) => text));
  const farOffDrafts = priced.filter(({ listingId, status }) => status === "Draft" && farOff.has(listingId)).length;
  const notifications = notificationsFrom(
    savedSearches.ok ? savedSearches.value.items : [],
    reviewNews.ok ? reviewNews.value : { received: [], answers: [] },
    favoriteNews.ok ? favoriteNews.value : { priceChanges: [], ended: [] },
    featuredNews.ok ? featuredNews.value : { items: [] },
    decisionNews.ok ? decisionNews.value : { items: [] },
    now,
  );

  return (
    <div className="container section">
      <div className="section-title my-title">
        <h1>إعلاناتي</h1>
        <NotificationBell notifications={notifications} />
        <div className="toolbar">
          <Link className="button" href="/my/new">+ إعلان جديد</Link>
          <Link className="button secondary" href="/my/favorites">المفضلة</Link>
          <Link className="button secondary" href="/my/searches">عمليات البحث المحفوظة</Link>
          {isModerator ? <Link className="button secondary" href="/admin">لوحة المراجعة</Link> : null}
          <MoreMenu>
            <Link href="/my/agency">مكتبي العقاري</Link>
            <Link href="/my/import">استيراد من Excel</Link>
            <Link href="/my/projects">مشاريع على المخطط</Link>
            <Link href="/my/contractor">ملف المقاول</Link>
            <Link href="/my/settings">الإعدادات</Link>
            <ActionForm action={logout}>
              <button type="submit">تسجيل الخروج</button>
            </ActionForm>
          </MoreMenu>
        </div>
      </div>

      {owned > 0 ? (() => {
        const published = statusCounts.Published ?? 0;
        const totalViews = [...totalsById.values()].reduce((sum, item) => sum + item.views, 0);
        const totalReveals = [...totalsById.values()].reduce((sum, item) => sum + item.contactReveals, 0);
        return (
          <div className="dashboard-stats">
            <div className="dash-stat"><span className="dash-stat-number">{owned}</span><span className="dash-stat-label">إجمالي الإعلانات</span></div>
            <div className="dash-stat"><span className="dash-stat-number">{published}</span><span className="dash-stat-label">منشور</span></div>
            <div className="dash-stat"><span className="dash-stat-number">{totalViews}</span><span className="dash-stat-label">مشاهدة (30 يوم)</span></div>
            <div className="dash-stat"><span className="dash-stat-number">{totalReveals}</span><span className="dash-stat-label">إظهار رقم (30 يوم)</span></div>
          </div>
        );
      })() : null}

      {quota ? (
        <div className="panel quota-bar">
          <span>الإعلانات النشطة: <strong>{quota.activeListings}</strong> / {quota.quota}</span>
          {quota.remaining === 0 ? <span className="warning" role="alert">تم استنفاد الحصة</span> : null}
          {quota.activePackage ? (
            <span className="notice">باقة {quota.activePackage.listingQuota} إعلان · تنتهي <time dateTime={quota.activePackage.expiresAt}>{new Date(quota.activePackage.expiresAt).toLocaleDateString("ar-SY-u-nu-latn")}</time></span>
          ) : (
            <span className="notice">الباقة المجانية ({quota.quota} إعلانات)</span>
          )}
          {quota.activePackage && Date.parse(quota.activePackage.expiresAt) - now.getTime() <= packageReminderMs ? (
            <p className="warning">
              تنتهي باقتك قريباً. لتجديدها <Link href="/contact">تواصل معنا</Link> قبل انتهائها.
            </p>
          ) : null}
          {quota.activeListings > quota.quota ? (
            <p className="notice">
              إعلاناتك الحالية تبقى كما هي، ولا يمكنك نشر إعلان جديد ما دام عددها {quota.quota} أو أكثر. لزيادة حصتك <Link href="/contact">تواصل معنا</Link>.
            </p>
          ) : null}
        </div>
      ) : null}

      {notice === "deleted" ? <p className="success" role="status" data-answer>تم حذف المسودة.</p> : null}

      {!result.ok ? (
        <div className="empty">تعذر تحميل إعلاناتك. حاول مجدداً.</div>
      ) : owned === 0 ? (
        <div className="empty">
          <p>لم تنشر أي إعلان بعد.</p>
          <Link className="button" href="/my/new">أضف إعلانك الأول</Link>
        </div>
      ) : (
        <>
        <div id="list" className="my-list-top">
        {bulk ? (
          <div className={bulk.failed ? "form-error" : "success"} role="status" data-answer>
            {bulk.lines.map((line) => <p key={line}>{line}</p>)}
          </div>
        ) : null}
        <form action="/my#list" className="my-search" role="search">
          <label htmlFor="my-q" className="sr-only">ابحث في إعلاناتك</label>
          {view.status ? <input type="hidden" name="status" value={view.status} /> : null}
          <input type="search" id="my-q" name="q" defaultValue={view.text} maxLength={100} placeholder="ابحث بالعنوان أو الحي أو المدينة" />
          <button className="button secondary" type="submit">بحث</button>
        </form>
        <nav className="filter-chips" aria-label="حالة الإعلانات">
          <Link href={myListingsHref({ ...view, status: "", page: 1 })} className={`chip${view.status ? "" : " active"}`} aria-current={view.status ? undefined : "page"}>الكل ({found})</Link>
          {Object.entries(myListingFilters).map(([status, name]) =>
            filterCounts[status] || view.status === status ? (
              <Link key={status} href={myListingsHref({ ...view, status, page: 1 })} className={`chip${view.status === status ? " active" : ""}`} aria-current={view.status === status ? "page" : undefined}>
                {name} ({filterCounts[status] ?? 0})
              </Link>
            ) : null)}
        </nav>
        </div>
        {view.text ? (
          <p className="my-search-result">
            <span role="status">نتائج البحث عن «{view.text}»{view.status ? ` في «${myListingFilters[view.status]}»` : ""}: {total}</span>
            <Link href={myListingsHref({ ...view, text: "", page: 1 })}>امسح البحث</Link>
          </p>
        ) : null}
        {listings.length === 0 ? (
          <div className="empty">
            <p>{total > 0 ? "لا توجد إعلانات في هذه الصفحة." : view.text && found > 0 ? "الكلمات موجودة في إعلانات بحالة أخرى." : view.text ? "لم نجد إعلاناً بهذه الكلمات." : "لا توجد إعلانات بهذه الحالة."}</p>
            {total > 0 ? (
              <Link className="button secondary" href={myListingsHref({ ...view, page: pages })}>آخر صفحة</Link>
            ) : view.text && found > 0 ? (
              <Link className="button secondary" href={myListingsHref({ ...view, status: "", page: 1 })}>اعرضها ({found})</Link>
            ) : (
              <Link className="button secondary" href="/my">كل إعلاناتي</Link>
            )}
          </div>
        ) : null}
        <form action="/my/listings/bulk" method="post">
        <input type="hidden" name="status" value={view.status} />
        <input type="hidden" name="q" value={view.text} />
        <input type="hidden" name="page" value={view.page} />
        <ul className="my-list" role="list">
          {listings.map((listing) => (
            <li key={listing.listingId} className="panel my-item">
              <div>
                {listing.status === "Draft" ? (
                  <label className="checkbox-field choose-draft">
                    <input type="checkbox" name="draft" value={`${listing.listingId}:${listing.version}`} />
                    <span>اختر<span className="sr-only">: {listing.headline ?? "إعلان بدون عنوان"}</span></span>
                  </label>
                ) : needsConfirmationSoon(listing, now) || isExpired(listing) ? (
                  <label className="checkbox-field choose-draft">
                    <input type="checkbox" name={isExpired(listing) ? "expired" : "unconfirmed"} value={`${listing.listingId}:${listing.version}`} />
                    <span>اختر<span className="sr-only">: {listing.headline ?? "إعلان بدون عنوان"}</span></span>
                  </label>
                ) : null}
                <span className={`status status-${listing.status.toLowerCase()}`}>
                  {ownerListingStatusLabel(listing)}
                </span>
                <h2>
                  <Link href={`/my/listings/${listing.listingId}`}>{listing.headline ?? "إعلان بدون عنوان"}</Link>
                </h2>
                <p className="notice">
                  {[label(transactionIntentLabels, listing.context?.transactionIntent), listing.price ? formatPrice(listing.price) : ""]
                    .filter(Boolean)
                    .join(" · ")}
                </p>
                {listing.property ? (
                  <p className="notice">{[formatLocation(listing.property.address), formatArea(listing.property.livingArea)].filter(Boolean).join(" · ")}</p>
                ) : null}
                {farOff.has(listing.listingId) ? <p className="warning">{farOff.get(listing.listingId)}</p> : null}
                {needsConfirmationSoon(listing, now) && listing.confirmBy ? (
                  <p className="warning">
                    أكّد أنه ما زال متاحاً قبل <time dateTime={listing.confirmBy}>{dayFormat.format(new Date(listing.confirmBy))}</time> كي لا يتوقف عرضه.
                  </p>
                ) : isExpired(listing) ? (
                  <p className="warning">أوقفنا عرضه لأنه لم يُؤكَّد منذ مدة. أعد تفعيله إن كان ما زال متاحاً.</p>
                ) : null}
                {listing.status !== "Draft" ? (
                  <p className="notice">
                    آخر 30 يوماً: {totalsById.get(listing.listingId)?.views ?? 0} مشاهدة · {totalsById.get(listing.listingId)?.contactReveals ?? 0} إظهار رقم
                  </p>
                ) : null}
              </div>
              <div className="toolbar">
                <Link className="button secondary" href={`/my/listings/${listing.listingId}`}>
                  {listing.status === "Draft" ? "تعديل ونشر" : listing.status === "Closed" ? "عرض" : "إدارة"}
                </Link>
                {listing.status === "Published" ? (
                  <Link className="button secondary" href={`/listings/${listing.listingId}`}>الصفحة العامة</Link>
                ) : null}
              </div>
            </li>
          ))}
        </ul>
        {unconfirmed > 0 ? (
          <section className="panel bulk-actions" aria-labelledby="confirm-title">
            <h2 id="confirm-title">إعلانات تحتاج تأكيدك</h2>
            <p className="notice">اختر ما زال متاحاً منها. ما لا تؤكده يتوقف عرضه في موعده، ويمكنك إعادة تفعيله لاحقاً.</p>
            <div className="toolbar">
              <ChooseAll name="unconfirmed">اختر كل ما يحتاج تأكيداً في الصفحة ({unconfirmed})</ChooseAll>
              <button className="button" type="submit" name="action" value="confirm">ما زالت متاحة</button>
            </div>
          </section>
        ) : null}
        {expired > 0 ? (
          <section className="panel bulk-actions" aria-labelledby="expired-title">
            <h2 id="expired-title">إعلانات أوقفناها لأنها لم تُؤكَّد</h2>
            <p className="notice">اختر ما زال متاحاً منها ليظهر للزوار من جديد.</p>
            <div className="toolbar">
              <ChooseAll name="expired">اختر كل ما أوقفناه في الصفحة ({expired})</ChooseAll>
              <button className="button" type="submit" name="action" value="resume">أعد تفعيلها</button>
            </div>
          </section>
        ) : null}
        {drafts > 0 ? (
          <section className="panel bulk-actions" aria-labelledby="bulk-title">
            <h2 id="bulk-title">المسودات التي اخترتها</h2>
            <p className="notice">
              {reviewed ? "يراجعها فريق ديارك قبل أن تظهر للزوار. " : "تظهر للزوار فوراً. "}
              ما لا صور له يُنشر بلا صور، ويمكنك إضافتها لاحقاً.
            </p>
            {farOffDrafts > 0 ? <p className="warning">مسودات في هذه الصفحة سعرها بعيد عن المعتاد: {farOffDrafts}. راجع التنبيه عند كل منها قبل أن تنشرها.</p> : null}
            <div className="toolbar">
              <ChooseAll name="draft">اختر كل مسودات الصفحة ({drafts})</ChooseAll>
              <button className="button" type="submit" name="action" value="publish">{reviewed ? "أرسلها للمراجعة" : "انشرها"}</button>
            </div>
            <details className="close-listing">
              <summary>حذف المسودات المختارة…</summary>
              <div className="danger-confirm-form">
                <label className="checkbox-field">
                  <input type="checkbox" name="confirm" value="yes" />
                  أفهم أن الحذف نهائي ويشمل الصور
                </label>
                <button type="submit" name="action" value="delete" className="button secondary danger">احذفها</button>
              </div>
            </details>
          </section>
        ) : null}
        </form>
        {listings.length > 0 && pages > 1 ? (
          <nav className="pagination" aria-label="الصفحات">
            {view.page > 1 ? <Link className="button secondary" href={myListingsHref({ ...view, page: view.page - 1 })}>→ السابق</Link> : null}
            <span className="pagination-place">صفحة {view.page} من {pages}</span>
            {view.page < pages ? <Link className="button secondary" href={myListingsHref({ ...view, page: view.page + 1 })}>التالي ←</Link> : null}
          </nav>
        ) : null}
        </>
      )}
    </div>
  );
}
