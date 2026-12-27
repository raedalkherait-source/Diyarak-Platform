import Image from "next/image";
import Link from "next/link";
import type { PublicOffPlanProject } from "@/lib/api";
import { formatNumber, photoSrc } from "@/lib/format";
import { constructionStatusLabels, governorateLabels, label } from "@/lib/labels";
import { cardPhotoSizes } from "@/lib/photoPreview";
import { projectCompletion } from "@/lib/projectCompletion";

interface Props {
  project: PublicOffPlanProject;
  /** Its photo is asked for at once: it is near the top of the page. */
  first?: boolean;
  /** The heading level that fits the page. */
  heading?: "h2" | "h3";
}

/** A project in the list of projects, and on the page of its agency (ADR-0210). */
export function ProjectCard({ project, first = false, heading: Heading = "h2" }: Props) {
  return (
    <Link href={`/projects/${project.id}`} className="panel project-card">
      {project.photos[0] ? (
        <div className="card-media project-cover">
          <Image src={photoSrc(project.id, project.photos[0].photoId, "projects")} alt="" fill loading={first ? "eager" : "lazy"} sizes={cardPhotoSizes} />
          {project.photos.length > 1 ? <span className="photo-count">{project.photos.length} صور</span> : null}
        </div>
      ) : null}
      <div className="project-header">
        <Heading className="project-name">{project.name}</Heading>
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
  );
}

function formatPrice(min: number | null, max: number | null): string {
  const fmt = new Intl.NumberFormat("ar-SY-u-nu-latn");
  if (min !== null && max !== null) return `$${fmt.format(min)} – $${fmt.format(max)}`;
  if (min !== null) return `من $${fmt.format(min)}`;
  if (max !== null) return `حتى $${fmt.format(max)}`;
  return "السعر عند الطلب";
}

function Completion({ date }: { date: string | null }) {
  const completion = projectCompletion(date, new Date());
  return completion ? <p className="project-completion">{completion.name}: {completion.day}{completion.passed ? " (مضى)" : ""}</p> : null;
}
