import type { NextRequest } from "next/server";
import { backToListing, handleFormPost } from "@/lib/formPost";
import { photoUploadFailed } from "@/lib/listingFormStates";
import { uploadFromForm } from "@/lib/ownerListingForms";

/** One photo from the listing page's uploader, which posts each file on its own (ADR-0100). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  return handleFormPost(request, id, photoUploadFailed, (form) => uploadFromForm(id, form));
}

export const GET = backToListing;
