"use server";

import { revalidatePath } from "next/cache";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import type { ActionAnswer } from "@/components/ActionForm";
import { errorMessage } from "@/lib/errors";
import { parseListingForm, type FormValues } from "@/lib/listingForm";
import { managementFetch, publicPost, type ManagementListing } from "@/lib/managementApi";
import { refreshPublicPages } from "@/lib/publicCache";
import { clearSession, getRefreshToken } from "@/lib/session";
import { codeLifetimeMs, cookieOptions, newPhoneCookie } from "@/lib/sessionCookies";
import { isListingId } from "@/lib/contact";
import { isSessionId } from "@/lib/devices";
import type { ImportProblem } from "@/lib/importFile";
import { typedNumber } from "@/lib/typedNumber";
import { normalizePhone, typedCode } from "@/lib/phone";
import { savedSearchName } from "@/lib/search";

export interface CreateListingState {
  errors?: Record<string, string>;
  formError?: string;
  values?: FormValues;
}

export async function createListing(_state: CreateListingState, form: FormData): Promise<CreateListingState> {
  const parsed = parseListingForm(form);
  if (!parsed.ok) return { errors: parsed.errors, values: parsed.values };

  const { property, listing } = parsed.draft;
  // The form chose these, so that sending it again finds what the first time saved (ADR-0140).
  const propertyId = String(form.get("propertyId") ?? "");
  const listingId = String(form.get("listingId") ?? "");
  if (!isListingId(propertyId) || !isListingId(listingId)) return { formError: "حدّث الصفحة وحاول مجدداً.", values: parsed.values };
  const failed = ({ code, status }: { code: string | null; status: number }) => ({ formError: errorMessage(code, status), values: parsed.values });

  const createdProperty = await managementFetch("/api/market/properties", { method: "POST", json: { ...property, propertyId } });
  if (!createdProperty.ok) {
    if (createdProperty.code !== "market.property.identifier_taken") return failed(createdProperty);

    const saved = await managementFetch<ManagementListing>(`/api/market/listings/${listingId}`);
    // Published in the meantime, perhaps from another tab: leave it as it is, and show it.
    if (saved.ok && saved.value.status !== "Draft") redirect(`/my/listings/${listingId}`);

    const stored = await managementFetch<{ version: number }>(`/api/market/properties/${propertyId}`);
    if (!stored.ok) return failed(stored);
    const replaced = await managementFetch(`/api/market/properties/${propertyId}`, { method: "PUT", json: { ...property, version: stored.value.version } });
    if (!replaced.ok) return failed(replaced);
  }

  let draft = await managementFetch<{ version: number }>("/api/market/listings", { method: "POST", json: { propertyId, listingId } });
  if (!draft.ok && draft.code === "market.listing.identifier_taken")
    draft = await managementFetch<{ version: number }>(`/api/market/listings/${listingId}`);
  if (!draft.ok) return failed(draft);

  const { version } = draft.value;
  const patch = { version, context: listing.context, headline: listing.headline, description: listing.description, availableFromDate: listing.availableFromDate, price: listing.price };

  let notice = "created";
  let updated = await managementFetch(`/api/market/listings/${listingId}`, {
    method: "PATCH",
    json: listing.contact ? { ...patch, contact: listing.contact } : patch,
  });

  // Keep the draft even when contact cannot be enabled; tell the publisher why.
  if (!updated.ok && updated.code === "market.listing.contact_phone_not_verified") {
    notice = "contact-unverified";
    updated = await managementFetch(`/api/market/listings/${listingId}`, { method: "PATCH", json: patch });
  }

  if (!updated.ok) return failed(updated);

  revalidatePath("/my");
  redirect(`/my/listings/${listingId}?notice=${notice}`);
}

/** The headline of a new listing whose answer nobody saw, if it was saved whole (ADR-0179). */
export async function savedHeadline(listingId: string): Promise<string | null> {
  if (!isListingId(listingId)) return null;
  const saved = await managementFetch<ManagementListing>(`/api/market/listings/${listingId}`);
  return saved.ok ? saved.value.headline : null;
}

