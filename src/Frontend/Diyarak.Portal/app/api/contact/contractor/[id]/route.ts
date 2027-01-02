import type { NextRequest } from "next/server";
import { revealNumber } from "@/lib/revealNumber";

/** The number of a contractor in the directory (ADR-0329). */
export const GET = async (request: NextRequest, context: { params: Promise<{ id: string }> }) =>
  revealNumber(request, "contractors", (await context.params).id);
