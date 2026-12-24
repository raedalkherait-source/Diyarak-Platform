import type { NextRequest } from "next/server";
import { backToListing, handleFormPost } from "@/lib/formPost";
import { listingFormFailed } from "@/lib/listingFormStates";
import { saveListingEdit } from "@/lib/ownerListingForms";

/** The listing page's edit form: offer, headline, price and contact (ADR-0100). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  return handleFormPost(request, id, listingFormFailed, (form) => saveListingEdit(id, form));
}

export const GET = backToListing;