export async function logout(): Promise<void> {
  const refreshToken = await getRefreshToken();
  if (refreshToken) await publicPost("/api/auth/session/logout", { refreshToken }).catch(() => undefined);
  await clearSession();
  redirect("/");
}

export async function logoutEverywhere(): Promise<ActionAnswer> {
  const result = await managementFetch("/api/auth/session/logout-all", { method: "POST", json: {} });
  // Whoever lost a phone has to know that it is still signed in.
  if (!result.ok) return { error: `لم نستطع تسجيل الخروج من الأجهزة. ${errorMessage(result.code, result.status)}` };
  await clearSession();
  redirect("/login?signedOut=all");
}

export interface ChangePhoneState {
  step: "phone" | "code" | "done";
  phone: string;
  error?: string;
}

/** Sends a code to the account's new number, and moves the account there once it is entered (ADR-0269). */
export async function changePhone(state: ChangePhoneState, form: FormData): Promise<ChangePhoneState> {
  const jar = await cookies();
  const intent = form.get("intent");
  if (intent === "cancel") {
    jar.delete(newPhoneCookie);
    return { step: "phone", phone: state.phone };
  }

  const typed = String(form.get("phone") ?? "");
  const phone = normalizePhone(typed);
  if (!phone) return { step: "phone", phone: typed, error: "أدخل رقم جوال صحيح، مثال: 0912345678" };

  if (intent !== "confirm") {
    const sent = await managementFetch("/api/auth/phone/change-code", { method: "POST", json: { phoneNumber: phone } });
    // The code that came before may still work, so its field stays.
    if (!sent.ok) return { step: state.step === "code" ? "code" : "phone", phone: state.step === "code" ? phone : typed, error: errorMessage(sent.code, sent.status) };
    // Phones load the page again when somebody comes back from their messages (ADR-0175).
    jar.set(newPhoneCookie, phone, cookieOptions(new Date(Date.now() + codeLifetimeMs)));
    return { step: "code", phone };
  }

  const changed = await managementFetch("/api/auth/phone/change", { method: "POST", json: { phoneNumber: phone, code: typedCode(form) } });
  if (!changed.ok) {
    const error = errorMessage(changed.code, changed.status);
    if (changed.code !== "identity.phone.number_taken") return { step: "code", phone, error };
    // The code is used up, and another one would not help.
    jar.delete(newPhoneCookie);
    return { step: "phone", phone: typed, error };
  }

  jar.delete(newPhoneCookie);
  revalidatePath("/my/settings");
  // A contractor's profile shows the new number.
  contractorChanged();
  return { step: "done", phone: "" };
}

export interface SignOutDeviceState {
  error?: string;
}

/** Signs one of the user's other devices out (ADR-0098). A device that already ended just disappears from the list. */
export async function signOutDevice(sessionId: string, _state: SignOutDeviceState, _form: FormData): Promise<SignOutDeviceState> {
  if (!isSessionId(sessionId)) return { error: "حدّث الصفحة وحاول مجدداً." };

  const result = await managementFetch(`/api/auth/sessions/${sessionId}`, { method: "DELETE" });
  if (!result.ok && result.status !== 404) {
    return {
      error: result.code === "identity.session.stale"
        ? "استُخدم هذا الجهاز للتو. حاول مرة أخرى."
        : errorMessage(result.code, result.status),
    };
  }

  revalidatePath("/my/settings");
  return {};
}

export interface DeleteAccountState {
  error?: string;
}

const deleteAccountMessages: Record<string, string> = {
  "market.account_delete.agency_owned": "حسابك مرتبط بمكتب عقاري. أغلق المكتب أولاً من صفحة «مكتبي العقاري»، ثم احذف حسابك.",
  "market.account_delete.concurrent_modification": "تغيّرت بيانات حسابك أثناء الحذف. حاول مرة أخرى.",
};

