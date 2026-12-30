"use server";

import { errorMessage } from "@/lib/errors";
import { publicPost } from "@/lib/managementApi";

export interface StopState {
  stopped?: boolean;
  error?: string;
}

/** Stops all alerts for saved searches with the link of one of them (ADR-0291). */
export async function stopAlerts(token: string, _state: StopState, _form: FormData): Promise<StopState> {
  const result = await publicPost("/api/market/public/saved-search-alerts/stop", { token });
  return result.ok ? { stopped: true } : { error: errorMessage(result.code, result.status) };
}
