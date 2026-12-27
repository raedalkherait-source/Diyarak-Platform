/** Agency shapes returned by the API (ADR-0068). */

export interface OwnerAgency {
  agencyId: string;
  version: number;
  name: string;
  description: string | null;
  governorate: string | null;
  city: string;
  verificationStatus: "None" | "Pending" | "Verified" | "Rejected";
  registrationNumber: string | null;
  verificationNote: string | null;
  verifiedAt: string | null;
  /** Why moderators took it down, or null (ADR-0196). */
  suspensionReason: string | null;
  /** When it asked for a decision, or null. */
  reviewRequestedAt: string | null;
  /** Whether a new name waits for moderators (ADR-0203). Only in the answer to its owner. */
  newNamesWait?: boolean;
}

/** Whether visitors do not see the agency yet, because moderators have not seen its name (ADR-0203). */
export function awaitsApproval(agency: Pick<OwnerAgency, "suspensionReason" | "reviewRequestedAt">): boolean {
  return agency.suspensionReason === null && agency.reviewRequestedAt !== null;
}

/** Another agency with the same name, as moderators see it (ADR-0197). */
export interface AgencyNamesake {
  agencyId: string;
  name: string;
  city: string;
  verificationStatus: OwnerAgency["verificationStatus"];
  suspended: boolean;
}

export interface PublicAgencyProfile {
  agencyId: string;
  name: string;
  description: string | null;
  governorate: string | null;
  city: string;
  verified: boolean;
  verifiedAt: string | null;
}

export const verificationStatusLabels: Record<OwnerAgency["verificationStatus"], string> = {
  None: "غير موثّق",
  Pending: "طلب التوثيق قيد المراجعة",
  Verified: "مكتب موثّق",
  Rejected: "رُفض طلب التوثيق",
};

export function isAgencyId(value: string): boolean {
  return /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value);
}
