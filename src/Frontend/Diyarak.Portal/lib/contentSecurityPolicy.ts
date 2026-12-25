import { mapConfig } from "./map";

/**
 * The host that map tiles come from, as a source in a policy. A subdomain template such as
 * "{s}.tiles.example" becomes a wildcard. Tiles of this site need no source of their own.
 */
function tileSource(): string {
  const [, scheme, host] = /^(https?:\/\/)([^/;,\s]+)/i.exec(mapConfig().tileUrl) ?? [];
  return host ? ` ${scheme}${host.replace(/^[^.]*\{[^.]*\./, "*.")}` : "";
}

/**
 * What a page may load and run (ADR-0122). Only scripts of this site and inline scripts that carry
 * the page's own nonce run, so markup that reaches a page through somebody's text cannot run one.
 */
export function contentSecurityPolicy(nonce: string, development = process.env.NODE_ENV === "development"): string {
  return [
    "default-src 'self'",
    // The development server evaluates code and reloads over a socket.
    `script-src 'self' 'nonce-${nonce}'${development ? " 'unsafe-eval'" : ""}`,
    "script-src-attr 'none'",
    // Components and the map set style attributes.
    "style-src 'self' 'unsafe-inline'",
    // Photos chosen for upload are shown from memory (blob:).
    `img-src 'self' data: blob:${tileSource()}`,
    `connect-src 'self'${development ? " ws:" : ""}`,
    "object-src 'none'",
    "frame-src 'none'",
    "frame-ancestors 'none'",
    "base-uri 'self'",
    "form-action 'self'",
  ].join("; ");
}

/** Unpredictable and used for one page only. */
export function createNonce(): string {
  return btoa(String.fromCharCode(...crypto.getRandomValues(new Uint8Array(16))));
}
