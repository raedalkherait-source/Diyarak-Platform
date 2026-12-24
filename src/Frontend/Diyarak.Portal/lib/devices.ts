/** A signed-in session of the current user, as GET /api/auth/sessions returns it (ADR-0098). */
export type SessionBrowser = "other" | "chrome" | "safari" | "firefox" | "edge" | "opera" | "samsungInternet";
export type SessionPlatform = "other" | "android" | "ios" | "windows" | "macOS" | "linux" | "chromeOS";

export interface MySession {
  id: string;
  signedInAt: string;
  lastUsedAt: string;
  expiresAt: string;
  /** Null for sessions signed in before devices were recorded. */
  browser: SessionBrowser | null;
  platform: SessionPlatform | null;
  isCurrent: boolean;
}

export interface MySessionList {
  items: MySession[];
}

const browsers: Record<SessionBrowser, string> = {
  other: "متصفح",
  chrome: "Chrome",
  safari: "Safari",
  firefox: "Firefox",
  edge: "Edge",
  opera: "Opera",
  samsungInternet: "Samsung Internet",
};

const platforms: Record<SessionPlatform, string> = {
  other: "جهاز آخر",
  android: "Android",
  ios: "iPhone أو iPad",
  windows: "Windows",
  macOS: "Mac",
  linux: "Linux",
  chromeOS: "ChromeOS",
};

/** e.g. «Chrome على Android»; sessions without a known browser and system read «جهاز غير معروف». */
export function deviceLabel(session: Pick<MySession, "browser" | "platform">): string {
  const browser = session.browser ? browsers[session.browser] : undefined;
  const platform = session.platform ? platforms[session.platform] : undefined;
  if (!browser || !platform || (session.browser === "other" && session.platform === "other")) return "جهاز غير معروف";
  return `${browser} على ${platform}`;
}

/** The current device first, then the others as the API orders them (most recently used first). */
export function currentFirst(sessions: MySession[]): MySession[] {
  return [...sessions].sort((a, b) => Number(b.isCurrent) - Number(a.isCurrent));
}

/** Session ids are GUIDs; anything else never reaches the API. */
export function isSessionId(value: string): boolean {
  return /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value);
}
