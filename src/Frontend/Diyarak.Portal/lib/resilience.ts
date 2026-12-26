/** Raised when the Diyarak API cannot be reached, times out or answers with a server error. */
export class ApiUnavailableError extends Error {
  override name = "ApiUnavailableError";
}

/** Marker returned by {@link orUnavailable} instead of throwing, so pages can render a friendly state. */
export const unavailable = Symbol("api-unavailable");

/** Parses a timeout in milliseconds from configuration, falling back when it is missing or invalid. */
export function timeoutFrom(value: string | undefined, fallbackMs: number): number {
  const parsed = Number(value);
  return Number.isFinite(parsed) && parsed > 0 ? parsed : fallbackMs;
}


/** How long requests wait for an API that cannot be reached. An update replaces it within a few seconds. */
const restartMs = timeoutFrom(process.env.DIYARAK_API_RESTART_MS, 15_000);
const pauseMs = 250;

/** When the API stopped being reachable, or null while it is. */
let unreachableSince: number | null = null;

/**
 * Calls fetch, and calls it again while the API is being replaced (ADR-0152). In a longer outage
 * requests fail at once, as nobody should wait for each page then.
 */
export async function fetchFromApi(url: string, init: RequestInit): Promise<Response> {
  for (;;) {
    try {
      const response = await fetch(url, init);
      unreachableSince = null;
      return response;
    } catch (error) {
      if (init.signal?.aborted || !maySendAgain(error, init)) throw error;
      const now = Date.now();
      unreachableSince ??= now;
      if (now - unreachableSince >= restartMs) throw error;
      await new Promise((resolve) => setTimeout(resolve, pauseMs));
      init.signal?.throwIfAborted();
    }
  }
}

/** Failures to connect: the API has not received anything. */
const neverConnected = new Set(["ECONNREFUSED", "ENOTFOUND", "EAI_AGAIN", "EHOSTUNREACH", "UND_ERR_CONNECT_TIMEOUT"]);

/** Reading twice is harmless. Anything else is sent again only if the API cannot have received it. */
function maySendAgain(error: unknown, init: RequestInit): boolean {
  if (init.body instanceof ReadableStream) return false;
  if ((init.method ?? "GET") === "GET") return true;
  const cause = (error as { cause?: { code?: string } }).cause;
  return neverConnected.has(cause?.code ?? "");
}

/**
 * Calls fetch with a deadline. A network failure or an expired deadline is logged and surfaced as
 * {@link ApiUnavailableError}, so a slow API never leaves a page streaming forever.
 */
export function fetchWithDeadline(url: string, init: RequestInit, timeoutMs: number): Promise<Response> {
  return withDeadline(url, timeoutMs, (signal) => fetchFromApi(url, { ...init, signal }));
}

/** Like {@link fetchWithDeadline}, with the whole body read within the same deadline. */
export function fetchTextWithDeadline(url: string, init: RequestInit, timeoutMs: number): Promise<{ status: number; body: string }> {
  return withDeadline(url, timeoutMs, async (signal) => {
    const response = await fetchFromApi(url, { ...init, signal });
    return { status: response.status, body: await response.text() };
  });
}

async function withDeadline<T>(url: string, timeoutMs: number, work: (signal: AbortSignal) => Promise<T>): Promise<T> {
  try {
    return await work(AbortSignal.timeout(timeoutMs));
  } catch (error) {
    const reason =
      error instanceof DOMException && error.name === "TimeoutError"
        ? `timed out after ${timeoutMs} ms`
        : (error as Error).message;
    const failure = new ApiUnavailableError(`Diyarak API request to ${new URL(url).pathname} failed: ${reason}`);
    console.error(failure.message);
    throw failure;
  }
}

/** Resolves to {@link unavailable} when the API is down; any other error still propagates. */
export async function orUnavailable<T>(promise: Promise<T>): Promise<T | typeof unavailable> {
  try {
    return await promise;
  } catch (error) {
    if (error instanceof ApiUnavailableError) return unavailable;
    throw error;
  }
}

/** For secondary page data (ratings, related items): resolves to null when the API is down. */
export async function orNull<T>(promise: Promise<T | null>): Promise<T | null> {
  const result = await orUnavailable(promise);
  return result === unavailable ? null : result;
}
