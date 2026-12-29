const { readFileSync } = require("node:fs");
const { randomInt } = require("node:crypto");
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

/** Until React has taken over the form; before that a press would post it as a plain form. */
const ready = (form) => expect.poll(() => form.evaluate((element) => Object.keys(element).some((key) => key.startsWith("__reactProps")))).toBe(true);

const codesFor = (phone) =>
  [...readFileSync(process.env.API_LOG, "utf8").matchAll(new RegExp(`verification code for ${phone.replace("+", "\\+")} is (\\d{6})`, "g"))].map((match) => match[1]);

/** The newest code for a number, once it has got more than `earlier` ones. */
async function codeFor(phone, earlier = 0) {
  await expect.poll(() => codesFor(phone).length).toBeGreaterThan(earlier);
  return codesFor(phone).pop();
}

/** Fills in the sign-in page that is open. */
async function enter(page, phone = newPhone()) {
  await ready(page.locator("main form"));
  await page.fill("[name=phone]", phone);
  const earlier = codesFor(phone).length;
  await page.getByRole("button", { name: "إرسال الرمز" }).click();
  await page.fill("[name=code]", await codeFor(phone, earlier));
  await page.getByRole("button", { name: "دخول", exact: true }).click();
}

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

module.exports = { test, mismatch, expect, newPhone, codeFor, enter, signIn, ready, newListing, openNewListing, fillListing, save, loseAnswers, accessible };
