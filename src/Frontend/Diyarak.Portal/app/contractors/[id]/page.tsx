import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { Gallery } from "@/components/Gallery";
import { ReportForm } from "@/components/ReportForm";
import { SafetyAdvice } from "@/components/SafetyAdvice";
import { ReviewSection } from "@/components/ReviewSection";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getContractor, getSubjectRating, listReviews, orNull, orUnavailable, unavailable } from "@/lib/api";
import { contractorTelHref, contractorWhatsAppHref } from "@/lib/contact";
import { photoSrc } from "@/lib/format";
import { contractorSpecialtyLabels, governorateLabels, label } from "@/lib/labels";
import { contractorReportReasonLabels } from "@/lib/moderation";
import { firstParams, reviewsPage } from "@/lib/pageParams";
import { getOwnReview } from "@/lib/ownReview";
import { breadcrumbStructuredData, coverPreview, entityPageMetadata, serviceUnavailableMetadata } from "@/lib/seo";
import { jsonForScript, siteUrl } from "@/lib/site";

type Props = { params: Promise<{ id: string }>; searchParams: Promise<{ reviews?: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { id } = await params;
  const contractor = await orUnavailable(getContractor(id));
  if (contractor === unavailable) return serviceUnavailableMetadata;
  if (!contractor) notFound();

  const specialty = label(contractorSpecialtyLabels, contractor.specialty);
  const place = [contractor.district, label(governorateLabels, contractor.governorate)].filter(Boolean).join("، ");
  return entityPageMetadata({
    title: `${contractor.name} — ${specialty} في ${place}`,
    description: contractor.description?.slice(0, 160) ?? `${contractor.name}: ${specialty} في ${place}. التقييمات ورقم التواصل على دليل المقاولين في ديارك.`,
    path: `/contractors/${contractor.id}`,
    type: "profile",
    image: coverPreview(contractor.id, contractor.photos, "contractors"),
  });
}

export default async function ContractorPage({ params, searchParams }: Props) {
  const [{ id }, { reviews: shownReviews }] = await Promise.all([params, firstParams(searchParams)]);
  const reviewPage = reviewsPage(shownReviews);
  const contractor = await orUnavailable(getContractor(id));
  if (contractor === unavailable) return <ServiceUnavailable />;
  if (!contractor) notFound();

  const [reviews, rating, own] = await Promise.all([
    orNull(listReviews(contractor.id, reviewPage)),
    orNull(getSubjectRating(contractor.id)),
    getOwnReview(contractor.id),
  ]);

  const specialty = label(contractorSpecialtyLabels, contractor.specialty);
  const governorate = label(governorateLabels, contractor.governorate);
  const place = [contractor.district, governorate].filter(Boolean).join("، ");
  const average = rating?.average ?? 0;
  const count = rating?.count ?? 0;
  const whatsApp = contractorWhatsAppHref(contractor.phone, contractor.name);

  const structured = {
    "@context": "https://schema.org",
    "@type": "HomeAndConstructionBusiness",
    name: contractor.name,
    url: `${siteUrl()}/contractors/${contractor.id}`,
    telephone: contractor.phone,
    address: { "@type": "PostalAddress", addressLocality: contractor.district ?? undefined, addressRegion: governorate || undefined, addressCountry: "SY" },
    description: contractor.description ?? undefined,
    ...(contractor.photos.length > 0 ? { image: contractor.photos.map((photo) => `${siteUrl()}${photoSrc(contractor.id, photo.photoId, "contractors")}`) } : {}),
  };

  return (
    <div className="container section">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(structured) }} />
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "دليل المقاولين", href: "/contractors" },
        { name: contractor.name },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <Link href="/contractors">دليل المقاولين</Link>
        <span>›</span>
        <span>{contractor.name}</span>
      </nav>

      <header className="panel agency-header">
        <div className="agency-avatar" aria-hidden="true">{contractor.name.trim().charAt(0)}</div>
        <div>
          <h1>{contractor.name}</h1>
          <p className="notice">
            <Link href={`/contractors?specialty=${contractor.specialty}`}>{specialty}</Link> · {place}
          </p>
          {count > 0 ? (
            <p className="agency-rating">
              <span className="stars" role="img" aria-label={`${average.toFixed(1)} من 5`}>
                {Array.from({ length: 5 }, (_, i) => <span key={i} className={i < Math.round(average) ? "star filled" : "star"}>★</span>)}
              </span>
              <span className="rating-text">{average.toFixed(1)} ({count} تقييم)</span>
            </p>
          ) : null}
          {contractor.description ? <p className="agency-description">{contractor.description}</p> : null}
          <div className="toolbar contractor-contact">
            <a className="button" href={contractorTelHref(contractor.phone)}>
              اتصال <span dir="ltr" translate="no">{contractor.phone}</span>
            </a>
            {whatsApp ? (
              <a className="button whatsapp" href={whatsApp} target="_blank" rel="noopener noreferrer">واتساب</a>
            ) : null}
          </div>
          <SafetyAdvice about="contractor" />
        </div>
      </header>

      {contractor.photos.length > 0 ? (
        <section className="contractor-work" aria-labelledby="work-title">
          <h2 id="work-title">صور من أعماله</h2>
          <Gallery id={contractor.id} owner="contractors" photos={contractor.photos} title={`أعمال ${contractor.name}`} />
        </section>
      ) : null}

      <ReviewSection
        subjectId={contractor.id}
        subjectType="Contractor"
        reviews={reviews}
        page={reviewPage}
        path={`/contractors/${contractor.id}`}
        average={average}
        count={count}
        own={own}
      />

      <ReportForm url={`/api/contractor-report/${contractor.id}`} reasons={contractorReportReasonLabels} summary="الإبلاغ عن هذا المقاول" />
    </div>
  );
}
