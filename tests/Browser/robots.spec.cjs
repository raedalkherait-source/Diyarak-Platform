const { test, expect, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

test("search engines can read the site map, and every page in it names itself", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "في خريطة الموقع");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  const text = await (await page.request.get("/sitemap.xml")).text();
  // Read as strictly as a search engine does (ADR-0217).
  const urls = await page.evaluate((xml) => {
    const map = new DOMParser().parseFromString(xml, "application/xml");
    return map.querySelector("parsererror") ? "unreadable" : [...map.querySelectorAll("loc")].map((loc) => loc.textContent);
  }, text);
  expect(Array.isArray(urls)).toBe(true);
  const lists = urls.map((url) => new URL(url)).filter((url) => url.search).map((url) => url.pathname + url.search);
  const flat = lists.find((path) => /^\/search\?transactionIntent=\w+&propertyCategory=\w+&governorate=\w+$/.test(path));
  expect(flat).toBeTruthy();
  // Contractors and projects come and go in other tests; landingPages.test.ts looks at their pages.
  const chosen = [flat, ...["/search", "/prices"].flatMap((start) => lists.filter((path) => path.startsWith(`${start}?`)).slice(0, 1))];
  for (const path of chosen) {
    await page.goto(path);
    const canonical = new URL(await page.locator("link[rel=canonical]").getAttribute("href"));
    expect(canonical.pathname + canonical.search).toBe(path);
    await expect(page.locator("meta[name=robots]")).toHaveCount(0);
  }
});
