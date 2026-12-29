const { test: base, expect, signIn, ready, openNewListing, fillListing, save } = require("./helpers.cjs");
const { open, own } = require("./paths.cjs");

// Whoever sees badly sets larger letters in the browser. Only Chrome can be started with them (ADR-0265).
const test = base.extend({
  launchOptions: [
    async ({ launchOptions, browserName }, use) =>
      use(browserName === "chromium" ? { ...launchOptions, args: [...(launchOptions.args ?? []), "--blink-settings=defaultFontSize=32"] } : launchOptions),
    { scope: "worker" },
  ],
});
test.skip(({ browserName }) => browserName !== "chromium");
test.use({ viewport: { width: 360, height: 740 }, hasTouch: true });

/** Nothing is wider than the phone, and what is typed is as large as what is read. */
async function fits(page, path) {
  await page.goto(path);
  await expect(page.locator("h1").first(), path).toBeVisible();
  await page.evaluate(() => document.querySelectorAll("details").forEach((details) => (details.open = true)));
  expect.soft(await page.evaluate(() => getComputedStyle(document.documentElement).fontSize)).toBe("32px");
  expect.soft(await page.evaluate(() => document.documentElement.scrollWidth), `width of ${path}`).toBeLessThanOrEqual(360);
  const small = await page.locator("main").locator("input:not([type=hidden], [type=checkbox], [type=radio], [type=file], [type=range]), select, textarea")
    .evaluateAll((fields) => fields.filter((field) => parseFloat(getComputedStyle(field).fontSize) < 28).map((field) => field.name));
  expect.soft(small, `small fields of ${path}`).toEqual([]);
}

test("the pages fit a phone with letters twice as large", async ({ page }) => {
  test.setTimeout(60_000);
  for (const path of open) await fits(page, path);
  await signIn(page);
  for (const path of own) await fits(page, path);
});

test("a listing and a contractor fit a phone with letters twice as large", async ({ page }) => {
  test.setTimeout(60_000);
  const phone = await signIn(page);
  await openNewListing(page);
  await fillListing(page, "شقة بخط كبير", "1250000");
  await save(page);
  await page.waitForURL((url) => /^\/my\/listings\/[0-9a-f-]{36}$/.test(url.pathname));
  const manage = new URL(page.url()).pathname;
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  await fits(page, manage);
  await fits(page, manage.replace("/my", ""));
  // The bar with the number would cover much of the page, and is at its end instead.
  await page.evaluate(() => window.scrollTo(0, 0));
  await expect(page.locator(".dock")).not.toBeInViewport();

  await page.goto("/my/contractor");
  const form = page.locator("form", { has: page.locator("[name=specialty]") });
  await ready(form);
  await form.locator("[name=name]").fill(`كهربائي ${phone.slice(-7)}`);
  await form.locator("[name=specialty]").selectOption("Electrical");
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=phone]").fill(phone);
  await form.locator("button[type=submit]").click();
  const publish = page.locator("form", { hasText: "انشر ملفك" });
  await ready(publish);
  await publish.getByRole("button").click();
  const address = await page.getByRole("link", { name: "عرض صفحتك العامة" }).getAttribute("href");
  await fits(page, address);
});
