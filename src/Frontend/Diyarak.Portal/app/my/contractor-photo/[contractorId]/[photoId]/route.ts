import { privatePhotoResponse } from "@/lib/privatePhoto";

/** A photo of the owner's own contractor profile, in any status, or a small preview of it with `?w=` (ADR-0215). The API checks who asks. */
export async function GET(request: Request, context: { params: Promise<{ contractorId: string; photoId: string }> }) {
  const { contractorId, photoId } = await context.params;
  return privatePhotoResponse(request, contractorId, photoId, (contractor, photo) => `/api/market/contractor/${contractor}/photos/${photo}/content`);
}
