const { readFileSync } = require("node:fs");
const { createHmac, hkdfSync, randomInt } = require("node:crypto");
const axe = readFileSync(require.resolve("axe-core/axe.min.js"), "utf8");
const { test: base, expect } = require("playwright/test");

/**
 * React says this when the page differs from what the server sent, and draws that part again. About once in
 * a thousand loads it says so without a difference, when it starts before the page has arrived. The page
 * tests look for real differences, by opening the page again.
 */
const mismatch = /React error #418/;

/** Then the rest of the page arrives for a place that React has drawn already, and React's own script $RS misses it. */
const lateRest = (error) => /reading 'parentNode'/.test(String(error)) && /\$RS\b/.test(error.stack ?? "");

/** WebKit says this of every request, and React there of every stylesheet, that ends because its page was left. */
const leftBehind = /^(Fetch API cannot load .* due to access control checks\.|Unhandled Promise Rejection: \[object Event\])$/;

/** Fails a test when the page reports an error of its own, and keeps the map from calling its server. */
const test = base.extend({
  page: async ({ page }, use) => {
    const errors = [];
    page.on("pageerror", (error) => mismatch.test(String(error)) || lateRest(error) || leftBehind.test(String(error)) || errors.push(`${page.url()}: ${error}`));
    await page.route("**/*.tile.openstreetmap.org/**", (route) => route.abort());
    await page.route("**/tile.openstreetmap.org/**", (route) => route.abort());
    await use(page);
    expect(errors, "errors of the page").toEqual([]);
  },
});

const newPhone = () => `+96395${randomInt(1_000_000, 9_999_999)}`;

/** The address that somebody with this number signs in with, so that the last digits of the number are in both. */
const emailOf = (phone) => (phone.includes("@") ? phone : `user${phone.slice(1)}@example.test`);

/** The number of whoever signed in to a browser last. */
const numbers = new WeakMap();

/** Until React has taken over the form; before that a press would post it as a plain form. */
const ready = (form) => expect.poll(() => form.evaluate((element) => Object.keys(element).some((key) => key.startsWith("__reactProps")))).toBe(true);

const codesFor = (email) =>
  [...readFileSync(process.env.API_LOG, "utf8").matchAll(new RegExp(`verification code for ${email.replaceAll(".", "\\.")} is (\\d{6})`, "g"))].map((match) => match[1]);

/** The address that stops messages to whoever this session belongs to, as AlertStopTokens writes it (ADR-0291, ADR-0326). */
function stopLink(session, about = "alerts") {
  const user = Buffer.from(JSON.parse(Buffer.from(session.split(".")[1], "base64url")).sub.replaceAll("-", ""), "hex");
  const [purpose, page] = about === "reviews" ? ["stop-review-emails", "/alerts/stop/reviews"] : ["stop-saved-search-alerts", "/alerts/stop"];
  const key = hkdfSync("sha256", Buffer.from(process.env.BROWSER_TEST_SIGNING_KEY, "base64"), "", `diyarak/${purpose}/1`, 32);
  return `${page}?t=${Buffer.concat([user, createHmac("sha256", Buffer.from(key)).update(user).digest()]).toString("base64url")}`;
}

/** A picture that no other test and no earlier run shows, and a smaller copy of it. */
async function drawWork(page) {
  // The 64 broad waves that fingerprints are made of (ADR-0313), half of them clearly strong. In noise many are close to
  // the middle, and two sizes of it then differ.
  const signs = Array.from({ length: 64 }, (_, index) => ({ sign: index < 32 ? 1 : -1, order: Math.random() }))
    .sort((a, b) => a.order - b.order).map(({ sign }) => sign);
  const drawn = await page.evaluate((waves) => [960, 480].map((width) => {
    const canvas = Object.assign(document.createElement("canvas"), { width, height: width });
    const context = canvas.getContext("2d");
    const picture = context.createImageData(width, width);
    const heights = Array.from({ length: width }, (_, at) =>
      Array.from({ length: 8 }, (_, wave) => Math.cos(((2 * at + 1) * (wave + 1) * Math.PI) / (2 * width))));
    for (let y = 0; y < width; y++) {
      const row = Array.from({ length: 8 }, (_, across) =>
        heights[y].reduce((sum, height, down) => sum + height * waves[down * 8 + across], 0));
      for (let x = 0; x < width; x++) {
        const shade = 128 + 18 * row.reduce((sum, height, across) => sum + height * heights[x][across], 0);
        picture.data.set([shade, shade, shade, 255], (y * width + x) * 4);
      }
    }
    context.putImageData(picture, 0, 0);
    return canvas.toDataURL("image/jpeg", 0.9).split(",")[1];
  }), signs);
  return drawn.map((text) => Buffer.from(text, "base64"));
}

