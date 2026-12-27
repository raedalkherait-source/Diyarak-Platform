import type { Metadata } from "next";
import Link from "next/link";
import type { ReactNode } from "react";
import { formatNumber, photoSrc } from "@/lib/format";
import { projectCompletion } from "@/lib/projectCompletion";
import { notFound } from "next/navigation";
import { ContactButton } from "@/components/ContactButton";
import { Gallery } from "@/components/Gallery";
import { ReportForm } from "@/components/ReportForm";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getOffPlanProject, orUnavailable, unavailable } from "@/lib/api";
import { governorateLabels, constructionStatusLabels, label } from "@/lib/labels";
import { projectReportReasonLabels } from "@/lib/moderation";
import { breadcrumbStructuredData, coverPreview, entityPageMetadata, serviceUnavailableMetadata } from "@/lib/seo";
import { jsonForScript, siteUrl } from "@/lib/site";

type Props = { params: Promise<{ id: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { id } = await params;
  const project = await orUnavailable(getOffPlanProject(id));
  if (project === unavailable) return serviceUnavailableMetadata;
  if (!project) notFound();
  const desc = `${project.name} — ${label(constructionStatusLabels, project.constructionStatus)} في ${label(governorateLabels, project.governorate)}`;
  return entityPageMetadata({ title: project.name, description: desc, path: `/projects/${project.id}`, image: coverPreview(project.id, project.photos, "projects") });
}

function formatPrice(min: number | null, max: number | null): string {
  const fmt = new Intl.NumberFormat("ar-SY-u-nu-latn");
  if (min !== null && max !== null) return `$${fmt.format(min)} – $${fmt.format(max)}`;
  if (min !== null) return `من $${fmt.format(min)}`;
  if (max !== null) return `حتى $${fmt.format(max)}`;
  return "السعر عند الطلب";
}

export default async function ProjectDetailPage({ params }: Props) {
  const { id } = await params;
  const project = await orUnavailable(getOffPlanProject(id));
  if (project === unavailable) return <ServiceUnavailable />;
  if (!project) notFound();

  const structured = {
    "@context": "https://schema.org",
    "@type": "RealEstateProject" as string,
    name: project.name,
    url: `${siteUrl()}/projects/${project.id}`,
    description: project.description ?? undefined,
    ...(project.photos.length > 0 ? { image: project.photos.map((photo) => `${siteUrl()}${photoSrc(project.id, photo.photoId, "projects")}`) } : {}),
    address: {
      "@type": "PostalAddress",
      addressLocality: project.district,
      addressRegion: label(governorateLabels, project.governorate),
      addressCountry: "SY",
    },
    numberOfUnits: project.totalUnits,
  };

  const completion = projectCompletion(project.expectedCompletion, new Date());
  const facts: [string, ReactNode][] = [
    ["الموقع", `${label(governorateLabels, project.governorate)} — ${project.district}`],
    ["حالة البناء", label(constructionStatusLabels, project.constructionStatus)],
    ["عدد الوحدات", formatNumber(project.totalUnits)],
    ["نطاق الأسعار", formatPrice(project.minPriceUsd, project.maxPriceUsd)],
    ...(completion ? [[completion.name, `${completion.day}${completion.passed ? " (مضى)" : ""}`] as [string, ReactNode]] : []),
    ["المطور", <Link key="agency" href={`/agencies/${project.agency.id}`}>{project.agency.name}{project.agency.isVerified ? " ✓" : ""}</Link>],
  ];

  return (
    <div className="container section">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(structured) }} />
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "مشاريع على المخطط", href: "/projects" },
        { name: project.name },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <Link href="/projects">مشاريع على المخطط</Link>
        <span>›</span>
        <span>{project.name}</span>
      </nav>

      <h1>{project.name}</h1>

      {project.photos.length > 0 ? <Gallery id={project.id} owner="projects" photos={project.photos} title={project.name} /> : null}

      <section className="panel">
        <h2>تفاصيل المشروع</h2>
        <dl className="facts-table">
          {facts.map(([name, value]) => (
            <div key={name}>
              <dt>{name}</dt>
              <dd>{value}</dd>
            </div>
          ))}
        </dl>
      </section>

      <section className="panel">
        <h2>للحجز والاستفسار</h2>
        <p className="notice">تواصل مباشرة مع {project.agency.name}. الحجز والدفع بينك وبين المكتب، وليس عبر ديارك.</p>
        <ContactButton subject={{ project: project.id }} headline={project.name} />
      </section>

      {project.description ? (
        <section className="panel">
          <h2>عن المشروع</h2>
          <p className="project-description">{project.description}</p>
        </section>
      ) : null}

      <ReportForm url={`/api/project-report/${project.id}`} reasons={projectReportReasonLabels} summary="الإبلاغ عن هذا المشروع" />
    </div>
  );
}
