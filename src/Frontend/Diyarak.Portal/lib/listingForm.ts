import {
  areaUnitLabels,
  categoryLabels,
  commercialSubtypeLabels,
  featureLabels,
  finishingLevelLabels,
  governorateLabels,
  legalTitleLabels,
  publishingRoleLabels, rentPeriodLabels,
  transactionIntentLabels,
} from "./labels";
import { maximumDunums, maximumSquareMeters } from "./area";
import { availableFromText, isAvailabilityDate } from "./availability";
import { parseCoordinates } from "./geo";
import { normalizePhone } from "./phone";
import { hasFeature, hasField } from "./propertyKinds";
import type { ManagementListing } from "./managementApi";
import { typedNumber } from "./typedNumber";

export type FormValues = Record<string, string | string[]>;

export interface ListingDraft {
  property: Record<string, unknown>;
  listing: {
    context: { publishingRole: string; transactionIntent: string };
    headline: string;
    /** In the publisher's own words (ADR-0218). */
    description: string | null;
    availableFromDate: string | null;
    price: { isOnRequest: true } | { isOnRequest: false; amount: number; currency: string; rentPeriod: string | null; isNegotiable: boolean };
    contact: { allowCalls: boolean; allowWhatsApp: boolean } | null;
  };
}

export type ParseResult =
  /** contactPhone: the number that the account is to show, or null when the listing offers no contact. */
  | { ok: true; draft: ListingDraft; contactPhone: string | null; values: FormValues }
  | { ok: false; errors: Record<string, string>; values: FormValues };

const singleFields = [
  "category", "commercialSubtype", "governorate", "city", "district", "livingArea", "livingAreaUnit", "totalRooms",
  "bedroomCount", "bathroomCount", "floorNumber", "buildingFloorCount", "constructionYear", "parkingSpaceCount", "legalTitleType",
  "finishingLevel", "transactionIntent", "publishingRole", "headline", "description", "availableFromDate", "priceMode", "priceAmount",
  "priceCurrency", "rentPeriod", "priceNegotiable", "allowCalls", "allowWhatsApp", "contactPhone", "latitude", "longitude",
] as const;

/** The longest description, counted as in the listing domain. */
export const maximumDescription = 3000;

export function readValues(form: FormData): FormValues {
  const values: FormValues = {};
  for (const name of singleFields) {
    const value = form.get(name);
    values[name] = typeof value === "string" ? value.trim() : "";
  }
  // As the API keeps it, so that a saved text does not look changed: one kind of line break, no two empty lines in a row.
  values.description = (values.description as string).replace(/\r\n?/g, "\n").replace(/\n[^\S\n]*\n\s*\n/g, "\n\n");
  values.features = form.getAll("features").filter((value): value is string => typeof value === "string");
  return values;
}

/** As in the property domain. */
export const lowestFloor = -5;
export const highestFloor = 200;

/** Old houses count too, and flats are sold years before they are built. */
const earliestConstructionYear = 1000;
const yearsAhead = 10;

function oneOf(value: string, allowed: Record<string, string>): boolean {
  return Object.prototype.hasOwnProperty.call(allowed, value);
}

/** Whether an offer is a rent, which is paid for a month, a year or a day (ADR-0224). */
export const isRent = (transactionIntent: string): boolean => transactionIntent === "Rent" || transactionIntent === "RentForLimitedPeriod";

function integer(value: string, min: number, max: number): number | null | "invalid" {
  if (value === "") return null;
  const number = typedNumber(value);
  if (number === null || !/^-?\d+$/.test(number)) return "invalid";
  const parsed = Number(number);
  return parsed >= min && parsed <= max ? parsed : "invalid";
}

function decimal(value: string, min: number, max: number): number | null | "invalid" {
  if (value === "") return null;
  const number = typedNumber(value);
  if (number === null || !/^\d+(\.\d{1,2})?$/.test(number)) return "invalid";
  const parsed = Number(number);
  return parsed >= min && parsed <= max ? parsed : "invalid";
}

/** Property fields the portal edits; any other property data is preserved on update. */
export const managedPropertyKeys = [
  "livingArea", "totalRooms", "bedroomCount", "bathroomCount", "floorNumber", "buildingFloorCount",
  "constructionYear", "parkingSpaceCount", "legalTitleType", "finishingLevel", "commercialSubtype", "features",
] as const;

