import Link from "next/link";
import { AddListingInvitation, AddListingLink } from "@/components/AddListing";
import { ListingCard } from "@/components/ListingCard";
import { Options } from "@/components/Options";
import { SearchHistory } from "@/components/SearchHistory";
import { ApiUnavailableError, searchListings } from "@/lib/api";
import { categoryLabels } from "@/lib/labels";
import { searchPlaces } from "@/lib/search";
import { featuredCount, homeQuery, latestBeside, latestCount } from "@/lib/home";
import { organizationStructuredData, websiteStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";
import type { PublicListing } from "@/lib/types";

import type { Metadata } from "next";

export const metadata: Metadata = { alternates: { canonical: "/" } };
export const dynamic = "force-dynamic";

async function newestListings(): Promise<PublicListing[] | null> {
  try {
    return (await searchListings(homeQuery("mixed", latestCount + featuredCount)))?.items ?? [];
  } catch (error) {
    if (error instanceof ApiUnavailableError) return null;
    throw error;
  }
}

async function featuredListings(): Promise<PublicListing[]> {
  try {
    return (await searchListings(homeQuery("only", featuredCount)))?.items ?? [];
  } catch {
    return [];
  }
}

export default async function HomePage() {
  const [newest, featured] = await Promise.all([newestListings(), featuredListings()]);
  const listings = newest && latestBeside(newest, featured);

  return (
    <>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(websiteStructuredData()) }} />
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(organizationStructuredData()) }} />
      <section className="hero">
        <div className="container">
          <h1>ابحث عن بيتك في سوريا</h1>
          <p>شقق، بيوت، أراضٍ ومحلات للبيع والإيجار في جميع المحافظات.</p>
          <form className="search-card" action="/search" method="get" role="search" aria-label="البحث عن عقار">
            <div className="intent-tabs" role="radiogroup" aria-label="نوع العرض">
              <label>
                <input type="radio" name="transactionIntent" value="Sell" defaultChecked />
                <span>شراء</span>
              </label>
              <label>
                <input type="radio" name="transactionIntent" value="Rent" />
                <span>إيجار</span>
              </label>
            </div>
            <label className="field">
              المحافظة
              <select name="governorate" defaultValue="">
                <Options labels={searchPlaces} placeholder="كل المحافظات" />
              </select>
            </label>
            <label className="field">
              الحي أو المدينة
              <input name="district" placeholder="مثال: المزة" maxLength={100} enterKeyHint="search" />
            </label>
            <label className="field">
              نوع العقار
              <select name="propertyCategory" defaultValue="">
                <Options labels={categoryLabels} placeholder="الكل" />
              </select>
            </label>
            <button className="button" type="submit">ابحث</button>
          </form>
          <SearchHistory />
        </div>
      </section>

      <AddListingInvitation />

      <section className="section">
        <div className="container">
          <h2 className="sr-only">خدمات ديارك</h2>
          <div className="quick-links">
            <Link href="/agencies" className="quick-link-card">
              <strong>دليل المكاتب</strong>
              <span>مكاتب عقارية وإعلاناتها وتقييماتها</span>
            </Link>
            <Link href="/contractors" className="quick-link-card">
              <strong>دليل المقاولين</strong>
              <span>ابحث عن مقاولين ومتعهدين في سوريا</span>
            </Link>
            <Link href="/projects" className="quick-link-card">
              <strong>مشاريع على المخطط</strong>
              <span>مشاريع قيد الإنشاء — احجز وحدتك</span>
            </Link>
            <Link href="/prices" className="quick-link-card">
              <strong>أسعار العقارات</strong>
              <span>الأسعار حسب المحافظة والمنطقة</span>
            </Link>
          </div>
        </div>
      </section>

      {featured.length > 0 ? (
        <section className="section">
          <div className="container">
            <div className="section-title">
              <h2>★ إعلانات مميزة</h2>
              <Link href="/search">عرض الكل<span className="sr-only"> من الإعلانات المميزة</span> ←</Link>
            </div>
            <div className="grid">
              {featured.map((listing) => (
                <ListingCard key={listing.listingId} listing={listing} priority />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      <section className="section">
        <div className="container">
          <h2 className="sr-only">ديارك بالأرقام</h2>
          <div className="stats-bar">
            <div className="stat-item">
              <span className="stat-number">14</span>
              <span className="stat-label">محافظة</span>
            </div>
            <div className="stat-item">
              <span className="stat-number">6</span>
              <span className="stat-label">أنواع عقارات</span>
            </div>
            <div className="stat-item">
              <span className="stat-number">3</span>
              <span className="stat-label">أدوات مجانية</span>
            </div>
          </div>
        </div>
      </section>

      {listings?.length === 0 && featured.length > 0 ? null : (
      <section className="section">
        <div className="container">
          <div className="section-title">
            <h2>أحدث الإعلانات</h2>
            <Link href="/search">عرض الكل<span className="sr-only"> من أحدث الإعلانات</span> ←</Link>
          </div>
          {listings === null ? (
            <div className="empty">تعذر تحميل الإعلانات حالياً. حاول مرة أخرى بعد قليل.</div>
          ) : listings.length === 0 ? (
            <div className="empty">
              <p>لا توجد إعلانات منشورة بعد. كن أول من ينشر.</p>
              <AddListingLink />
            </div>
          ) : (
            <div className="grid">
              {listings.map((listing) => (
                <ListingCard key={listing.listingId} listing={listing} />
              ))}
            </div>
          )}
        </div>
      </section>
      )}
    </>
  );
}
