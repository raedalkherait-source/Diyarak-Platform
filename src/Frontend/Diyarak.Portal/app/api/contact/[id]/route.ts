import type { NextRequest } from "next/server";
import { revealNumber } from "@/lib/revealNumber";

export const GET = async (request: NextRequest, context: { params: Promise<{ id: string }> }) =>
  revealNumber(request, "listings", (await context.params).id);
