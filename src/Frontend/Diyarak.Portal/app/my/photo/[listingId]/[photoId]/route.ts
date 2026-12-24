import { privatePhotoResponse } from "@/lib/privatePhoto";

/**
 * Streams a photo of the owner's listing in any status, or a small preview of it with `?w=`
 * (ADR-0103). The API enforces ownership with the session token.
 */
export async function GET(request: Request, context: { params: Promise<{ listingId: string; photoId: string }> }) {
  const { listingId, photoId } = await context.params;
  return privatePhotoResponse(request, listingId, photoId, (listing, photo) => `/api/market/listings/${listing}/photos/${photo}/content`);
}
