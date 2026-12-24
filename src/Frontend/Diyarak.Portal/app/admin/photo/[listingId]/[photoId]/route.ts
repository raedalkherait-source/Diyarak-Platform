import { privatePhotoResponse } from "@/lib/privatePhoto";

/**
 * Streams a photo of a listing in any status to a moderator reviewing it (ADR-0091), or a small
 * preview of it with `?w=` (ADR-0103). The API checks the moderator role with the session token;
 * anyone else gets 404 here.
 */
export async function GET(request: Request, context: { params: Promise<{ listingId: string; photoId: string }> }) {
  const { listingId, photoId } = await context.params;
  return privatePhotoResponse(request, listingId, photoId, (listing, photo) => `/api/moderation/listings/${listing}/photos/${photo}/content`);
}
