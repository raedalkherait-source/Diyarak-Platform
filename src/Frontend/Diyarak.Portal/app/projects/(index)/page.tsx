import type { Metadata } from "next";
import Link from "next/link";
import { ProjectCard } from "@/components/ProjectCard";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { listOffPlanProjects, orUnavailable, unavailable } from "@/lib/api";
import { governorateLabels } from "@/lib/labels";
import { isListingId } from "@/lib/contact";
import { firstParams } from "@/lib/pageParams";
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

export default async function ProjectsPage({
  searchParams,
}: {
  searchParams: Promise<{ page?: string; governorate?: string; agency?: string }>;
}) {
  const params = await firstParams(searchParams);
  const page = Math.max(1, parseInt(params.page ?? "1", 10) || 1);
  // The projects of one agency, reached from its page (ADR-0210).
  const agencyId = params.agency && isListingId(params.agency) ? params.agency : undefined;
  const data = await orUnavailable(listOffPlanProjects(page, params.governorate, agencyId));
  if (data === unavailable) return <ServiceUnavailable />;
  const agency = agencyId ? data?.items[0]?.agency : undefined;
  const address = (query: Record<string, string | undefined>) => {
    const all = Object.entries({ governorate: params.governorate, agency: agencyId, ...query }).filter((entry): entry is [string, string] => Boolean(entry[1]));
    return all.length > 0 ? `/projects?${new URLSearchParams(all).toString()}` : "/projects";
  };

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
      {agencyId ? (
        <p className="notice">
          {agency ? <>مشاريع <Link className="text-link" href={`/agencies/${agency.id}`}>{agency.name}</Link></> : "مشاريع مكتب واحد"}
          {" · "}
          <Link className="text-link" href={address({ agency: undefined })}>كل المشاريع</Link>
        </p>
      ) : (
        <p className="notice">
          مشاريع عقارية قيد الإنشاء — احجز وحدتك مبكراً
        </p>
      )}

      <div className="filter-chips">
        <Link href={address({ governorate: undefined })} className={`chip ${!params.governorate ? "active" : ""}`}>الكل</Link>
        {Object.entries(governorateLabels).map(([key, lbl]) => (
          <Link key={key} href={address({ governorate: key })} className={`chip ${params.governorate === key ? "active" : ""}`}>
            {lbl}
          </Link>
        ))}
      </div>

      {!data || data.items.length === 0 ? (
        <div className="empty">
          <p>{params.governorate ? "لا توجد مشاريع في هذه المحافظة حالياً." : agencyId ? "لا توجد مشاريع منشورة لهذا المكتب حالياً." : "لا توجد مشاريع بعد."}</p>
          <p>هل لديك مكتب عقاري؟ أضف مشاريعه هنا.</p>
          <Link className="button" href="/my/projects" prefetch={false}>أضف مشروعاً</Link>
        </div>
      ) : (
        <>
          <div className="project-grid">
            {data.items.map((project, index) => (
              <ProjectCard key={project.id} project={project} first={index === 0} />
            ))}
          </div>

          <nav className="pagination" aria-label="الصفحات">
            {page > 1 && (
              <Link className="button secondary" href={address({ page: String(page - 1) })}>
                → السابق
              </Link>
            )}
            {data.hasMore && (
              <Link className="button secondary" href={address({ page: String(page + 1) })}>
                التالي ←
              </Link>
            )}
          </nav>
        </>
      )}
    </div>
  );
}
