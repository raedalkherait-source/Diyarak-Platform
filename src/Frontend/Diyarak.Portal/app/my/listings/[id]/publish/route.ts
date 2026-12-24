import type { NextRequest } from "next/server";
import { backToListing, handleFormPost } from "@/lib/formPost";
import { publishFailed } from "@/lib/listingFormStates";
import { publishFromForm } from "@/lib/ownerListingForms";

/** The publish button of a draft (ADR-0100). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  return handleFormPost(request, id, publishFailed, (form) => publishFromForm(id, form));
}

export const GET = backToListing;
