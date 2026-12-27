import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { listContractors, getSubjectRating, orNull, orUnavailable, unavailable } from "@/lib/api";
import { governorateLabels, contractorSpecialtyLabels, label } from "@/lib/labels";
import { photoSrc } from "@/lib/format";
import { cardPhotoSizes } from "@/lib/photoPreview";
import { contractorTelHref } from "@/lib/contact";
import { firstParams } from "@/lib/pageParams";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";

export const metadata: Metadata = {
  title: "دليل المقاولين في سوريا",
  description: "ابحث عن مقاولين ومتعهدين في جميع المحافظات السورية — بناء، كهرباء، سباكة، تصميم داخلي وأكثر.",
  alternates: { canonical: "/contractors" },
  openGraph: {
    title: "دليل المقاولين في سوريا — ديارك",
    description: "ابحث عن مقاولين ومتعهدين في جميع المحافظات السورية.",
  },
};

const specialties = Object.keys(contractorSpecialtyLabels);
const governorates = Object.keys(governorateLabels);

export default async function ContractorsPage({
  searchParams,
}: {
  searchParams: Promise<{ page?: string; governorate?: string; specialty?: string }>;
}) {
  const { page: pageStr, governorate, specialty } = await firstParams(searchParams);
  const page = Math.max(1, parseInt(pageStr ?? "1", 10) || 1);
  const data = await orUnavailable(listContractors(page, governorate, specialty));
  if (data === unavailable) return <ServiceUnavailable />;
  const items = data?.items ?? [];
  const hasMore = data?.hasMore ?? false;

  const ratings = await Promise.all(
    items.map((c) => orNull(getSubjectRating(c.id)).then((r) => [c.id, r] as const)),
  );
  const ratingMap = Object.fromEntries(ratings);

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

      <h1>دليل المقاولين</h1>
      <p className="notice">
        تصفح مقاولين ومتعهدين في جميع المحافظات السورية.
      </p>

      <div className="filter-chips">
        <Link href="/contractors" className={`chip ${!governorate && !specialty ? "active" : ""}`}>الكل</Link>
        {governorates.map((g) => (
          <Link key={g} href={`/contractors?governorate=${g}${specialty ? `&specialty=${specialty}` : ""}`} className={`chip ${governorate === g ? "active" : ""}`}>
            {label(governorateLabels, g)}
          </Link>
        ))}
      </div>

      <div className="filter-chips">
        {specialties.map((s) => (
          <Link key={s} href={`/contractors?specialty=${s}${governorate ? `&governorate=${governorate}` : ""}`} className={`chip ${specialty === s ? "active" : ""}`}>
            {label(contractorSpecialtyLabels, s)}
          </Link>
        ))}
      </div>

      {items.length === 0 ? (
        <div className="empty">
          <p>{governorate || specialty ? "لا يوجد مقاولون مسجلون حالياً بهذا التصنيف." : "لا يوجد مقاولون مسجلون بعد."}</p>
          <p>هل أنت مقاول؟ أضف نفسك إلى الدليل.</p>
          <Link className="button" href="/my/contractor" prefetch={false}>انضم إلى الدليل</Link>
        </div>
      ) : (
        <div className="contractor-grid">
          {items.map((c, index) => (
            <div key={c.id} className="panel contractor-card">
              {c.photos[0] ? (
                <Link href={`/contractors/${c.id}`} className="card-media contractor-cover" tabIndex={-1} aria-hidden="true">
                  <Image src={photoSrc(c.id, c.photos[0].photoId, "contractors")} alt="" fill loading={index < 2 ? "eager" : "lazy"} sizes={cardPhotoSizes} />
                  {c.photos.length > 1 ? <span className="photo-count">{c.photos.length} صور</span> : null}
                </Link>
              ) : null}
              <h2 className="contractor-name"><Link href={`/contractors/${c.id}`}>{c.name}</Link></h2>
              {ratingMap[c.id] != null && ratingMap[c.id]!.count > 0 && (
                <p className="agency-rating">
                  <span className="stars" aria-hidden="true">
                    {Array.from({ length: 5 }, (_, i) => <span key={i} className={i < Math.round(ratingMap[c.id]!.average) ? "star filled" : "star"}>★</span>)}
                  </span>
                  <span className="rating-text">{ratingMap[c.id]!.average.toFixed(1)} من 5 ({ratingMap[c.id]!.count} تقييم)</span>
                </p>
              )}
              <p className="contractor-meta">
                {label(contractorSpecialtyLabels, c.specialty)} · {label(governorateLabels, c.governorate)}
                {c.district ? ` — ${c.district}` : ""}
              </p>
              {c.description && <p className="contractor-desc">{c.description}</p>}
              <p className="contractor-phone">
                <a href={contractorTelHref(c.phone)} dir="ltr" translate="no">{c.phone}</a>
              </p>
            </div>
          ))}
        </div>
      )}

      {(page > 1 || hasMore) && (
        <nav className="pagination" aria-label="الصفحات">
          {page > 1 && (
            <Link href={`/contractors?page=${page - 1}${governorate ? `&governorate=${governorate}` : ""}${specialty ? `&specialty=${specialty}` : ""}`} className="button secondary">
              → السابق
            </Link>
          )}
          {hasMore && (
            <Link href={`/contractors?page=${page + 1}${governorate ? `&governorate=${governorate}` : ""}${specialty ? `&specialty=${specialty}` : ""}`} className="button secondary">
              التالي ←
            </Link>
          )}
        </nav>
      )}
    </div>
  );
}
