import Link from "next/link";
import { verificationStatusLabels, type AgencyNamesake } from "@/lib/agency";

const shown = 5;

/** Warns a moderator that other agencies have the same name (ADR-0197). */
export function AgencyNamesakes({ agencies }: { agencies: AgencyNamesake[] | null | undefined }) {
  if (!agencies || agencies.length === 0) return null;
  return (
    <div className="warning">
      <strong>الاسم نفسه لدى مكاتب أخرى ({agencies.length}):</strong>
      <ul>
        {agencies.slice(0, shown).map((agency) => (
          <li key={agency.agencyId}>
            <Link href={`/admin/agencies/${agency.agencyId}`}>{agency.name}</Link> · {agency.city} ·{" "}
            {agency.suspended ? "موقوف" : verificationStatusLabels[agency.verificationStatus]}
          </li>
        ))}
      </ul>
      {agencies.length > shown ? <p>ابحث عن الباقي في <Link href="/admin/agencies">المكاتب والباقات</Link>.</p> : null}
    </div>
  );
}