/** Permanently deletes the signed-in account and its data, then signs out. */
export async function deleteAccount(_state: DeleteAccountState, form: FormData): Promise<DeleteAccountState> {
  if (form.get("confirm") !== "yes") return { error: "أكّد أنك تريد حذف حسابك نهائياً." };

  const result = await managementFetch("/api/account", { method: "DELETE" });
  if (!result.ok) {
    if (result.code && deleteAccountMessages[result.code]) return { error: deleteAccountMessages[result.code] };
    if (result.status === 503) return { error: "تعذر الاتصال بالخدمة حالياً. حاول مرة أخرى بعد قليل." };
    return { error: "تعذر حذف الحساب. حاول مرة أخرى." };
  }

  await clearSession(true);
  refreshPublicPages();
  redirect("/login?accountDeleted=1");
}

/** Permanently deletes a draft listing (with its photos and, if unused, its property). */
export async function deleteDraft(listingId: string, version: number): Promise<ActionAnswer> {
  if (!isListingId(listingId) || !Number.isSafeInteger(version) || version <= 0) return { error: "حدّث الصفحة وحاول مجدداً." };

  const result = await managementFetch(`/api/market/listings/${listingId}?version=${version}`, { method: "DELETE" });

  revalidatePath("/my");
  if (result.ok) redirect("/my?notice=deleted");
  redirect(`/my/listings/${listingId}?notice=delete-failed`);
}

export interface SaveSearchState {
  status?: "saved" | "error";
  message?: string;
  /** The saved search, when the server sends messages about it (ADR-0253). */
  alertsFor?: string;
}

const saveSearchMessages: Record<string, string> = {
  "market.saved_search.duplicate": "هذا البحث محفوظ مسبقاً.",
  "market.saved_search.limit_reached": "وصلت إلى الحد الأقصى (20 بحثاً محفوظاً). احذف بعضها أولاً.",
};

/**
 * Saves the current search filters under a name. Nothing is revalidated: /my/searches is rendered
 * for each request, and revalidating would make Next.js re-render the search page in place, which
 * can leave it stuck (ADR-0101).
 */
export async function saveSearch(query: string, name: string, _state: SaveSearchState): Promise<SaveSearchState> {
  const result = await managementFetch<{ searchId: string; alertsAvailable: boolean }>("/api/market/saved-searches", { method: "POST", json: { name: savedSearchName(name), query } });
  if (!result.ok) return { status: "error", message: saveSearchMessages[result.code ?? ""] ?? errorMessage(result.code, result.status) };

  return { status: "saved", message: "تم حفظ البحث. ستجد عدد الإعلانات الجديدة في «عمليات البحث المحفوظة».", alertsFor: result.value.alertsAvailable ? result.value.searchId : undefined };
}

const savedSearchIdPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Marks a saved search as seen (resetting its "new" count) and opens its results. */
export async function openSavedSearch(searchId: string, href: string): Promise<void> {
  if (!savedSearchIdPattern.test(searchId) || !href.startsWith("/search")) return;
  await managementFetch(`/api/market/saved-searches/${searchId}/seen`, { method: "POST" });
  revalidatePath("/my/searches");
  // The "new" count came from live data; show the same listings rather than a cached page.
  refreshPublicPages();
  redirect(href);
}

/** Turns SMS alerts for a saved search on or off. */
export async function setSavedSearchAlerts(searchId: string, enabled: boolean): Promise<ActionAnswer> {
  if (!savedSearchIdPattern.test(searchId)) return { error: "حدّث الصفحة وحاول مجدداً." };
  const result = await managementFetch(`/api/market/saved-searches/${searchId}/alerts`, { method: "PUT", json: { enabled } });
  revalidatePath("/my/searches");
  if (!result.ok) return { error: errorMessage(result.code, result.status) };
  redirect(`/my/searches?notice=${enabled ? "alerts-on" : "alerts-off"}`);
}

