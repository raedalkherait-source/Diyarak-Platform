import { publicPhotoResponse } from "@/lib/publicPhoto";

export async function GET(request: Request, context: { params: Promise<{ listingId: string; photoId: string }> }): Promise<Response> {
  const { listingId, photoId } = await context.params;
  return publicPhotoResponse(request, "listings", listingId, photoId);
}
