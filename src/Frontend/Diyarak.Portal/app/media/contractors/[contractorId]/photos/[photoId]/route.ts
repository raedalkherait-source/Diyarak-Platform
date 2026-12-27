import { publicPhotoResponse } from "@/lib/publicPhoto";

export async function GET(request: Request, context: { params: Promise<{ contractorId: string; photoId: string }> }): Promise<Response> {
  const { contractorId, photoId } = await context.params;
  return publicPhotoResponse(request, "contractors", contractorId, photoId);
}