export async function deleteSavedSearch(searchId: string): Promise<ActionAnswer> {
  if (!savedSearchIdPattern.test(searchId)) return { error: "حدّث الصفحة وحاول مجدداً." };
  const result = await managementFetch(`/api/market/saved-searches/${searchId}`, { method: "DELETE" });
  revalidatePath("/my/searches");
  if (!result.ok && result.status !== 404) return { error: errorMessage(result.code, result.status) };
  redirect("/my/searches");
}

export interface AgencyFormState {
  status?: "saved" | "error";
  message?: string;
  values?: Record<string, string>;
}

const agencyMessages: Record<string, string> = {
  "market.agency.invalid_request": "تحقق من البيانات: الاسم بين 2 و 80 حرفاً والمدينة إلزامية.",
  "market.agency.concurrent_modification": "تغيّرت بيانات المكتب في مكان آخر. حدّث الصفحة وحاول مجدداً.",
  "market.agency.name_taken": "هذا اسم مكتب موثّق. أضف إلى الاسم ما يميّز مكتبك، مثل اسم الحي أو المدينة.",
  "market.agency.invalid_transition": "لا يمكن تقديم طلب توثيق الآن.",
};

export interface CloseAgencyState {
  error?: string;
}

/** Permanently closes the signed-in user's agency; their listings stay as personal listings. */
export async function closeAgency(version: number, _state: CloseAgencyState, form: FormData): Promise<CloseAgencyState> {
  if (form.get("confirm") !== "yes") return { error: "أكّد أنك تريد إغلاق المكتب نهائياً." };
  if (!Number.isSafeInteger(version) || version <= 0) return { error: "حدّث الصفحة وحاول مجدداً." };

  const result = await managementFetch(`/api/market/agency?version=${version}`, { method: "DELETE" });
  if (!result.ok) {
    if (result.code === "market.agency.not_found") return { error: "لم يعد هناك مكتب لإغلاقه. حدّث الصفحة." };
    if (result.code && agencyMessages[result.code]) return { error: agencyMessages[result.code] };
    if (result.status === 503) return { error: "تعذر الاتصال بالخدمة حالياً. حاول مرة أخرى بعد قليل." };
    return { error: "تعذر إغلاق المكتب. حاول مرة أخرى." };
  }

  revalidatePath("/my");
  revalidatePath("/my/agency");
  refreshPublicPages();
  redirect("/my/agency?notice=closed");
}

/** Asks moderators to look at the suspended agency again (ADR-0196). */
export async function requestAgencyReview(): Promise<void> {
  const result = await managementFetch("/api/market/agency/review-request", { method: "POST", json: {} });
  revalidatePath("/my/agency");
  if (!result.ok) failedTo("/my/agency", result);
  redirect("/my/agency?notice=review-requested");
}

/** Creates or updates the signed-in user's agency profile. */
export async function saveAgency(version: number | null, _state: AgencyFormState, form: FormData): Promise<AgencyFormState> {
  const values = {
    name: String(form.get("name") ?? "").trim(),
    description: String(form.get("description") ?? "").trim(),
    governorate: String(form.get("governorate") ?? ""),
    city: String(form.get("city") ?? "").trim(),
  };
  const result = await managementFetch("/api/market/agency", {
    method: "PUT",
    json: { ...values, description: values.description || null, governorate: values.governorate || null, version },
  });
  if (!result.ok) return { status: "error", message: agencyMessages[result.code ?? ""] ?? errorMessage(result.code, result.status), values };

  revalidatePath("/my/agency");
  refreshPublicPages();
  redirect("/my/agency?notice=saved");
}

export async function requestAgencyVerification(version: number, _state: AgencyFormState, form: FormData): Promise<AgencyFormState> {
  const registrationNumber = String(form.get("registrationNumber") ?? "").trim();
  if (!registrationNumber || registrationNumber.length > 60) return { status: "error", message: "أدخل رقم السجل التجاري أو الترخيص." };

  const result = await managementFetch("/api/market/agency/verification", { method: "POST", json: { registrationNumber, version } });
  if (!result.ok) return { status: "error", message: agencyMessages[result.code ?? ""] ?? errorMessage(result.code, result.status) };

  revalidatePath("/my/agency");
  redirect("/my/agency?notice=requested");
}

