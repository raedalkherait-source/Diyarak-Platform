const { mkdirSync } = require("node:fs");
const { join } = require("node:path");
const { randomBytes, randomInt } = require("node:crypto");
const { defineConfig, devices } = require("playwright/test");

// The processes that run the tests read this file again, and inherit these from the first one.
process.env.MODERATOR_EMAIL ??= `moderator94${randomInt(1_000_000, 9_999_999)}@example.test`;
// One for each test that signs a moderator in: an address gets only a few codes.
process.env.SECOND_MODERATOR_EMAIL ??= `moderator93${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.THIRD_MODERATOR_EMAIL ??= `moderator92${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.FOURTH_MODERATOR_EMAIL ??= `moderator91${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.FIFTH_MODERATOR_EMAIL ??= `moderator98${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.SIXTH_MODERATOR_EMAIL ??= `moderator95${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.SEVENTH_MODERATOR_EMAIL ??= `moderator99${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.EIGHTH_MODERATOR_EMAIL ??= `moderator97${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.NINTH_MODERATOR_EMAIL ??= `moderator96${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.ELEVENTH_MODERATOR_EMAIL ??= `moderator91${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.TWELFTH_MODERATOR_EMAIL ??= `moderator92${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.THIRTEENTH_MODERATOR_EMAIL ??= `moderator93${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.FOURTEENTH_MODERATOR_EMAIL ??= `moderator94${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.FIFTEENTH_MODERATOR_EMAIL ??= `moderator89${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.TENTH_MODERATOR_EMAIL ??= `moderator90${randomInt(1_000_000, 9_999_999)}@example.test`;
process.env.API_LOG ??= join(__dirname, "test-results", "api.log");

const root = join(__dirname, "../..");
// chromium, or webkit for what an iPhone does: every browser there is Safari inside (ADR-0172).
const browserName = process.env.BROWSER ?? "chromium";
const portal = "https://localhost:3201";
const api = "http://127.0.0.1:5199";
if (!process.env.ConnectionStrings__Postgres) throw new Error("Set ConnectionStrings__Postgres to a database with the migrations.");
mkdirSync(join(__dirname, "test-results"), { recursive: true });

// The tests write links as the API does, so they need its key. They run in other processes, which get it from here.
process.env.BROWSER_TEST_SIGNING_KEY ??= randomBytes(48).toString("base64");

module.exports = defineConfig({
  testDir: __dirname,
  // The second run has the setting that is recommended for the launch (ADR-0259).
  testMatch: process.env.REVIEW ? "*.review.cjs" : "*.spec.cjs",
  // Its own folder: Playwright empties this one, and the log of the API is beside it.
  outputDir: join(__dirname, "test-results", "failures"),
  fullyParallel: true,
  workers: 3,
  // WebKit takes about twice as long, and longer still on a busy machine.
  timeout: browserName === "webkit" ? 80_000 : 40_000,
  expect: { timeout: 10_000 },
  forbidOnly: !!process.env.CI,
  reporter: "list",
  use: {
    ...(browserName === "webkit" ? devices["iPhone 13"] : {}),
    browserName,
    baseURL: portal,
    ignoreHTTPSErrors: true,
    locale: "ar",
    viewport: { width: 390, height: 844 },
    // The service worker would answer in the place of the network that the tests cut.
    serviceWorkers: "block",
    screenshot: "only-on-failure",
    actionTimeout: 10_000,
  },
  webServer: [
    {
      command: `exec dotnet src/Hosts/Diyarak.Api/bin/Release/net10.0/Diyarak.Api.dll > "${process.env.API_LOG}" 2>&1`,
      cwd: root,
      url: `${api}/health/ready`,
      env: {
        ASPNETCORE_ENVIRONMENT: "Development",
        ASPNETCORE_URLS: api,
        Authentication__Email__Enabled: "true",
        Authentication__Email__Issuer: api,
        Authentication__Email__Audience: "diyarak-api",
        Authentication__Email__SigningKey: process.env.BROWSER_TEST_SIGNING_KEY,
        Authentication__Email__OtpSender: "DevelopmentLog",
        Moderation__ModeratorEmails__0: process.env.MODERATOR_EMAIL,
        Moderation__ModeratorEmails__1: process.env.SECOND_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__2: process.env.THIRD_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__3: process.env.FOURTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__4: process.env.FIFTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__5: process.env.SIXTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__6: process.env.SEVENTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__7: process.env.EIGHTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__8: process.env.NINTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__9: process.env.TENTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__10: process.env.ELEVENTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__11: process.env.TWELFTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__12: process.env.THIRTEENTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__13: process.env.FOURTEENTH_MODERATOR_EMAIL,
        Moderation__ModeratorEmails__14: process.env.FIFTEENTH_MODERATOR_EMAIL,
        Payments__Products__FeaturedListing7Days__Amount: "50000",
        Payments__Products__FeaturedListing7Days__Currency: "SYP",
        Payments__Methods__SyriatelCash: "أرسل المبلغ ثم أدخل رقم العملية.",
        SavedSearchAlerts__Enabled: "true",
        SavedSearchAlerts__PortalUrl: portal,
        Moderation__ReviewBeforePublication: process.env.REVIEW ?? "Off",
        Media__FileSystem__RootPath: join(__dirname, "test-results", "media"),
        // All tests come from one address.
        RateLimiting__PermitLimit: "100000",
        RateLimiting__Otp__PermitLimit: "1000",
        RateLimiting__OtpVerify__PermitLimit: "1000",
      },
    },
    {
      command: "exec node server.js",
      cwd: join(root, "src/Frontend/Diyarak.Portal/.next/standalone"),
      url: "http://localhost:3200/api/health",
      env: { PORT: "3200", HOSTNAME: "0.0.0.0", DIYARAK_API_URL: api, PORTAL_PUBLIC_URL: portal },
    },
    { command: "exec node https.cjs 3201 3200", url: `${portal}/api/health`, ignoreHTTPSErrors: true },
  ],
});
