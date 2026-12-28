import type { Metadata } from "next";
import Link from "next/link";
import { CategoryFilter } from "@/components/CategoryFilter";
import { FiltersDisclosure } from "@/components/FiltersDisclosure";
import { ListingCard } from "@/components/ListingCard";
import { ResultsMap } from "@/components/ListingMaps";
import { NoResults } from "@/components/NoResults";
import { SaveSearchButton } from "@/components/SaveSearchButton";
import { getSessionToken } from "@/lib/session";
import { mapConfig } from "@/lib/map";
import { Options } from "@/components/Options";
import { ApiUnavailableError, orNull, searchListings } from "@/lib/api";
import { formatFloor } from "@/lib/format";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";
import {
  featureLabels,
  finishingLevelLabels,
  legalTitleLabels,
  transactionIntentLabels,
  areaUnitNames,
} from "@/lib/labels";
import { isIndexableSearch, listPageMetadata, searchLandingHref } from "@/lib/seo";
import { kindsWithout, kindsWithoutFeature } from "@/lib/propertyKinds";
import { chosenPlace, firstValue, pageHref, parseBbox, savedSearchHref, savedSearchQuery, searchWithArea, priceOrderNote, searchFloors, searchPlaces, sortOptions, toApiQuery, unreadNumbers, type RawSearchParams } from "@/lib/search";
import { SearchRecorder } from "@/components/SearchHistory";
import { ExchangeRateButton } from "@/components/ExchangeRate";
import type { PublicListingPage } from "@/lib/types";
import { describeSearch, describeWholeSearch, searchConditions } from "@/lib/widerSearch";
import { isRent } from "@/lib/listingForm";

type Props = { searchParams: Promise<RawSearchParams> };

export async function generateMetadata({ searchParams }: Props): Promise<Metadata> {
  const params = await searchParams;
  const title = describeSearch(params);
  // Only simple landing combinations with a result are indexed; the others stay crawlable but unindexed.
  // The page itself asks the same, and one answer serves both.
  const found = isIndexableSearch(params) ? await orNull(searchListings(toApiQuery(params))) : null;
  return listPageMetadata({
    title,
    description: `${title}: أسعار وصور وأرقام تواصل من المالكين والمكاتب العقارية على ديارك.`,
    path: searchLandingHref(params),
    indexable: isIndexableSearch(params) && found?.items.length !== 0,
  });
}