export interface BulkImportState {
  status?: "success" | "error";
  message?: string;
  created?: number;
  failed?: number;
  repeated?: number[];
  problems?: ImportProblem[];
}

export async function bulkImportCsv(_state: BulkImportState, form: FormData): Promise<BulkImportState> {
  const file = form.get("csv");
  if (!(file instanceof File) || file.size === 0) return { status: "error", message: "اختر ملف Excel أو CSV." };
  if (file.size > 2 * 1024 * 1024) return { status: "error", message: "حجم الملف يجب ألا يتجاوز 2 ميغابايت." };

  const body = new FormData();
  body.append("file", file);

  const result = await managementFetch<{ created: number; failed: number; repeated: number[]; problems: ImportProblem[] }>("/api/market/import/csv", {
    method: "POST",
    body,
  });

  if (!result.ok) return { status: "error", message: errorMessage(result.code, result.status) };

  const { created, failed, repeated, problems } = result.value;
  if (created === 0) {
    return failed === 0
      ? { status: "success", message: "كل إعلانات الملف موجودة لديك أصلاً، فلم نضف شيئاً.", created, failed, repeated, problems }
      : { status: "error", message: "لم يُحفظ أي إعلان جديد من هذا الملف.", created, failed, repeated, problems };
  }

  revalidatePath("/my");
  return { status: "success", message: `الإعلانات التي حُفظت مسودات: ${created}.`, created, failed, repeated, problems };
}

// --- Off-plan projects ---

export interface OffPlanProjectFormState {
  status?: "saved" | "error";
  message?: string;
}

interface OffPlanProjectPayload {
  name: string;
  description: string | null;
  governorate: string;
  district: string;
  constructionStatus: string;
  totalUnits: number;
  minPriceUsd: number | null;
  maxPriceUsd: number | null;
  expectedCompletion: string | null;
}

/** A price in US dollars: null when left empty, "invalid" when it is not a price. */
function parsePriceUsd(form: FormData, field: string): number | null | "invalid" {
  const typed = String(form.get(field) ?? "").trim();
  if (typed === "") return null;
  const price = Number(typedNumber(typed) ?? NaN);
  return price > 0 ? price : "invalid";
}

/** The project to save, or what to tell the owner about a number that cannot be read. */
function parseOffPlanForm(form: FormData): OffPlanProjectPayload | string {
  const totalUnits = Number(typedNumber(String(form.get("totalUnits") ?? "")) ?? NaN);
  if (!Number.isSafeInteger(totalUnits) || totalUnits < 1) return "أدخل عدد الوحدات بالأرقام، مثل 120.";
  const minPriceUsd = parsePriceUsd(form, "minPriceUsd");
  const maxPriceUsd = parsePriceUsd(form, "maxPriceUsd");
  if (minPriceUsd === "invalid" || maxPriceUsd === "invalid") return "أدخل السعر بالأرقام، مثل 50000.";

  return {
    name: String(form.get("name") ?? "").trim(),
    description: String(form.get("description") ?? "").trim() || null,
    governorate: String(form.get("governorate") ?? ""),
    district: String(form.get("district") ?? "").trim(),
    constructionStatus: String(form.get("constructionStatus") ?? "Planned"),
    totalUnits,
    minPriceUsd,
    maxPriceUsd,
    expectedCompletion: String(form.get("expectedCompletion") ?? "").trim() || null,
  };
}

