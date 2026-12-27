import type { Metadata } from "next";
import Link from "next/link";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { agencyDirectoryHref, agencyDirectoryQuery, maximumAgencySearchLength, publishedListingsText } from "@/lib/agencyDirectory";
import { listAgencies, orUnavailable, unavailable, type AgencyInDirectory } from "@/lib/api";
import { governorateLabels, label } from "@/lib/labels";
import { firstParams } from "@/lib/pageParams";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";

const description = "تصفح المكاتب العقارية في جميع المحافظات السورية: إعلاناتها المنشورة وتقييماتها، والمكاتب الموثّقة أولاً.";

export const metadata: Metadata = {
  title: "دليل المكاتب العقارية في سوريا",
  description,
  alternates: { canonical: "/agencies" },
  openGraph: { title: "دليل المكاتب العقارية في سوريا — ديارك", description },
};

type Props = { searchParams: Promise<{ page?: string; governorate?: string; q?: string }> };

function AgencyCard({ agency }: { agency: AgencyInDirectory }) {
  const average = agency.averageRating;
  return (
    <li className="panel contractor-card">
      <h2 className="contractor-name">
        <Link href={`/agencies/${agency.agencyId}`}>{agency.name}</Link>
        {agency.verified ? <span className="verified-badge" title="مكتب موثّق من ديارك"> ✓ موثّق</span> : null}
      </h2>
      <p className="contractor-meta">
        {[...new Set([agency.city, label(governorateLabels, agency.governorate)])].filter(Boolean).join("، ")} · {publishedListingsText(agency.publishedListings)}
      </p>
      {average !== null && agency.reviewCount > 0 ? (
        <p className="agency-rating">
          <span className="stars" aria-hidden="true">
            {[1, 2, 3, 4, 5].map((star) => <span key={star} className={star <= Math.round(average) ? "star filled" : "star"}>★</span>)}
          </span>
          <span className="rating-text">{average.toFixed(1)} من 5 ({agency.reviewCount} تقييم)</span>
        </p>
      ) : null}
      {agency.description ? <p className="contractor-desc agency-card-text">{agency.description}</p> : null}
    </li>
  );
}

/** Verified agencies, and others with a published listing, for visitors who look for an agency (ADR-0200). */
export default async function AgenciesPage({ searchParams }: Props) {
  const query = agencyDirectoryQuery(await firstParams(searchParams));
  const { page, governorate, search } = query;
  const data = await orUnavailable(listAgencies(page, governorate, search));
  if (data === unavailable) return <ServiceUnavailable />;
  const items = data?.items ?? [];

  return (
    <div className="container section">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "دليل المكاتب" },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <span>دليل المكاتب</span>
      </nav>

      <h1>دليل المكاتب العقارية</h1>
      <p className="notice">المكاتب الموثّقة أولاً، ثم الأكثر إعلانات.</p>

      <form className="panel toolbar agency-search" role="search" action="/agencies">
        <label className="field">
          اسم المكتب أو المدينة
          <input type="search" name="q" defaultValue={search} maxLength={maximumAgencySearchLength} enterKeyHint="search" />
        </label>
        <label className="field">
          المحافظة
          <select name="governorate" defaultValue={governorate ?? ""}>
            <option value="">كل المحافظات</option>
            {Object.entries(governorateLabels).map(([value, text]) => <option key={value} value={value}>{text}</option>)}
          </select>
        </label>
        <button className="button" type="submit">بحث</button>
      </form>

      {items.length === 0 ? (
        <div className="empty">
          <p>{search || governorate ? "لا يوجد مكتب يطابق بحثك." : page > 1 ? "لا مكاتب في هذه الصفحة." : "لا توجد مكاتب بعد."}</p>
          {search || governorate || page > 1 ? <Link className="button secondary" href="/agencies">كل المكاتب</Link> : null}
        </div>
      ) : (
        <ul className="contractor-grid" role="list">
          {items.map((agency) => <AgencyCard key={agency.agencyId} agency={agency} />)}
        </ul>
      )}

      {page > 1 || data?.hasMore ? (
        <nav className="pagination" aria-label="الصفحات">
          {page > 1 ? <Link className="button secondary" href={agencyDirectoryHref({ ...query, page: page - 1 })}>→ السابق</Link> : null}
          {data?.hasMore ? <Link className="button secondary" href={agencyDirectoryHref({ ...query, page: page + 1 })}>التالي ←</Link> : null}
        </nav>
      ) : null}

      <p className="notice directory-invitation">
        لديك مكتب عقاري؟ <Link href="/my/agency" prefetch={false}>أنشئ صفحة مكتبك</Link>. تظهر هنا بعد نشر أول إعلان أو توثيق المكتب.
      </p>
    </div>
  );
}
