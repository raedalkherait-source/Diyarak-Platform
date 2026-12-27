import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import type { ManagedOffPlanProject } from "@/components/OffPlanProjectForm";
import { OwnerPhotos } from "@/components/OwnerPhotos";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { isListingId } from "@/lib/contact";
import { managementFetch, type ManagementPhoto } from "@/lib/managementApi";
import { firstParams } from "@/lib/pageParams";

export const metadata: Metadata = { title: "صور المشروع", robots: { index: false } };

type Props = { params: Promise<{ id: string }>; searchParams: Promise<{ notice?: string }> };

/** The photos of one of the agency's projects (ADR-0209). */
export default async function ProjectPhotosPage({ params, searchParams }: Props) {
  const { id } = await params;
  if (!isListingId(id)) notFound();
  const { notice } = await firstParams(searchParams);
  const [projects, photos] = await Promise.all([
    managementFetch<{ items: ManagedOffPlanProject[] }>("/api/market/offplan"),
    managementFetch<{ items: ManagementPhoto[] }>(`/api/market/offplan/${id}/photos`),
  ]);
  if (!projects.ok && projects.status >= 500) return <ServiceUnavailable />;
  const project = projects.ok ? projects.value.items.find((item) => item.id === id.toLowerCase()) : undefined;
  if (!project) notFound();

  return (
    <div className="container section narrow">
      <Link href="/my/projects" className="notice">→ مشاريعي على المخطط</Link>
      <h1>صور {project.name}</h1>
      <p className="notice">
        أضف تصاميم المبنى ومخططات الشقق وصور تقدّم البناء.
        {project.isPublished ? <>{" "}تظهر الصور في <Link href={`/projects/${project.id}`}>صفحة المشروع</Link> فور رفعها.</> : null}
      </p>
      <OwnerPhotos owner="projects" id={project.id} items={photos.ok ? photos.value.items : null} editable notice={notice} />
    </div>
  );
}
