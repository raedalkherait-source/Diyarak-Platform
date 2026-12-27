import type { NextRequest } from "next/server";
import { revealNumber } from "@/lib/revealNumber";

/** The number of the agency behind an off-plan project (ADR-0190). */
export const GET = async (request: NextRequest, context: { params: Promise<{ id: string }> }) =>
  revealNumber(request, "offplan", (await context.params).id);