/** The form chose the id. Sending it again changes the project that the first time saved (ADR-0147). */
export async function createOffPlanProject(projectId: string, _state: OffPlanProjectFormState, form: FormData): Promise<OffPlanProjectFormState> {
  const payload = parseOffPlanForm(form);
  if (typeof payload === "string") return { status: "error", message: payload };
  let result = await managementFetch("/api/market/offplan", { method: "POST", json: { ...payload, projectId } });
  if (!result.ok && result.code === "market.offplan.identifier_taken") {
    const mine = await managementFetch<{ items: { id: string; version: number; isPublished: boolean }[] }>("/api/market/offplan");
    if (!mine.ok) return { status: "error", message: errorMessage(mine.code, mine.status) };
    const saved = mine.value.items.find((item) => item.id === projectId);
    if (!saved) return { status: "error", message: errorMessage("market.offplan.not_found") };
    // Published in the meantime, perhaps from another tab: leave it as it is, and show it.
    if (saved.isPublished) redirect("/my/projects");
    result = await managementFetch(`/api/market/offplan/${projectId}`, { method: "PUT", json: { ...payload, expectedVersion: saved.version } });
  }
  if (!result.ok) return { status: "error", message: errorMessage(result.code, result.status) };
  revalidatePath("/my/projects");
  redirect("/my/projects?notice=created");
}

/** The version comes from a hidden field, so it is the one the page last rendered, not the first. */
function formVersion(form: FormData): number | null {
  const version = Number(form.get("version"));
  return Number.isSafeInteger(version) && version >= 0 ? version : null;
}

export async function updateOffPlanProject(projectId: string, _state: OffPlanProjectFormState, form: FormData): Promise<OffPlanProjectFormState> {
  const expectedVersion = formVersion(form);
  if (!isListingId(projectId) || expectedVersion === null) return { status: "error", message: errorMessage("market.offplan.not_found") };
  const payload = parseOffPlanForm(form);
  if (typeof payload === "string") return { status: "error", message: payload };
  const result = await managementFetch(`/api/market/offplan/${projectId}`, { method: "PUT", json: { ...payload, expectedVersion } });
  if (!result.ok) return { status: "error", message: errorMessage(result.code, result.status) };
  projectsChanged();
  return { status: "saved", message: "تم حفظ التعديلات." };
}

/** Failed management actions come back to the page with the API's code, shown through errorMessage. */
function failedTo(page: string, result: { status: number; code: string | null }): never {
  redirect(`${page}?error=${encodeURIComponent(result.code ?? String(result.status))}`);
}

function projectsChanged(): void {
  revalidatePath("/my/projects");
  refreshPublicPages();
}

export async function toggleOffPlanPublish(projectId: string, expectedVersion: number, publish: boolean): Promise<void> {
  if (!isListingId(projectId)) failedTo("/my/projects", { status: 404, code: "market.offplan.not_found" });
  const result = await managementFetch<{ isAwaitingApproval: boolean }>(`/api/market/offplan/${projectId}/publish`, { method: "PUT", json: { expectedVersion, publish } });
  projectsChanged();
  if (!result.ok) failedTo("/my/projects", result);
  redirect(`/my/projects?notice=${!publish ? "unpublished" : result.value.isAwaitingApproval ? "submitted" : "published"}`);
}

/** Asks moderators to look at a suspended project again (ADR-0192). */
export async function requestProjectReview(projectId: string): Promise<void> {
  if (!isListingId(projectId)) failedTo("/my/projects", { status: 404, code: "market.offplan.not_found" });
  const result = await managementFetch(`/api/market/offplan/${projectId}/review-request`, { method: "POST", json: {} });
  revalidatePath("/my/projects");
  if (!result.ok) failedTo("/my/projects", result);
  redirect("/my/projects?notice=review-requested");
}

export async function deleteOffPlanProject(projectId: string, form: FormData): Promise<void> {
  if (!isListingId(projectId)) failedTo("/my/projects", { status: 404, code: "market.offplan.not_found" });
  if (form.get("confirm") !== "yes") failedTo("/my/projects", { status: 400, code: "confirm_required" });
  const result = await managementFetch(`/api/market/offplan/${projectId}`, { method: "DELETE" });
  projectsChanged();
  if (!result.ok) failedTo("/my/projects", result);
  redirect("/my/projects?notice=deleted");
}

// --- Contractor ---

export interface ContractorFormState {
  status?: "saved" | "error";
  message?: string;
}

interface ContractorPayload {
  name: string;
  description: string | null;
  governorate: string;
  district: string | null;
  specialty: string;
  phone: string;
}

