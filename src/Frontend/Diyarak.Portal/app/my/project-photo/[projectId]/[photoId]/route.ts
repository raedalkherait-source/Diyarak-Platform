import { privatePhotoResponse } from "@/lib/privatePhoto";

/** A photo of the agency's own project, in any status, or a small preview of it with `?w=` (ADR-0209). The API checks who asks. */
export async function GET(request: Request, context: { params: Promise<{ projectId: string; photoId: string }> }) {
  const { projectId, photoId } = await context.params;
  return privatePhotoResponse(request, projectId, photoId, (project, photo) => `/api/market/offplan/${project}/photos/${photo}/content`);
}
