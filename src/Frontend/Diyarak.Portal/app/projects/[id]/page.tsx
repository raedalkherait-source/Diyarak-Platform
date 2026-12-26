import type { Metadata } from "next";
import Link from "next/link";
import { projectCompletion } from "@/lib/projectCompletion";
import { notFound } from "next/navigation";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getOffPlanProject, orUnavailable, unavailable } from "@/lib/api";
import { governorateLabels, constructionStatusLabels, label } from "@/lib/labels";
import { breadcrumbStructuredData, entityPageMetadata, serviceUnavailableMetadata } from "@/lib/seo";
import { jsonForScript, siteUrl } from "@/lib/site";

type Props = { params: Promise<{ id: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { id } = await params;
  const project = await orUnavailable(getOffPlanProject(id));
  if (project === unavailable) return serviceUnavailableMetadata;
  if (!project) notFound();
  const desc = `${project.name} — ${label(constructionStatusLabels, project.constructionStatus)} في ${label(governorateLabels, project.governorate)}`;
  return entityPageMetadata({ title: project.name, description: desc, path: `/projects/${project.id}` });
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
    address: {
      "@type": "PostalAddress",
      addressLocality: project.district,
      addressRegion: label(governorateLabels, project.governorate),
      addressCountry: "SY",
    },
    numberOfUnits: project.totalUnits,
  };

  const completion = projectCompletion(project.expectedCompletion, new Date());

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

      <dl className="detail-grid">
        <dt>الموقع</dt>
        <dd>
          {label(governorateLabels, project.governorate)}
          {" — "}
          {project.district}
        </dd>

        <dt>حالة البناء</dt>
        <dd>{label(constructionStatusLabels, project.constructionStatus)}</dd>

        <dt>عدد الوحدات</dt>
        <dd>{project.totalUnits}</dd>

        <dt>نطاق الأسعار</dt>
        <dd>{formatPrice(project.minPriceUsd, project.maxPriceUsd)}</dd>

        {completion && (
          <>
            <dt>{completion.name}</dt>
            <dd>{completion.day}{completion.passed ? " (مضى)" : ""}</dd>
          </>
        )}

        <dt>المطور</dt>
        <dd>
          <Link href={`/agencies/${project.agency.id}`}>
            {project.agency.name}
            {project.agency.isVerified && " ✓"}
          </Link>
        </dd>
      </dl>

      {project.description && (
        <div className="project-description">
          {project.description}
        </div>
      )}
    </div>
  );
}
