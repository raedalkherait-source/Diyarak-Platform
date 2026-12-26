/** @type {import('next').NextConfig} */
const nextConfig = {
  poweredByHeader: false,
  // Container builds set NEXT_OUTPUT=standalone for a minimal runtime image; local development
  // keeps the default output so "next start" works.
  output: process.env.NEXT_OUTPUT === "standalone" ? "standalone" : undefined,
  reactStrictMode: true,
  images: {
    // next/image asks the listing photo route for each width, and the route resizes (ADR-0112).
    // This turns off Next's own optimizer, which kept serving resized photos of ended listings.
    // The route answers only these widths: keep them equal to lib/photoPreview.ts.
    loader: "custom",
    loaderFile: "./lib/photoLoader.ts",
    deviceSizes: [360, 480, 640, 828, 1080, 1280, 1600],
    imageSizes: [96, 160, 256],
  },
  // No AGENTS.md written into the project by the development server.
  agentRules: false,
  experimental: {
    agentUpgrade: false,
    // Photo uploads post one file per request to a route handler (API limit: 10 MB, ADR-0100).
    // Requests pass through proxy.ts, which keeps only the first 10 MiB of a body unless
    // told otherwise, and a 10 MiB photo is a little more than that as a form post.
    proxyClientMaxBodySize: "11mb",
    // The bulk CSV import is still a server action.
    serverActions: { bodySizeLimit: "11mb" },
  },
  // No rewrites(): they are fixed when the image is built, and the container build has no
  // DIYARAK_API_URL. Listing photos go through app/media/listings/.../route.ts instead (ADR-0087).
  async headers() {
    return [
      {
        source: "/:path*",
        headers: [
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "X-Frame-Options", value: "DENY" },
          { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
          { key: "Permissions-Policy", value: "camera=(), microphone=(), geolocation=(), payment=(), usb=(), bluetooth=(), magnetometer=(), gyroscope=(), accelerometer=()" },
          { key: "X-DNS-Prefetch-Control", value: "on" },
          { key: "Strict-Transport-Security", value: "max-age=63072000; includeSubDomains; preload" },
          { key: "Cross-Origin-Opener-Policy", value: "same-origin" },
          { key: "X-Permitted-Cross-Domain-Policies", value: "none" },
          // For what proxy.ts skips. Pages get the full policy there (ADR-0122).
          { key: "Content-Security-Policy", value: "frame-ancestors 'none'; base-uri 'self'; form-action 'self'" },
          { key: "Cross-Origin-Embedder-Policy", value: "credentialless" },
        ],
      },
    ];
  },
};

export default nextConfig;
