import { siteUrl } from "@/lib/site";

const BODY = `Contact: ${siteUrl("/contact")}
Expires: 2027-12-31T23:59:59.000Z
Preferred-Languages: ar, en
Canonical: ${siteUrl("/.well-known/security.txt")}
`;

export function GET() {
  return new Response(BODY, {
    headers: { "Content-Type": "text/plain; charset=utf-8", "Cache-Control": "public, max-age=86400" },
  });
}
