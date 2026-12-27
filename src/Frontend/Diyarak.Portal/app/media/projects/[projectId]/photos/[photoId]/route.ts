import { publicPhotoResponse } from "@/lib/publicPhoto";

export async function GET(request: Request, context: { params: Promise<{ projectId: string; photoId: string }> }): Promise<Response> {
  const { projectId, photoId } = await context.params;
  return publicPhotoResponse(request, "offplan", projectId, photoId);
}
