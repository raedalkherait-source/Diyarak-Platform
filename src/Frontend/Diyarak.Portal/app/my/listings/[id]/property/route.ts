import type { NextRequest } from "next/server";
import { backToListing, handleFormPost } from "@/lib/formPost";
import { listingFormFailed } from "@/lib/listingFormStates";
import { savePropertyEdit } from "@/lib/ownerListingForms";

/** The listing page's property form: location and property details (ADR-0100). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  return handleFormPost(request, id, listingFormFailed, (form) => savePropertyEdit(id, form));
}

export const GET = backToListing;
