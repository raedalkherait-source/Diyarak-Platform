import type { NextRequest } from "next/server";
import { backToPhotos, postPhotoButton } from "@/lib/photoButtons";

type Context = { params: Promise<{ id: string }> };

export async function POST(request: NextRequest, context: Context): Promise<Response> {
  return postPhotoButton("projects", request, (await context.params).id);
}

export async function GET(_request: NextRequest, context: Context): Promise<Response> {
  return backToPhotos("projects", (await context.params).id);
}