/**
 * Validates location and property fields (everything but the category) and returns the property
 * payload for the given category. Errors are added to {@link errors}.
 */
function parsePropertyFields(values: FormValues, category: string, errors: Record<string, string>): Record<string, unknown> {
  const v = (name: string) => values[name] as string;

  if (category === "CommercialProperty" && v("commercialSubtype") && !oneOf(v("commercialSubtype"), commercialSubtypeLabels))
    errors.commercialSubtype = "النوع التجاري غير صالح.";
  if (!oneOf(v("governorate"), governorateLabels)) errors.governorate = "اختر المحافظة.";
  if (!v("city") || v("city").length > 100) errors.city = "أدخل المدينة.";
  if (v("district").length > 100) errors.district = "اسم الحي طويل جداً.";
  const location = parseCoordinates(v("latitude"), v("longitude"));
  if (location === "invalid") errors.location = "اختر موقعاً داخل سوريا على الخريطة.";

  // A form opened before the unit could be chosen sends none.
  const areaUnit = v("livingAreaUnit") || "SquareMeter";
  const inMeters = areaUnit === "SquareMeter";
  const livingArea = decimal(v("livingArea"), inMeters ? 1 : 0.01, inMeters ? maximumSquareMeters : maximumDunums);
  if (!oneOf(areaUnit, areaUnitLabels)) errors.livingAreaUnit = "اختر وحدة المساحة.";
  else if (livingArea === "invalid")
    errors.livingArea = inMeters ? "أدخل مساحة بين 1 و 100,000 م²، أو اختر الدونم للأراضي الأكبر." : "أدخل مساحة بين 0.01 و 10,000.";
  const totalRooms = integer(v("totalRooms"), 0, 100);
  if (totalRooms === "invalid") errors.totalRooms = "عدد غير صالح.";
  const bedroomCount = integer(v("bedroomCount"), 0, 100);
  if (bedroomCount === "invalid") errors.bedroomCount = "عدد غير صالح.";
  const bathroomCount = integer(v("bathroomCount"), 0, 100);
  if (bathroomCount === "invalid") errors.bathroomCount = "عدد غير صالح.";
  const floorNumber = integer(v("floorNumber"), lowestFloor, highestFloor);
  if (floorNumber === "invalid") errors.floorNumber = "الطابق بين -5 و 200 (0 للأرضي).";
  const buildingFloorCount = integer(v("buildingFloorCount"), 1, 200);
  if (buildingFloorCount === "invalid") errors.buildingFloorCount = "عدد غير صالح.";
  if (typeof floorNumber === "number" && typeof buildingFloorCount === "number" && floorNumber > buildingFloorCount)
    errors.floorNumber = "الطابق أعلى من عدد طوابق البناء.";
  const latestConstructionYear = new Date().getUTCFullYear() + yearsAhead;
  const constructionYear = integer(v("constructionYear"), earliestConstructionYear, latestConstructionYear);
  if (constructionYear === "invalid") errors.constructionYear = `أدخل السنة بأربعة أرقام، حتى ${latestConstructionYear}.`;
  const parkingSpaceCount = integer(v("parkingSpaceCount"), 0, 1000);
  if (parkingSpaceCount === "invalid") errors.parkingSpaceCount = "عدد غير صالح.";

  if (v("legalTitleType") && !oneOf(v("legalTitleType"), legalTitleLabels)) errors.legalTitleType = "قيمة غير صالحة.";
  if (v("finishingLevel") && !oneOf(v("finishingLevel"), finishingLevelLabels)) errors.finishingLevel = "قيمة غير صالحة.";
  const features = values.features as string[];
  if (features.some((feature) => !oneOf(feature, featureLabels))) errors.features = "ميزة غير معروفة.";

  const property: Record<string, unknown> = {
    category,
    address: {
      governorate: v("governorate"),
      city: v("city"),
      ...(v("district") ? { district: v("district") } : {}),
      ...(location && location !== "invalid" ? { location } : {}),
    },
  };
  const optional: Record<string, unknown> = {
    livingArea: livingArea === null || livingArea === "invalid" ? undefined : { value: livingArea, unit: areaUnit },
    totalRooms, bedroomCount, bathroomCount, floorNumber, buildingFloorCount, constructionYear, parkingSpaceCount,
    legalTitleType: v("legalTitleType") || undefined,
    finishingLevel: v("finishingLevel") || undefined,
    commercialSubtype: category === "CommercialProperty" ? v("commercialSubtype") || undefined : undefined,
    features: features.length > 0 ? features : undefined,
  };
  for (const [key, value] of Object.entries(optional))
    if (value !== null && value !== undefined && value !== "invalid") property[key] = value;

  return property;
}

