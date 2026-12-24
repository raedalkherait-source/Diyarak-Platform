import type { NextRequest } from "next/server";
import { backToListing, handleFormPost } from "@/lib/formPost";
import { paymentFailed } from "@/lib/listingFormStates";
import { orderFromForm } from "@/lib/ownerListingForms";

/** The featured listing form: a manual payment for a featured period (ADR-0100). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  return handleFormPost(request, id, paymentFailed, (form) => orderFromForm(id, form));
}

export const GET = backToListing;