function parseContractorForm(form: FormData): ContractorPayload {
  return {
    name: String(form.get("name") ?? "").trim(),
    description: String(form.get("description") ?? "").trim() || null,
    governorate: String(form.get("governorate") ?? ""),
    district: String(form.get("district") ?? "").trim() || null,
    specialty: String(form.get("specialty") ?? "GeneralConstruction"),
    // Codes go to mobile numbers only, and an unconfirmed number cannot be published (ADR-0195).
    phone: normalizePhone(String(form.get("phone") ?? "")) ?? "",
  };
}

const contractorPhoneInvalid: ContractorFormState = { status: "error", message: "أدخل رقم جوال صحيح، مثال: 0912345678" };

export async function createContractor(_state: ContractorFormState, form: FormData): Promise<ContractorFormState> {
  const payload = parseContractorForm(form);
  if (!payload.phone) return contractorPhoneInvalid;
  const result = await managementFetch("/api/market/contractor", { method: "POST", json: payload });
  if (!result.ok) return { status: "error", message: errorMessage(result.code, result.status) };
  revalidatePath("/my/contractor");
  redirect("/my/contractor?notice=created");
}

export async function updateContractor(contractorId: string, _state: ContractorFormState, form: FormData): Promise<ContractorFormState> {
  const expectedVersion = formVersion(form);
  if (!isListingId(contractorId) || expectedVersion === null) return { status: "error", message: errorMessage("market.contractor.not_found") };
  const payload = parseContractorForm(form);
  if (!payload.phone) return contractorPhoneInvalid;
  const result = await managementFetch<{ isPhoneConfirmed: boolean }>(`/api/market/contractor/${contractorId}`, { method: "PUT", json: { ...payload, version: expectedVersion } });
  if (!result.ok) return { status: "error", message: errorMessage(result.code, result.status) };
  contractorChanged();
  return { status: "saved", message: result.value.isPhoneConfirmed ? "تم حفظ التعديلات." : "تم حفظ التعديلات. أكّد رقمك الجديد ليظهر ملفك في الدليل." };
}

function contractorChanged(): void {
  revalidatePath("/my/contractor");
  refreshPublicPages();
}

export async function toggleContractorPublish(contractorId: string, expectedVersion: number, publish: boolean): Promise<void> {
  if (!isListingId(contractorId)) failedTo("/my/contractor", { status: 404, code: "market.contractor.not_found" });
  const result = await managementFetch<{ isAwaitingApproval: boolean }>(`/api/market/contractor/${contractorId}/publish`, { method: "PUT", json: { version: expectedVersion, publish } });
  contractorChanged();
  if (!result.ok) failedTo("/my/contractor", result);
  redirect(`/my/contractor?notice=${!publish ? "unpublished" : result.value.isAwaitingApproval ? "submitted" : "published"}`);
}

/** Sends a code to the number on the profile (ADR-0195). */
export async function sendContractorPhoneCode(contractorId: string): Promise<void> {
  if (!isListingId(contractorId)) failedTo("/my/contractor", { status: 404, code: "market.contractor.not_found" });
  const result = await managementFetch(`/api/market/contractor/${contractorId}/phone-code`, { method: "POST", json: {} });
  if (!result.ok) failedTo("/my/contractor", result);
  redirect("/my/contractor?notice=code-sent");
}

export async function confirmContractorPhone(contractorId: string, form: FormData): Promise<void> {
  if (!isListingId(contractorId)) failedTo("/my/contractor", { status: 404, code: "market.contractor.not_found" });
  const result = await managementFetch(`/api/market/contractor/${contractorId}/phone-confirmation`, {
    method: "POST",
    json: { code: typedCode(form) },
  });
  revalidatePath("/my/contractor");
  if (!result.ok) failedTo("/my/contractor", result);
  redirect("/my/contractor?notice=phone-confirmed");
}