/** Validates the "new listing" form and maps it to API payloads. */
export function parseListingForm(form: FormData): ParseResult {
  const values = readValues(form);
  const v = (name: string) => values[name] as string;
  const errors: Record<string, string> = {};

  if (!oneOf(v("category"), categoryLabels)) errors.category = "اختر نوع العقار.";
  // Typed before another kind of property was chosen, and hidden since.
  const asked: FormValues = Object.fromEntries(Object.entries(values).map(([name, value]) => [name, hasField(v("category"), name) ? value : ""]));
  asked.features = (values.features as string[]).filter((feature) => hasFeature(v("category"), feature));
  const property = parsePropertyFields(asked, v("category"), errors);

  if (!oneOf(v("transactionIntent"), transactionIntentLabels)) errors.transactionIntent = "اختر نوع العرض.";
  if (!oneOf(v("publishingRole"), publishingRoleLabels)) errors.publishingRole = "اختر صفة المعلن.";
  if (v("headline").length < 5 || v("headline").length > 120) errors.headline = "العنوان بين 5 و 120 حرفاً.";
  if (v("description").length > maximumDescription) errors.description = "الوصف طويل جداً: اختصره إلى 3000 حرف.";
  if (v("availableFromDate") && !isAvailabilityDate(v("availableFromDate"), new Date())) errors.availableFromDate = "اختر تاريخاً صحيحاً خلال خمس سنوات.";

  let price: ListingDraft["listing"]["price"] = { isOnRequest: true };
  if (v("priceMode") !== "onRequest") {
    const amount = decimal(v("priceAmount"), 1, 1e13);
    if (amount === null || amount === "invalid") errors.priceAmount = "أدخل السعر بالأرقام.";
    if (!["USD", "SYP"].includes(v("priceCurrency"))) errors.priceCurrency = "اختر العملة.";
    const rentPeriod = isRent(v("transactionIntent")) ? v("rentPeriod") : null;
    if (rentPeriod !== null && !oneOf(rentPeriod, rentPeriodLabels)) errors.rentPeriod = "اختر عن أي مدة هذا الإيجار.";
    if (typeof amount === "number") price = { isOnRequest: false, amount, currency: v("priceCurrency"), rentPeriod, isNegotiable: v("priceNegotiable") === "on" };
  }

  const allowCalls = v("allowCalls") === "on";
  const allowWhatsApp = v("allowWhatsApp") === "on";
  const contactPhone = allowCalls || allowWhatsApp ? normalizePhone(v("contactPhone")) : null;
  if ((allowCalls || allowWhatsApp) && !contactPhone) errors.contactPhone = "أدخل رقم جوال صحيح، مثال: 0912345678، أو ألغِ خياري الاتصال وواتساب.";

  if (Object.keys(errors).length > 0) return { ok: false, errors, values };

  return {
    ok: true,
    values,
    contactPhone,
    draft: {
      property,
      listing: {
        context: { publishingRole: v("publishingRole"), transactionIntent: v("transactionIntent") },
        headline: v("headline"),
        description: v("description") || null,
        availableFromDate: v("availableFromDate") || null,
        price,
        contact: allowCalls || allowWhatsApp ? { allowCalls, allowWhatsApp } : null,
      },
    },
  };
}

/** The property as returned by GET /api/market/properties/{id}. */
export interface ManagementProperty {
  propertyId: string;
  version: number;
  category: string;
  address: {
    street: string | null;
    houseNumber: string | null;
    postalCode: string | null;
    city: string;
    location: { latitude: number; longitude: number } | null;
    governorate: string | null;
    district: string | null;
  };
  livingArea: { value: number; unit: string } | null;
  totalRooms: number | null;
  bedroomCount: number | null;
  bathroomCount: number | null;
  floorNumber: number | null;
  buildingFloorCount: number | null;
  legalTitleType: string | null;
  finishingLevel: string | null;
  commercialSubtype: string | null;
  features: string[];
  [key: string]: unknown;
}

