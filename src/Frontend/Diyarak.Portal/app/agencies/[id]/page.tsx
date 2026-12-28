import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { ListingCard } from "@/components/ListingCard";
import { ProjectCard } from "@/components/ProjectCard";
import { ReportForm } from "@/components/ReportForm";
import { ReviewSection } from "@/components/ReviewSection";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getAgency, listOffPlanProjects, listReviews, getSubjectRating, orNull, orUnavailable, unavailable } from "@/lib/api";
import { governorateLabels, label } from "@/lib/labels";
import { agencyReportReasonLabels } from "@/lib/moderation";
import { firstParams, reviewsPage } from "@/lib/pageParams";
import { getOwnReview } from "@/lib/ownReview";
import { breadcrumbStructuredData, entityPageMetadata, serviceUnavailableMetadata } from "@/lib/seo";
import { jsonForScript, siteUrl } from "@/lib/site";

type Props = { params: Promise<{ id: string }>; searchParams: Promise<{ page?: string; reviews?: string }> };

function pageNumber(value: string | undefined): number {
  const page = Number(value ?? "1");
  return Number.isInteger(page) && page >= 1 && page <= 100 ? page : 1;
}

/** Projects shown here; the others are on a page of their own. */
const maximumProjectsShown = 6;

export async function generateMetadata({ params, searchParams }: Props): Promise<Metadata> {
  const [{ id }, { page }] = await Promise.all([params, firstParams(searchParams)]);
  const data = await orUnavailable(getAgency(id, pageNumber(page)));
  if (data === unavailable) return serviceUnavailableMetadata;
  if (!data) notFound();

  const place = [data.agency.city, label(governorateLabels, data.agency.governorate)].filter(Boolean).join("، ");
  const title = `${data.agency.name} — مكتب عقاري في ${place}`;
  const desc = data.agency.description?.slice(0, 160) ?? `عقارات ${data.agency.name} للبيع والإيجار في ${place} على ديارك.`;
  return entityPageMetadata({
    title,
    description: desc,
    path: `/agencies/${data.agency.agencyId}`,
    type: "profile",
    indexable: data.agency.verified,
  });
}

export default async function AgencyPage({ params, searchParams }: Props) {
  const [{ id }, { page, reviews }] = await Promise.all([params, firstParams(searchParams)]);
  const current = pageNumber(page);
  const reviewPage = reviewsPage(reviews);
  const data = await orUnavailable(getAgency(id, current));
  if (data === unavailable) return <ServiceUnavailable />;
  if (!data) notFound();

  const { agency, items, hasMore } = data;

  const [projects, reviewsData, ratingData, own] = await Promise.all([
    current === 1 ? orUnavailable(listOffPlanProjects(1, undefined, agency.agencyId)) : null,
    orNull(listReviews(agency.agencyId, reviewPage)),
    orNull(getSubjectRating(agency.agencyId)),
    getOwnReview(agency.agencyId),
  ]);

  const structured = {
    "@context": "https://schema.org",
    "@type": "RealEstateAgent",
    name: agency.name,
    url: `${siteUrl()}/agencies/${agency.agencyId}`,
    address: { "@type": "PostalAddress", addressLocality: agency.city, addressRegion: label(governorateLabels, agency.governorate) || undefined, addressCountry: "SY" },
    description: agency.description ?? undefined,
  };

  const projectItems = projects && projects !== unavailable ? projects.items : [];
  const allProjects = projects !== unavailable && (projects?.hasMore || projectItems.length > maximumProjectsShown);

  const place = [agency.city, label(governorateLabels, agency.governorate)].filter(Boolean).join("، ");
  const avgRating = ratingData?.average ?? 0;
  const reviewCount = ratingData?.count ?? 0;

  return (
    <div className="container section">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(structured) }} />
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "دليل المكاتب", href: "/agencies" },
        { name: agency.name },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <Link href="/agencies">دليل المكاتب</Link>
        <span>›</span>
        <span>{agency.name}</span>
      </nav>

      <header className="panel agency-header">
        <div className="agency-avatar" aria-hidden="true">{agency.name.trim().charAt(0)}</div>
        <div>
          <h1>
            {agency.name}
            {agency.verified ? <span className="verified-badge" title="مكتب موثّق من ديارك"> ✓ موثّق</span> : null}
          </h1>
          <p className="notice">مكتب عقاري · {place}</p>
          {reviewCount > 0 ? (
            <p className="agency-rating">
              <span className="stars" role="img" aria-label={`${avgRating.toFixed(1)} من 5`}>
                {Array.from({ length: 5 }, (_, i) => <span key={i} className={i < Math.round(avgRating) ? "star filled" : "star"}>★</span>)}
              </span>
              <span className="rating-text">{avgRating.toFixed(1)} ({reviewCount} تقييم)</span>
            </p>
          ) : null}
          {items.length > 0 ? <p className="notice">{items.length}{hasMore ? "+" : ""} إعلان منشور</p> : null}
          {agency.description ? <p className="agency-description">{agency.description}</p> : null}
        </div>
      </header>

      {items.length > 0 || projectItems.length === 0 ? (
        <>
          <h2 className="section-subtitle">إعلانات المكتب</h2>
          {items.length === 0 ? (
            <div className="empty">لا توجد إعلانات منشورة لهذا المكتب حالياً.</div>
          ) : (
            <>
              <div className="grid">
                {items.map((listing) => (
                  <ListingCard key={listing.listingId} listing={listing} />
                ))}
              </div>
              <nav className="pagination" aria-label="الصفحات">
                {current > 1 ? <Link className="button secondary" href={`/agencies/${agency.agencyId}?page=${current - 1}`}>→ السابق</Link> : null}
                {hasMore ? <Link className="button secondary" href={`/agencies/${agency.agencyId}?page=${current + 1}`}>التالي ←</Link> : null}
              </nav>
            </>
          )}
        </>
      ) : null}

      {projects === unavailable ? (
        <p className="notice" role="status">تعذّر تحميل مشاريع المكتب الآن. حدّث الصفحة بعد قليل.</p>
      ) : projectItems.length > 0 ? (
        <section>
          <h2 className="section-subtitle">مشاريع المكتب على المخطط</h2>
          <div className="project-grid">
            {projectItems.slice(0, maximumProjectsShown).map((project) => (
              <ProjectCard key={project.id} project={project} heading="h3" />
            ))}
          </div>
          {allProjects ? (
            <p>
              <Link className="button secondary" href={`/projects?agency=${agency.agencyId}`}>كل مشاريع المكتب</Link>
            </p>
          ) : null}
        </section>
      ) : null}

      <ReviewSection
        subjectId={agency.agencyId}
        subjectType="Agency"
        reviews={reviewsData}
        page={reviewPage}
        path={`/agencies/${agency.agencyId}${current > 1 ? `?page=${current}` : ""}`}
        average={ratingData?.average ?? 0}
        count={ratingData?.count ?? 0}
        own={own}
      />

      <ReportForm url={`/api/agency-report/${agency.agencyId}`} reasons={agencyReportReasonLabels} summary="الإبلاغ عن هذا المكتب" />
    </div>
  );
}
