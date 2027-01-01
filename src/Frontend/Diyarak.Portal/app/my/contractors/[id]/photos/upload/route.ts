import type { NextRequest } from "next/server";
import { handleFormPost, contractorPage } from "@/lib/formPost";
import { photoUploadFailed } from "@/lib/listingFormStates";
import { backToPhotos, photosChanged } from "@/lib/photoButtons";
import { uploadPhoto } from "@/lib/uploadPhoto";

type Context = { params: Promise<{ id: string }> };

/** One photo from the contractor page's uploader, which posts each file on its own (ADR-0215). */
export async function POST(request: NextRequest, context: Context): Promise<Response> {
  const { id } = await context.params;
  return handleFormPost(request, id, photoUploadFailed, async (form) => {
    const reply = await uploadPhoto(`/api/market/contractor/${id}/photos`, form, true);
    if (reply.ok) photosChanged("contractors", id);
    return reply;
  }, contractorPage);
}

export async function GET(_request: NextRequest, context: Context): Promise<Response> {
  return backToPhotos("contractors", (await context.params).id);
}
