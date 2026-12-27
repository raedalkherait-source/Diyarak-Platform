import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { formatNumber, photoSrc } from "@/lib/format";
import { projectCompletion } from "@/lib/projectCompletion";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { listOffPlanProjects, orUnavailable, unavailable } from "@/lib/api";
import { governorateLabels, constructionStatusLabels, label } from "@/lib/labels";
import { firstParams } from "@/lib/pageParams";
import { cardPhotoSizes } from "@/lib/photoPreview";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";

export const metadata: Metadata = {
  title: "مشاريع على المخطط",
  description: "تصفح المشاريع العقارية قيد الإنشاء في سوريا — احجز وحدتك قبل الانتهاء.",
  alternates: { canonical: "/projects" },
  openGraph: {
    title: "مشاريع على المخطط — ديارك",
    description: "تصفح المشاريع العقارية قيد الإنشاء في سوريا.",
  },
};

function formatPrice(min: number | null, max: number | null): string {
  const fmt = new Intl.NumberFormat("ar-SY-u-nu-latn");
  if (min !== null && max !== null) return `$${fmt.format(min)} – $${fmt.format(max)}`;
  if (min !== null) return `من $${fmt.format(min)}`;
  if (max !== null) return `حتى $${fmt.format(max)}`;
  return "السعر عند الطلب";
}

export default async function ProjectsPage({
  searchParams,
}: {
  searchParams: Promise<{ page?: string; governorate?: string }>;
}) {
  const params = await firstParams(searchParams);
  const page = Math.max(1, parseInt(params.page ?? "1", 10) || 1);
  const data = await orUnavailable(listOffPlanProjects(page, params.governorate));
  if (data === unavailable) return <ServiceUnavailable />;

  return (
    <div className="container section">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "مشاريع على المخطط" },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <span>مشاريع على المخطط</span>
      </nav>

      <h1>مشاريع على المخطط</h1>
      <p className="notice">
        مشاريع عقارية قيد الإنشاء — احجز وحدتك مبكراً
      </p>

      <div className="filter-chips">
        <Link href="/projects" className={`chip ${!params.governorate ? "active" : ""}`}>الكل</Link>
        {Object.entries(governorateLabels).map(([key, lbl]) => (
          <Link key={key} href={`/projects?governorate=${key}`} className={`chip ${params.governorate === key ? "active" : ""}`}>
            {lbl}
          </Link>
        ))}
      </div>

      {!data || data.items.length === 0 ? (
        <div className="empty">
          <p>{params.governorate ? "لا توجد مشاريع في هذه المحافظة حالياً." : "لا توجد مشاريع بعد."}</p>
          <p>هل لديك مكتب عقاري؟ أضف مشاريعه هنا.</p>
          <Link className="button" href="/my/projects" prefetch={false}>أضف مشروعاً</Link>
        </div>
      ) : (
        <>
          <div className="project-grid">
            {data.items.map((project, index) => (
              <Link key={project.id} href={`/projects/${project.id}`} className="panel project-card">
                {project.photos[0] ? (
                  <div className="card-media project-cover">
                    <Image src={photoSrc(project.id, project.photos[0].photoId, "projects")} alt="" fill loading={index === 0 ? "eager" : "lazy"} sizes={cardPhotoSizes} />
                    {project.photos.length > 1 ? <span className="photo-count">{project.photos.length} صور</span> : null}
                  </div>
                ) : null}
                <div className="project-header">
                  <h2 className="project-name">{project.name}</h2>
                  <span className={`status-badge status-${project.constructionStatus.toLowerCase()}`}>
                    {label(constructionStatusLabels, project.constructionStatus)}
                  </span>
                </div>
                <p className="project-location">
                  {label(governorateLabels, project.governorate)} — {project.district}
                </p>
                <p className="project-units">{formatNumber(project.totalUnits)} وحدة</p>
                <p className="project-price">{formatPrice(project.minPriceUsd, project.maxPriceUsd)}</p>
                <p className="project-agency">
                  {project.agency.name}
                  {project.agency.isVerified && <span className="verified-badge" title="مكتب موثّق من ديارك"> ✓ <span className="sr-only">موثّق</span></span>}
                </p>
                <Completion date={project.expectedCompletion} />
              </Link>
            ))}
          </div>

          <nav className="pagination" aria-label="الصفحات">
            {page > 1 && (
              <Link className="button secondary" href={`/projects?page=${page - 1}${params.governorate ? `&governorate=${params.governorate}` : ""}`}>
                → السابق
              </Link>
            )}
            {data.hasMore && (
              <Link className="button secondary" href={`/projects?page=${page + 1}${params.governorate ? `&governorate=${params.governorate}` : ""}`}>
                التالي ←
              </Link>
            )}
          </nav>
        </>
      )}
    </div>
  );
}

function Completion({ date }: { date: string | null }) {
  const completion = projectCompletion(date, new Date());
  return completion ? <p className="project-completion">{completion.name}: {completion.day}{completion.passed ? " (مضى)" : ""}</p> : null;
}
