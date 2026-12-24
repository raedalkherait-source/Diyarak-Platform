/** Public origin of the portal, used for canonical URLs, the sitemap and structured data. */
export function siteUrl(): string {
  return (process.env.PORTAL_PUBLIC_URL ?? "http://localhost:3000").replace(/\/$/, "");
}

/**
 * Whether an Origin header is this site. Behind the reverse proxy, Next.js sees its own address
 * (http://localhost:3000) as the request's origin, so the public address counts too (ADR-0102).
 */
export function isSiteOrigin(request: { nextUrl: URL }, origin: string): boolean {
  return origin === request.nextUrl.origin || origin === new URL(siteUrl()).origin;
}

/** Escapes JSON for safe embedding inside a <script> element. */
export function jsonForScript(value: unknown): string {
  return JSON.stringify(value)
    .replace(/</g, "\\u003c")
    .replace(/>/g, "\\u003e")
    .replace(/&/g, "\\u0026")
    .replace(/[\u2028\u2029]/g, (character) => (character === "\u2028" ? "\\u2028" : "\\u2029"));
}

/** The support team's WhatsApp number in E.164, and as shown on the page. */
export const supportWhatsAppNumber = "+4915771194435";
export const supportWhatsAppDisplay = "+49 1577 1194435";

/** A wa.me link to the support team with an Arabic greeting already typed. */
export function supportWhatsAppHref(): string {
  const text = encodeURIComponent("مرحباً فريق ديارك،");
  return `https://wa.me/${supportWhatsAppNumber.slice(1)}?text=${text}`;
}
