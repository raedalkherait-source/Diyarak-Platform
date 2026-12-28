export type TransactionIntent = "Rent" | "Sell" | "RentForLimitedPeriod";
export type PublishingRole = "Owner" | "Tenant" | "ProfessionalOrAgent";

export interface PublicListingPhoto {
  photoId: string;
  url: string;
}

export interface PublicListingArea {
  value: number;
  unit: string;
}

export interface ListingPrice {
  isOnRequest: boolean;
  amount: number | null;
  currency: string | null;
  /** What a rent is paid for: Month, Year or Day; null for a sale, and where nobody said (ADR-0224). */
  rentPeriod: string | null;
  /** Whether the publisher would take less (ADR-0242). */
  isNegotiable?: boolean;
}

export interface PublicListing {
  listingId: string;
  context: { publishingRole: PublishingRole; transactionIntent: TransactionIntent };
  headline: string;
  /** Only in the answer about one listing, and only if the publisher wrote one (ADR-0218). */
  description?: string;
  /** Both only in the answer about one listing (ADR-0225). */
  publishedAt?: string;
  /** When it was last confirmed, edited or made public again. */
  updatedAt?: string;
  price: ListingPrice;
  property: {
    category: string;
    location: {
      city: string;
      postalCode: string | null;
      governorate: string | null;
      district: string | null;
      approximate: { latitude: number; longitude: number; radiusMeters: number } | null;
    };
    livingArea: PublicListingArea | null;
    totalRooms: number | null;
    bedroomCount: number | null;
    bathroomCount: number | null;
    furnishingQuality: string | null;
    features: string[];
    constructionYear: number | null;
    commercialSubtype: string | null;
    parkingSpaceCount: number | null;
    legalTitleType: string | null;
    finishingLevel: string | null;
    floorNumber: number | null;
    buildingFloorCount: number | null;
  };
  availableFromDate: string | null;
  photos: PublicListingPhoto[];
  /** Which contact channels exist. The number itself is fetched on demand. */
  contact: { allowCalls: boolean; allowWhatsApp: boolean } | null;
  agency: { agencyId: string; name: string; verified: boolean } | null;
  /** Only among saved listings: the price when it was saved, if it is another one now (ADR-0226). */
  savedPrice?: ListingPrice;
  /** A paid featured period is running (ADR-0071). Absent on single-listing responses. */
  featured?: boolean;
}

export interface PublicListingContact {
  phoneNumber: string;
  callUrl: string | null;
  whatsAppUrl: string | null;
}

/** What everyone may still see of a sold or rented listing for 90 days (ADR-0113). */
export interface PublicListingClosure {
  listingId: string;
  reason: "Sold" | "Rented";
  transactionIntent: string;
  propertyCategory: string;
  commercialSubtype: string | null;
  governorate: string | null;
}

export interface PublicListingPage {
  items: PublicListing[];
  page: number;
  pageSize: number;
  hasMore: boolean;
}