/** Prefills the property edit form from the stored property. */
export function propertyFormValues(property: ManagementProperty): FormValues {
  const text = (value: unknown) => (value === null || value === undefined ? "" : String(value));
  return {
    governorate: text(property.address.governorate),
    city: property.address.city,
    district: text(property.address.district),
    latitude: text(property.address.location?.latitude),
    longitude: text(property.address.location?.longitude),
    livingArea: text(property.livingArea?.value),
    livingAreaUnit: property.livingArea?.unit ?? "SquareMeter",
    totalRooms: text(property.totalRooms),
    bedroomCount: text(property.bedroomCount),
    bathroomCount: text(property.bathroomCount),
    floorNumber: text(property.floorNumber),
    buildingFloorCount: text(property.buildingFloorCount),
    constructionYear: text(property.constructionYear),
    parkingSpaceCount: text(property.parkingSpaceCount),
    legalTitleType: text(property.legalTitleType),
    finishingLevel: text(property.finishingLevel),
    commercialSubtype: text(property.commercialSubtype),
    features: property.features.filter((feature) => oneOf(feature, featureLabels)),
  };
}

function withoutNulls(value: Record<string, unknown>): Record<string, unknown> {
  return Object.fromEntries(Object.entries(value).filter(([, item]) => item !== null && item !== undefined));
}

/**
 * Builds the full replacement body for PUT /api/market/properties/{id}: the stored property with
 * the portal-managed fields replaced by {@link edited}. Fields the portal does not show (street,
 * other areas, the year of modernization, features without a portal label…) are kept unchanged.
 */
export function mergePropertyReplacement(existing: ManagementProperty, edited: Record<string, unknown>): Record<string, unknown> {
  const { propertyId: _id, version, address, features, ...details } = existing;
  const body = withoutNulls(details);
  for (const key of managedPropertyKeys) delete body[key];

  const editedAddress = edited.address as Record<string, unknown>;
  // The portal manages governorate, city, district and the map pin; street, house number and
  // postal code are kept as stored.
  const mergedAddress = withoutNulls({ ...address, governorate: undefined, city: undefined, district: undefined, location: undefined });
  const preservedFeatures = features.filter((feature) => !oneOf(feature, featureLabels));
  const editedFeatures = (edited.features as string[] | undefined) ?? [];
  const mergedFeatures = [...editedFeatures, ...preservedFeatures];

  const result: Record<string, unknown> = { ...body };
  for (const [key, value] of Object.entries(edited)) if (key !== "address" && key !== "features") result[key] = value;
  result.category = existing.category;
  result.address = { ...mergedAddress, ...editedAddress };
  if (mergedFeatures.length > 0) result.features = mergedFeatures;
  result.version = version;
  return result;
}

export type PropertyEditParseResult =
  | { ok: true; replacement: Record<string, unknown>; values: FormValues }
  | { ok: false; errors: Record<string, string>; values: FormValues };

/** Validates the property edit form and merges it onto the stored property. */
export function parsePropertyEditForm(form: FormData, existing: ManagementProperty): PropertyEditParseResult {
  const values = readValues(form);
  const errors: Record<string, string> = {};
  const edited = parsePropertyFields(values, existing.category, errors);

  if (Object.keys(errors).length > 0) return { ok: false, errors, values };
  return { ok: true, values, replacement: mergePropertyReplacement(existing, edited) };
}

