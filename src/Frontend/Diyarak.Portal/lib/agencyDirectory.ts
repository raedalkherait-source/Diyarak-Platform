import { governorateLabels } from "./labels";

/** What the address of the directory asks for; anything it does not know is left out. */
export interface AgencyDirectoryQuery {
  page: number;
  governorate?: string;
  search?: string;
}

const lastPage = 500;
export const maximumAgencySearchLength = 100;

export function agencyDirectoryQuery(params: { page?: string; governorate?: string; q?: string }): AgencyDirectoryQuery {
  const page = Number(params.page ?? "1");
  const search = params.q?.trim().slice(0, maximumAgencySearchLength);
  return {
    page: Number.isInteger(page) && page >= 1 && page <= lastPage ? page : 1,
    governorate: params.governorate && Object.hasOwn(governorateLabels, params.governorate) ? params.governorate : undefined,
    search: search || undefined,
  };
}

export function agencyDirectoryHref({ page, governorate, search }: AgencyDirectoryQuery): string {
  const params = new URLSearchParams();
  if (search) params.set("q", search);
  if (governorate) params.set("governorate", governorate);
  if (page > 1) params.set("page", String(page));
  const query = params.toString();
  return query ? `/agencies?${query}` : "/agencies";
}

/** "إعلان منشور", "إعلانان منشوران", "5 إعلانات منشورة", "20 إعلاناً منشوراً". */
export function publishedListingsText(count: number): string {
  if (count === 0) return "لا إعلانات منشورة الآن";
  if (count === 1) return "إعلان منشور";
  if (count === 2) return "إعلانان منشوران";
  const rest = count % 100;
  if (rest >= 3 && rest <= 10) return `${count} إعلانات منشورة`;
  return rest >= 11 ? `${count} إعلاناً منشوراً` : `${count} إعلان منشور`;
}