/** The newest code for an address, once it has got more than `earlier` ones. */
async function codeFor(email, earlier = 0) {
  await expect.poll(() => codesFor(email).length).toBeGreaterThan(earlier);
  return codesFor(email).pop();
}

/** Fills in the sign-in page that is open. */
async function enter(page, phone = newPhone()) {
  const email = emailOf(phone);
  numbers.set(page.context(), phone);
  await ready(page.locator("main form"));
  await page.fill("[name=email]", email);
  const earlier = codesFor(email).length;
  await page.getByRole("button", { name: "إرسال الرمز" }).click();
  await page.fill("[name=code]", await codeFor(email, earlier));
  await page.getByRole("button", { name: "دخول", exact: true }).click();
}

/** Signs in, and returns the number that this person writes in their listings. */
async function signIn(page, phone = newPhone(), next = "/my") {
  await page.goto(`/login?next=${next}`);
  await enter(page, phone);
  await page.waitForURL((url) => url.pathname === next);
  return phone;
}

const newListing = (page) => page.locator("form.listing-form");

async function openNewListing(page) {
  await page.goto("/my/new");
  await ready(newListing(page));
}

async function fillListing(page, headline, price = "45000") {
  await page.selectOption("[name=transactionIntent]", "Sell");
  await page.fill("[name=headline]", headline);
  await page.selectOption("[name=governorate]", "Aleppo");
  await page.fill("[name=city]", "حلب");
  await page.selectOption("[name=category]", "Apartment");
  await page.fill("[name=priceAmount]", price);
  await page.fill("[name=contactPhone]", numbers.get(page.context()));
}

const save = (page) => page.getByRole("button", { name: "حفظ كمسودة والمتابعة لإضافة الصور" }).click();

/** Rules that axe leaves open for a person to judge, and that were a fault each time here. */
const judged = ["aria-prohibited-attr", "aria-valid-attr-value", "aria-required-children"];

/** What is on the page can be read out and told apart, as far as a tool can see (ADR-0264). */
async function accessible(page, name = new URL(page.url()).pathname) {
  // Until the content has taken the place of the grey lines.
  await expect(page.locator("h1").first()).toBeVisible();
  // React takes the title away for a moment when an action renews the page.
  await expect(page).toHaveTitle(/./);
  await page.evaluate(axe);
  const faults = await page.evaluate(async (judged) => {
    // The link that skips the menu stands before every part of the page on purpose.
    const { violations, incomplete } = await window.axe.run({ exclude: [".skip-link"] }, { resultTypes: ["violations", "incomplete"] });
    return [...violations, ...incomplete.filter((rule) => judged.includes(rule.id))].flatMap((rule) =>
      rule.nodes.map((node) => `${rule.help}: ${node.html.slice(0, 200)}`));
  }, judged);
  expect.soft([...new Set(faults)], `accessibility of ${name}`).toEqual([]);
}

/** The server does the work, and its answer never arrives. */
async function loseAnswers(page, url) {
  const lose = async (route) => {
    if (route.request().method() !== "POST") return route.fallback();
    await route.fetch({ maxRedirects: 0 });
    return route.abort();
  };
  await page.route(url, lose);
  return () => page.unroute(url, lose);
}

module.exports = { test, mismatch, expect, newPhone, emailOf, codeFor, enter, signIn, ready, newListing, openNewListing, fillListing, save, loseAnswers, accessible, stopLink, drawWork };
