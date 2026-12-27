import { contractorSpecialtyLabels, governorateLabels } from "./labels";

/** What the address of the directory asks for; anything it does not know is left out. */
export interface ContractorDirectoryQuery {
  page: number;
  governorate?: string;
  specialty?: string;
  search?: string;
}

const lastPage = 1000;
export const maximumContractorSearchLength = 100;

const known = (labels: Record<string, string>, value?: string) => (value && Object.hasOwn(labels, value) ? value : undefined);

export function contractorDirectoryQuery(params: { page?: string; governorate?: string; specialty?: string; q?: string }): ContractorDirectoryQuery {
  const page = Number(params.page ?? "1");
  return {
    page: Number.isInteger(page) && page >= 1 && page <= lastPage ? page : 1,
    governorate: known(governorateLabels, params.governorate),
    specialty: known(contractorSpecialtyLabels, params.specialty),
    search: params.q?.trim().slice(0, maximumContractorSearchLength) || undefined,
  };
}

export function contractorDirectoryHref({ page, governorate, specialty, search }: ContractorDirectoryQuery): string {
  const params = new URLSearchParams();
  if (search) params.set("q", search);
  if (specialty) params.set("specialty", specialty);
  if (governorate) params.set("governorate", governorate);
  if (page > 1) params.set("page", String(page));
  const query = params.toString();
  return query ? `/contractors?${query}` : "/contractors";
}

/** "دليل المقاولين في سوريا", "مقاولون في حلب — دهان". */
export function contractorDirectoryTitle({ governorate, specialty }: ContractorDirectoryQuery): string {
  const place = governorate ? governorateLabels[governorate] : "سوريا";
  return specialty ? `مقاولون في ${place} — ${contractorSpecialtyLabels[specialty]}` : `دليل المقاولين في ${place}`;
}
