import type { NextRequest } from "next/server";
import { handleFormPost, projectPage } from "@/lib/formPost";
import { photoUploadFailed } from "@/lib/listingFormStates";
import { backToPhotos, photosChanged } from "@/lib/photoButtons";
import { uploadPhoto } from "@/lib/uploadPhoto";

type Context = { params: Promise<{ id: string }> };

/** One photo from the project page's uploader, which posts each file on its own (ADR-0209). */
export async function POST(request: NextRequest, context: Context): Promise<Response> {
  const { id } = await context.params;
  return handleFormPost(request, id, photoUploadFailed, async (form) => {
    const reply = await uploadPhoto(`/api/market/offplan/${id}/photos`, form);
    if (reply.ok) photosChanged("projects", id);
    return reply;
  }, projectPage);
}

export async function GET(_request: NextRequest, context: Context): Promise<Response> {
  return backToPhotos("projects", (await context.params).id);
}