/** What the edit form shows for a listing, as the form itself sends it. */
export function listingEditValues(listing: Pick<ManagementListing, "context" | "headline" | "description" | "availableFromDate" | "price" | "contact">): FormValues {
  const known = listing.price?.isOnRequest === false;
  return {
    transactionIntent: listing.context?.transactionIntent ?? "",
    publishingRole: listing.context?.publishingRole ?? "Owner",
    headline: listing.headline ?? "",
    description: listing.description ?? "",
    availableFromDate: listing.availableFromDate ?? "",
    priceMode: known ? "known" : "onRequest",
    // Not in the form while the price is on request.
    priceAmount: known ? String(listing.price?.amount ?? "") : "",
    priceCurrency: known ? (listing.price?.currency ?? "USD") : "",
    // Nor in the form of a sale.
    rentPeriod: known ? (listing.price?.rentPeriod ?? "") : "",
    priceNegotiable: known && listing.price?.isNegotiable ? "on" : "",
    allowCalls: listing.contact?.allowCalls ? "on" : "",
    allowWhatsApp: listing.contact?.allowWhatsApp ? "on" : "",
  };
}

export interface ListingEdit {
  context: { publishingRole: string; transactionIntent: string };
  headline: string;
  description: string | null;
  availableFromDate: string | null;
  price: ListingDraft["listing"]["price"];
  contact: { allowCalls: boolean; allowWhatsApp: boolean } | null;
}

export type EditParseResult =
  | { ok: true; edit: ListingEdit; values: FormValues }
  | { ok: false; errors: Record<string, string>; values: FormValues };

/** Validates the edit form for an existing listing (offer, headline, price, contact). */
export function parseListingEditForm(form: FormData): EditParseResult {
  const values = readValues(form);
  const v = (name: string) => values[name] as string;
  const errors: Record<string, string> = {};

  if (!oneOf(v("transactionIntent"), transactionIntentLabels)) errors.transactionIntent = "اختر نوع العرض.";
  if (!oneOf(v("publishingRole"), publishingRoleLabels)) errors.publishingRole = "اختر صفة المعلن.";
  if (v("headline").length < 5 || v("headline").length > 120) errors.headline = "العنوان بين 5 و 120 حرفاً.";
  if (v("description").length > maximumDescription) errors.description = "الوصف طويل جداً: اختصره إلى 3000 حرف.";
  if (v("availableFromDate") && !isAvailabilityDate(v("availableFromDate"), new Date())) errors.availableFromDate = "اختر تاريخاً صحيحاً خلال خمس سنوات.";

  let price: ListingEdit["price"] = { isOnRequest: true };
  if (v("priceMode") !== "onRequest") {
    const amount = decimal(v("priceAmount"), 1, 1e13);
    if (amount === null || amount === "invalid") errors.priceAmount = "أدخل السعر بالأرقام.";
    if (!["USD", "SYP"].includes(v("priceCurrency"))) errors.priceCurrency = "اختر العملة.";
    const rentPeriod = isRent(v("transactionIntent")) ? v("rentPeriod") : null;
    if (rentPeriod !== null && !oneOf(rentPeriod, rentPeriodLabels)) errors.rentPeriod = "اختر عن أي مدة هذا الإيجار.";
    if (typeof amount === "number") price = { isOnRequest: false, amount, currency: v("priceCurrency"), rentPeriod, isNegotiable: v("priceNegotiable") === "on" };
  }

  const allowCalls = v("allowCalls") === "on";
  const allowWhatsApp = v("allowWhatsApp") === "on";

  if (Object.keys(errors).length > 0) return { ok: false, errors, values };

  return {
    ok: true,
    values,
    edit: {
      context: { publishingRole: v("publishingRole"), transactionIntent: v("transactionIntent") },
      headline: v("headline"),
      description: v("description") || null,
      availableFromDate: v("availableFromDate") || null,
      price,
      contact: allowCalls || allowWhatsApp ? { allowCalls, allowWhatsApp } : null,
    },
  };
}

/**
 * What the form for a new listing starts with when it is to be like one that the publisher has (ADR-0241). Two listings
 * of the same name would look like one published twice, so the headline is left to write.
 */
export function likeListingValues(
  listing: Pick<ManagementListing, "context" | "headline" | "description" | "availableFromDate" | "price" | "contact">,
  property: ManagementProperty,
  now: Date,
): FormValues {
  const values: FormValues = { ...listingEditValues(listing), ...propertyFormValues(property), category: property.category, headline: "" };
  // A day that has come says nothing about the next property.
  if (availableFromText(listing.availableFromDate, now) === "الآن") values.availableFromDate = "";
  if (!listing.price) values.priceMode = "known";
  return values;
}