/** Asks moderators to look at a suspended profile again (ADR-0194). */
export async function requestContractorReview(contractorId: string): Promise<void> {
  if (!isListingId(contractorId)) failedTo("/my/contractor", { status: 404, code: "market.contractor.not_found" });
  const result = await managementFetch(`/api/market/contractor/${contractorId}/review-request`, { method: "POST", json: {} });
  revalidatePath("/my/contractor");
  if (!result.ok) failedTo("/my/contractor", result);
  redirect("/my/contractor?notice=review-requested");
}

export async function deleteContractor(contractorId: string, form: FormData): Promise<void> {
  if (!isListingId(contractorId)) failedTo("/my/contractor", { status: 404, code: "market.contractor.not_found" });
  if (form.get("confirm") !== "yes") failedTo("/my/contractor", { status: 400, code: "confirm_required" });
  const result = await managementFetch(`/api/market/contractor/${contractorId}`, { method: "DELETE" });
  contractorChanged();
  if (!result.ok) failedTo("/my/contractor", result);
  redirect("/my/contractor?notice=deleted");
}

// --- Reviews ---

export interface ReviewFormState {
  formError?: string;
  success?: boolean;
}

export async function submitReview(
  _state: ReviewFormState,
  form: FormData,
): Promise<ReviewFormState> {
  const subjectId = form.get("subjectId") as string;
  const subjectType = form.get("subjectType") as string;
  const rating = parseInt(form.get("rating") as string, 10);
  const comment = (form.get("comment") as string)?.trim() || null;

  if (!subjectId || !subjectType || !rating || rating < 1 || rating > 5) {
    return { formError: "يرجى تعبئة جميع الحقول المطلوبة." };
  }

  const result = await managementFetch("/api/market/reviews", {
    method: "POST",
    json: { subjectId, subjectType, rating, comment },
  });

  if (!result.ok) {
    const messages: Record<string, string> = {
      "market.review.already_reviewed": "لقد قمت بتقييم هذا المقاول/المكتب مسبقاً.",
      "market.review.cannot_review_own": "لا يمكنك تقييم ملفك الشخصي.",
      "market.review.subject_not_found": "لم يتم العثور على الملف المطلوب.",
    };
    return { formError: messages[result.code ?? ""] ?? "حدث خطأ أثناء إرسال التقييم." };
  }

  refreshPublicPages();
  return { success: true };
}

/** Takes the author's own review back. One that is gone already is what they wanted. */
export async function deleteReview(reviewId: string): Promise<ActionAnswer> {
  if (!isListingId(reviewId)) return { error: "حدّث الصفحة وحاول مجدداً." };
  const result = await managementFetch(`/api/market/reviews/${reviewId}`, {
    method: "DELETE",
  });

  if (!result.ok && result.status !== 404) return { error: "تعذّر حذف التقييم. حاول مجدداً." };

  refreshPublicPages();
  return {};
}

/** The owner of an agency or a contractor profile answers a review in public, or changes the answer (ADR-0256). */
export async function replyToReview(reviewId: string, form: FormData): Promise<ActionAnswer> {
  const text = String(form.get("reply") ?? "").trim();
  if (!isListingId(reviewId)) return { error: "حدّث الصفحة وحاول مجدداً." };
  if (!text) return { error: "اكتب ردك أولاً." };

  const result = await managementFetch(`/api/market/reviews/${reviewId}/reply`, { method: "PUT", json: { text } });
  if (!result.ok) return { error: result.status === 404 ? "لم يعد هذا التقييم موجوداً. حدّث الصفحة." : "تعذّر نشر ردك. حاول مجدداً." };
  refreshPublicPages();
  return {};
}

export async function deleteReviewReply(reviewId: string): Promise<ActionAnswer> {
  if (!isListingId(reviewId)) return { error: "حدّث الصفحة وحاول مجدداً." };
  const result = await managementFetch(`/api/market/reviews/${reviewId}/reply`, { method: "DELETE" });
  if (!result.ok && result.status !== 404) return { error: "تعذّر حذف ردك. حاول مجدداً." };
  refreshPublicPages();
  return {};
}
