import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { deleteSavedSearch, openSavedSearch, setSavedSearchAlerts } from "@/app/my/actions";
import { managementFetch } from "@/lib/managementApi";
import { firstParams, textFor } from "@/lib/pageParams";
import { savedSearchHref } from "@/lib/search";
import { asParams, conditionsBesideName } from "@/lib/widerSearch";

export const metadata: Metadata = { title: "عمليات البحث المحفوظة", robots: { index: false } };

interface SavedSearch {
  searchId: string;
  name: string;
  query: string;
  createdAt: string;
  lastSeenAt: string;
  newListingCount: number;
  newListingCountCapped: boolean;
  alertsEnabled: boolean;
  /** Whether the server sends messages at all; each one costs money (ADR-0253). */
  alertsAvailable: boolean;
}

const notices: Record<string, string> = {
  "alerts-on": "فُعّل التنبيه. ستصلك رسالة واحدة إلى بريدك في اليوم على الأكثر عند وجود إعلانات جديدة.",
  "alerts-off": "أُوقف التنبيه.",
};

type Props = { searchParams: Promise<{ notice?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeZone: "Asia/Damascus" });

export default async function SavedSearchesPage({ searchParams }: Props) {
  const { notice } = await firstParams(searchParams);
  const result = await managementFetch<{ items: SavedSearch[] }>("/api/market/saved-searches");
  const items = result.ok ? result.value.items : [];

  return (
    <div className="container section narrow">
      <div className="section-title">
        <h1>عمليات البحث المحفوظة</h1>
        <Link className="button secondary" href="/my">إعلاناتي</Link>
      </div>
      {textFor(notices, notice) ? <p className="success" role="status" data-answer>{textFor(notices, notice)}</p> : null}
      {!result.ok ? (
        <div className="empty">تعذر تحميل عمليات البحث. حاول مجدداً.</div>
      ) : items.length === 0 ? (
        <div className="empty">
          <p>لم تحفظ أي بحث بعد. ابحث عن العقار الذي تريده ثم اضغط «احفظ هذا البحث» لتعرف هنا بالإعلانات الجديدة.</p>
          <Link className="button" href="/search">ابدأ البحث</Link>
        </div>
      ) : (
        <>
        {items.some((search) => search.alertsAvailable) ? (
          <p className="notice">يمكنك تفعيل تنبيه بالبريد لكل بحث: رسالة واحدة يومياً على الأكثر تخبرك بعدد الإعلانات الجديدة.</p>
        ) : null}
        <ul className="saved-searches" role="list">
          {items.map((search) => {
            const href = savedSearchHref(search.query);
            const conditions = conditionsBesideName(asParams(new URLSearchParams(search.query)));
            return (
              <li key={search.searchId} className="panel saved-search">
                <div>
                  <h2>{search.name}</h2>
                  {conditions.length > 0 ? <p>{conditions.join(" · ")}</p> : null}
                  <p className="notice">آخر زيارة: <time dateTime={search.lastSeenAt}>{dateFormat.format(new Date(search.lastSeenAt))}</time></p>
                </div>
                {search.newListingCount > 0 ? (
                  <span className="new-count">
                    {search.newListingCountCapped ? "+99" : search.newListingCount} جديد
                  </span>
                ) : (
                  <span className="notice">لا جديد</span>
                )}
                <div className="toolbar">
                  <ActionForm action={openSavedSearch.bind(null, search.searchId, href)}>
                    <button className="button" type="submit">عرض النتائج</button>
                  </ActionForm>
                  {search.alertsAvailable ? (
                    <ActionForm action={setSavedSearchAlerts.bind(null, search.searchId, !search.alertsEnabled)}>
                      <button className="button secondary" type="submit" aria-pressed={search.alertsEnabled}>
                        {search.alertsEnabled ? "🔔 التنبيه مفعّل — إيقاف" : "🔕 تفعيل التنبيه بالبريد"}
                      </button>
                    </ActionForm>
                  ) : null}
                  <ActionForm action={deleteSavedSearch.bind(null, search.searchId)}>
                    <button className="button secondary danger" type="submit" aria-label={`حذف ${search.name}`}>حذف</button>
                  </ActionForm>
                </div>
              </li>
            );
          })}
        </ul>
        </>
      )}
    </div>
  );
}