export default async function SearchPage({ searchParams }: Props) {
  const params = await searchParams;
  const query = toApiQuery(params);
  const page = Number(query.get("page"));

  let result: PublicListingPage | null = null;
  let unavailable = false;

  try {
    result = await searchListings(query);
  } catch (error) {
    if (!(error instanceof ApiUnavailableError)) throw error;
    unavailable = true;
  }

  const value = (key: string) => firstValue(params[key]);
  const ignored = unreadNumbers(params);
  const conditions = searchConditions(params);

  const orderNote = priceOrderNote(params);

  const searchQuery = searchWithArea(query.toString(), parseBbox(firstValue(params.bbox))).replace(/^\/search\??/, "");
  const features = query.getAll("propertyFeature");

  return (
    <div className="container search-layout">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "البحث" },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <span>البحث</span>
      </nav>
      {conditions.length > 0 && <SearchRecorder query={searchQuery} label={describeWholeSearch(params)} />}
      <FiltersDisclosure activeCount={conditions.length}>
      {/* A condition taken back below also leaves the form, which keeps what was typed otherwise. */}
      <form key={searchQuery} className="filters" action="/search" method="get" aria-label="تصفية النتائج">
        <h2>تصفية النتائج</h2>
        <label className="field">
          نوع العرض
          <select name="transactionIntent" defaultValue={value("transactionIntent")}>
            <Options labels={transactionIntentLabels} placeholder="الكل" />
          </select>
        </label>
        <CategoryFilter category={value("propertyCategory")} subtype={value("commercialSubtype")} />
        <label className="field">
          المحافظة
          <select name="governorate" defaultValue={chosenPlace(params)}>
            <Options labels={searchPlaces} placeholder="كل المحافظات" />
          </select>
        </label>
        <label className="field">
          الحي أو المدينة
          <input name="district" defaultValue={value("district")} maxLength={100} enterKeyHint="search" />
        </label>
        <label className="field">
          كلمة في الإعلان
          <input name="q" defaultValue={value("q")} maxLength={100} placeholder="مثال: مصعد" enterKeyHint="search" />
        </label>
        <div className="row">
          <label className="field">
            السعر من
            <input name="priceMin" inputMode="numeric" maxLength={20} defaultValue={value("priceMin")} />
          </label>
          <label className="field">
            إلى
            <input name="priceMax" inputMode="numeric" maxLength={20} aria-label="السعر إلى" defaultValue={value("priceMax")} />
          </label>
        </div>
        {isRent(value("transactionIntent")) ? <p className="notice">سعر الإيجار هنا عن شهر، ونحوّل إليه السنوي واليومي.</p> : null}
        <label className="field">
          العملة
          <select name="priceCurrency" defaultValue={value("priceCurrency") || "USD"}>
            <option value="USD">دولار أمريكي</option>
            <option value="SYP">ليرة سورية جديدة</option>
          </select>
        </label>
        <label className="checkbox">
          <input type="checkbox" name="negotiable" value="true" defaultChecked={query.has("negotiable")} /> السعر قابل للتفاوض
        </label>
        <label className="field">
          الوضع القانوني
          <select name="legalTitleType" defaultValue={value("legalTitleType")}>
            <Options labels={legalTitleLabels} placeholder="الكل" />
          </select>
        </label>
        <label className="field" data-without={kindsWithout("finishingLevel")}>
          الإكساء
          <select name="finishingLevel" defaultValue={value("finishingLevel")}>
            <Options labels={finishingLevelLabels} placeholder="الكل" />
          </select>
        </label>
        <div className="row" data-without={kindsWithout("bedroomCount")}>
          <label className="field">
            غرف النوم من
            <input name="bedroomCountMin" inputMode="numeric" maxLength={4} defaultValue={value("bedroomCountMin")} />
          </label>
          <label className="field">
            الحمامات من
            <input name="bathroomCountMin" inputMode="numeric" maxLength={4} defaultValue={value("bathroomCountMin")} />
          </label>
        </div>
        <div className="row" data-without={kindsWithout("floorNumber")}>
          <label className="field">
            الطابق من
            <FloorChoice name="floorMin" value={value("floorMin")} />
          </label>
          <label className="field">
            إلى
            <FloorChoice name="floorMax" value={value("floorMax")} label="الطابق إلى" />
          </label>
        </div>
        <label className="field" data-without={kindsWithout("parkingSpaceCount")}>
          مواقف السيارات من
          <input name="parkingSpaceCountMin" inputMode="numeric" maxLength={4} defaultValue={value("parkingSpaceCountMin")} />
        </label>
        <label className="field" data-without={kindsWithout("constructionYear")}>
          سنة البناء من
          <input name="constructionYearMin" inputMode="numeric" maxLength={6} placeholder="مثال: 2010" defaultValue={value("constructionYearMin")} />
        </label>
        <div className="row">
          <label className="field">
            المساحة من
            <input name="livingAreaMin" inputMode="decimal" maxLength={10} defaultValue={value("livingAreaMin")} />
          </label>
          <label className="field">
            إلى
            <input name="livingAreaMax" inputMode="decimal" maxLength={10} aria-label="المساحة إلى" defaultValue={value("livingAreaMax")} />
          </label>
        </div>
        <label className="field">
          وحدة المساحة
          <select name="livingAreaUnit" defaultValue={value("livingAreaUnit") || "SquareMeter"}>
            {Object.entries(areaUnitNames).map(([unit, name]) => <option key={unit} value={unit}>{name}</option>)}
          </select>
        </label>
        <label className="field">
          جاهز للاستلام بتاريخ
          <input type="date" name="availableBy" defaultValue={query.get("availableBy") ?? ""} />
        </label>
        <details className="filter-features" open={features.length > 0}>
          <summary>المزايا{features.length > 0 ? ` (${features.length})` : ""}</summary>
          <div className="checkbox-grid" role="group" aria-label="المزايا">
            {Object.entries(featureLabels).map(([feature, text]) => (
              <label key={feature} className="checkbox" data-without={kindsWithoutFeature(feature)}>
                <input type="checkbox" name="propertyFeature" value={feature} defaultChecked={features.includes(feature)} />
                {text}
              </label>
            ))}
          </div>
        </details>
        <label className="field">
          الترتيب
          <select name="sort" defaultValue={value("sort")}>
            {Object.entries(sortOptions).map(([k, v]) => (
              <option key={k} value={k}>{v}</option>
            ))}
          </select>
        </label>
        <div className="filters-actions">
          <button className="button" type="submit">تطبيق</button>
          <Link className="button secondary" href="/search">مسح الفلاتر</Link>
        </div>
      </form>
      </FiltersDisclosure>

      <section>
        <div className="results-header">
          <h1>{describeSearch(params)}</h1>
          <ExchangeRateButton />
          {result && result.items.length > 0 ? (
            <span className="results-count" role="status" aria-live="polite">
              {page > 1 ? `الصفحة ${page} — ` : ""}
              {result.items.length}{result.hasMore ? "+" : ""} نتيجة
            </span>
          ) : page > 1 ? <span className="notice">الصفحة {page}</span> : null}
          <SaveSearchButton
            query={savedSearchQuery(params)}
            name={describeSearch(params)}
            signedIn={Boolean(await getSessionToken())}
            returnTo={savedSearchHref(savedSearchQuery(params))}
          />
        </div>

        {result && result.items.length > 0 && conditions.length > 0 ? (
          <ul className="search-conditions" role="list" aria-label="شروط البحث">
            {conditions.map(({ text, href }) => (
              <li key={text}>
                <Link className="chip" href={href} rel="nofollow" prefetch={false} aria-label={`أزل الشرط: ${text}`}>
                  {text} <span aria-hidden="true">×</span>
                </Link>
              </li>
            ))}
          </ul>
        ) : null}

        {ignored.length > 0 ? (
          <p className="form-error" role="alert">لم نستطع قراءة: {ignored.join("، ")}. اكتبها بالأرقام، مثل 50000.</p>
        ) : null}

        {unavailable ? (
          <div className="empty">تعذر تحميل النتائج حالياً. حاول مرة أخرى بعد قليل.</div>
        ) : !result ? (
          <div className="empty">قيم البحث غير صالحة. عدّل الفلاتر وحاول مجدداً.</div>
        ) : result.items.length === 0 ? (
          <>
            {parseBbox(firstValue(params.bbox)) ? (
              <ResultsMap config={mapConfig()} markers={[]} query={savedSearchQuery(params)} area={parseBbox(firstValue(params.bbox))} />
            ) : null}
            <NoResults params={params} page={page} />
          </>
        ) : (
          <>
            {mapMarkers(result).length > 0 || parseBbox(firstValue(params.bbox)) ? (
              <ResultsMap
                config={mapConfig()}
                markers={mapMarkers(result)}
                query={savedSearchQuery(params)}
                area={parseBbox(firstValue(params.bbox))}
              />
            ) : null}
            {orderNote ? <p className="notice">{orderNote}</p> : null}
            <h2 className="sr-only">نتائج البحث</h2>
            <div className="grid">
              {result.items.map((listing) => (
                <ListingCard key={listing.listingId} listing={listing} showMeterPrice={query.get("sort") === "meter_price_asc"} />
              ))}
            </div>
            <nav className="pagination" aria-label="الصفحات">
              {page > 1 ? <Link className="button secondary" href={pageHref(params, page - 1)}>→ السابق</Link> : null}
              {Array.from({ length: Math.min(page + (result.hasMore ? 2 : 0), 5) }, (_, i) => {
                const start = Math.max(1, page - 2);
                const p = start + i;
                if (p > page && !result.hasMore) return null;
                if (p > page + 1) return null;
                return (
                  <Link key={p} className={`button ${p === page ? "" : "secondary"} pagination-num`} href={pageHref(params, p)} aria-current={p === page ? "page" : undefined}>
                    {p}
                  </Link>
                );
              })}
              {result.hasMore ? <Link className="button secondary" href={pageHref(params, page + 1)}>التالي ←</Link> : null}
            </nav>
          </>
        )}
      </section>
    </div>
  );
}

function FloorChoice({ name, value, label }: { name: string; value: string; label?: string }) {
  return (
    <select name={name} defaultValue={value} aria-label={label}>
      <option value="">الكل</option>
      {searchFloors.map((floor) => <option key={floor} value={floor}>{formatFloor(floor, null)}</option>)}
    </select>
  );
}

function mapMarkers(result: PublicListingPage) {
  return result.items.flatMap((listing) =>
    listing.property.location.approximate
      ? [{
          latitude: listing.property.location.approximate.latitude,
          longitude: listing.property.location.approximate.longitude,
          href: `/listings/${listing.listingId}`,
          label: listing.headline,
        }]
      : [],
  );
}
