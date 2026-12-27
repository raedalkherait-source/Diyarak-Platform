import type { NextRequest } from "next/server";
import { backToPhotos, postPhotoButton } from "@/lib/photoButtons";

type Context = { params: Promise<{ id: string }> };

export async function POST(request: NextRequest, context: Context): Promise<Response> {
  return postPhotoButton("listings", request, (await context.params).id);
}

export async function GET(_request: NextRequest, context: Context): Promise<Response> {
  return backToPhotos("listings", (await context.params).id);
}
