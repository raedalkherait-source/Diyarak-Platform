import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { listContractors, orUnavailable, unavailable, type ContractorInDirectory } from "@/lib/api";
import { contractorDirectoryHref, contractorDirectoryQuery, contractorDirectoryTitle, maximumContractorSearchLength } from "@/lib/contractorDirectory";
import { governorateLabels, contractorSpecialtyLabels, label } from "@/lib/labels";
import { photoSrc } from "@/lib/format";
import { cardPhotoSizes } from "@/lib/photoPreview";
import { contractorTelHref } from "@/lib/contact";
import { firstParams } from "@/lib/pageParams";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";

type Props = { searchParams: Promise<{ page?: string; governorate?: string; specialty?: string; q?: string }> };

export async function generateMetadata({ searchParams }: Props): Promise<Metadata> {
  const query = contractorDirectoryQuery(await firstParams(searchParams));
  const title = contractorDirectoryTitle(query);
  const description = "ابحث عن مقاولين ومتعهدين في جميع المحافظات السورية: أعمالهم وتقييماتهم، والأعلى تقييماً أولاً.";
  return {
    title,
    description,
    // The site map names the page of each specialty, so each is a page of its own for search engines.
    alternates: { canonical: contractorDirectoryHref({ page: 1, specialty: query.specialty, governorate: query.governorate }) },
    openGraph: { title: `${title} — ديارك`, description },
    robots: query.search || query.page > 1 ? { index: false, follow: true } : undefined,
  };
}

function ContractorCard({ contractor: c, first }: { contractor: ContractorInDirectory; first: boolean }) {
  const average = c.averageRating;
  return (
    <li className="panel contractor-card">
      {c.photos[0] ? (
        <Link href={`/contractors/${c.id}`} className="card-media contractor-cover" tabIndex={-1} aria-hidden="true">
          <Image src={photoSrc(c.id, c.photos[0].photoId, "contractors")} alt="" fill loading={first ? "eager" : "lazy"} sizes={cardPhotoSizes} />
          {c.photos.length > 1 ? <span className="photo-count">{c.photos.length} صور</span> : null}
        </Link>
      ) : null}
      <h2 className="contractor-name"><Link href={`/contractors/${c.id}`}>{c.name}</Link></h2>
      {average !== null && c.reviewCount > 0 ? (
        <p className="agency-rating">
          <span className="stars" aria-hidden="true">
            {[1, 2, 3, 4, 5].map((star) => <span key={star} className={star <= Math.round(average) ? "star filled" : "star"}>★</span>)}
          </span>
          <span className="rating-text">{average.toFixed(1)} من 5 ({c.reviewCount} تقييم)</span>
        </p>
      ) : null}
      <p className="contractor-meta">
        {label(contractorSpecialtyLabels, c.specialty)} · {label(governorateLabels, c.governorate)}
        {c.district ? ` — ${c.district}` : ""}
      </p>
      {c.description ? <p className="contractor-desc agency-card-text">{c.description}</p> : null}
      <p className="contractor-phone">
        <a href={contractorTelHref(c.phone)} dir="ltr" translate="no">{c.phone}</a>
      </p>
    </li>
  );
}

/** Published contractors, the best rated first, for visitors who look for one by trade, place or word (ADR-0216). */
export default async function ContractorsPage({ searchParams }: Props) {
  const query = contractorDirectoryQuery(await firstParams(searchParams));
  const { page, governorate, specialty, search } = query;
  const data = await orUnavailable(listContractors(page, governorate, specialty, search));
  if (data === unavailable) return <ServiceUnavailable />;
  const items = data?.items ?? [];
  const filtered = Boolean(governorate || specialty || search);

  return (
    <div className="container section">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "دليل المقاولين" },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <span>دليل المقاولين</span>
      </nav>

      <h1>{contractorDirectoryTitle(query)}</h1>
      <p className="notice">الأعلى تقييماً أولاً، ثم الأحدث.</p>

      <form className="panel toolbar agency-search" role="search" action="/contractors">
        <label className="field">
          الاسم أو الحي أو نوع العمل
          <input type="search" name="q" defaultValue={search} maxLength={maximumContractorSearchLength} enterKeyHint="search" />
        </label>
        <label className="field">
          الاختصاص
          <select name="specialty" defaultValue={specialty ?? ""}>
            <option value="">كل الاختصاصات</option>
            {Object.entries(contractorSpecialtyLabels).map(([value, text]) => <option key={value} value={value}>{text}</option>)}
          </select>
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
          <p>{filtered ? "لا يوجد مقاول يطابق بحثك." : page > 1 ? "لا مقاولين في هذه الصفحة." : "لا يوجد مقاولون مسجلون بعد."}</p>
          {filtered || page > 1 ? <Link className="button secondary" href="/contractors">كل المقاولين</Link> : null}
        </div>
      ) : (
        <ul className="contractor-grid" role="list">
          {items.map((contractor, index) => <ContractorCard key={contractor.id} contractor={contractor} first={index < 2} />)}
        </ul>
      )}

      {page > 1 || data?.hasMore ? (
        <nav className="pagination" aria-label="الصفحات">
          {page > 1 ? <Link className="button secondary" href={contractorDirectoryHref({ ...query, page: page - 1 })}>→ السابق</Link> : null}
          {data?.hasMore ? <Link className="button secondary" href={contractorDirectoryHref({ ...query, page: page + 1 })}>التالي ←</Link> : null}
        </nav>
      ) : null}

      <p className="notice directory-invitation">
        هل أنت مقاول؟ <Link href="/my/contractor" prefetch={false}>انضم إلى الدليل</Link>.
      </p>
    </div>
  );
}
