/**
 * Pages that failed in the browser of a visitor (ADR-0168). Nobody would tell us otherwise. Kept in memory
 * for a day, and each kind is logged once. Nothing about the visitor is kept, and moderators never see
 * words that the browser sent, since anybody can send some.
 */
export interface PageError {
  page: string;
  browser: string;
  count: number;
  lastAt: number;
}

interface Kept {
  byKind: Map<string, PageError>;
  minute: number;
  inMinute: number;
}

const keptForMs = 24 * 60 * 60 * 1000;
const maximumKinds = 100;
const maximumPerMinute = 60;

// On globalThis, as in lib/publicCache.ts: the route that receives them and the page that shows them are bundled apart.
const holder = globalThis as typeof globalThis & { [key: symbol]: Kept | undefined };
const kept = (holder[Symbol.for("diyarak.pageErrors")] ??= { byKind: new Map(), minute: 0, inMinute: 0 });

const segments = new Set(
  "admin agencies agency alerts compare contact contractor contractors estimator faq favorites import listings log login messages moderators mortgage my new prices privacy projects publishers reports reviews safety search searches settings sign stop terms tools transfers".split(" "),
);

/** "/listings/[id]" for the address of a listing, and null when we have no such page. */
export function pageKind(path: unknown): string | null {
  if (typeof path !== "string" || !path.startsWith("/") || path.length > 200) return null;
  const parts = path.split("/").filter(Boolean).map((part) => (/^[0-9a-f-]{32,36}$/i.test(part) ? "[id]" : part));
  if (parts.length > 4 || !parts.every((part) => part === "[id]" || segments.has(part))) return null;
  return `/${parts.join("/")}`;
}

/** "Chrome 80" or "Safari 12". The whole name of the browser would say more about the visitor than we need. */
export function browserName(userAgent: string | null): string {
  const agent = userAgent ?? "";
  for (const [name, pattern] of [
    ["Samsung Internet", /SamsungBrowser\/(\d+)/],
    ["Edge", /Edg(?:e|A|iOS)?\/(\d+)/],
    ["Opera", /OPR\/(\d+)/],
    ["Firefox", /(?:Firefox|FxiOS)\/(\d+)/],
    // Every browser of an iPhone is Safari inside, and its version is that of the phone.
    ["iPhone", /iPhone OS (\d+)/],
    ["Chrome", /Chrome\/(\d+)/],
    ["Safari", /Version\/(\d+).*Safari/],
  ] as const) {
    const version = pattern.exec(agent)?.[1];
    if (version) return `${name} ${version.slice(0, 4)}`;
  }
  return "متصفح غير معروف";
}

/** The message for the log: one short line, without what may be an address or the number of somebody. */
export function plainMessage(message: unknown): string {
  if (typeof message !== "string") return "";
  return message
    .replace(/https?:\/\/\S+/g, "(address)")
    .replace(/\d{5,}/g, "(number)")
    .replace(/[^\x21-\x7e]+/g, " ")
    .trim()
    .slice(0, 200);
}

/** Counts an error, and says whether it is the first of its kind. False also when there are too many. */
export function recordPageError(page: string, browser: string, now = Date.now()): boolean {
  const minute = Math.floor(now / 60_000);
  if (kept.minute !== minute) {
    kept.minute = minute;
    kept.inMinute = 0;
  }
  if (++kept.inMinute > maximumPerMinute) return false;

  dropOld(now);
  const kind = `${page} ${browser}`;
  const known = kept.byKind.get(kind);
  if (known) {
    known.count++;
    known.lastAt = now;
    return false;
  }
  if (kept.byKind.size >= maximumKinds) return false;
  kept.byKind.set(kind, { page, browser, count: 1, lastAt: now });
  return true;
}

/** The errors of the last day, the most frequent first. */
export function recentPageErrors(now = Date.now()): PageError[] {
  dropOld(now);
  return [...kept.byKind.values()].sort((a, b) => b.count - a.count || b.lastAt - a.lastAt);
}

function dropOld(now: number): void {
  for (const [kind, error] of kept.byKind) if (now - error.lastAt > keptForMs) kept.byKind.delete(kind);
}

/** "مرة واحدة", "مرتين", "3 مرات", "11 مرة". */
export function timesText(count: number): string {
  if (count === 1) return "مرة واحدة";
  if (count === 2) return "مرتين";
  const lastTwo = count % 100;
  return `${count} ${lastTwo >= 3 && lastTwo <= 10 ? "مرات" : "مرة"}`;
}

/**
 * Runs in the page before its files arrive, so that it also tells when these fail in an old browser. Sends one
 * report for each opened page. React reports its own differences (#418 to #425) as errors, and goes on well.
 */
export const reportPageErrors =
  `window.diyarakPageError=function(m){window.diyarakPageError=function(){};try{navigator.sendBeacon("/api/page-error",JSON.stringify({page:location.pathname,message:String(m).slice(0,300)}))}catch(e){}};` +
  `addEventListener("error",function(e){if(e.message&&(e.filename||"").indexOf(location.origin+"/_next/")===0&&!/React error #4(18|2[0-5])/.test(e.message))window.diyarakPageError(e.message)})`;

declare global {
  interface Window {
    diyarakPageError?: (message: string) => void;
  }
}

/** What Safari, Chrome and Firefox say, in this order, when an answer did not arrive or broke off. */
const connectionLost = /^(Load failed|The network connection was lost|Failed to fetch|network error|NetworkError when attempting|Error in input stream)/i;

/** The page ended because something of it did not arrive, and not because of a fault. */
export const isConnectionLost = (error: Error): boolean =>
  error.name === "ChunkLoadError" || (error.name === "TypeError" && connectionLost.test(error.message));

/**
 * Tells about an error that ended the page. Not about files that did not arrive, which is the connection
 * (ADR-0144), and not about errors of the server, which has logged them.
 */
export function reportFailedPage(error: Error & { digest?: string }): void {
  if (!isConnectionLost(error) && !error.digest) window.diyarakPageError?.(`${error.name}: ${error.message}`);
}
