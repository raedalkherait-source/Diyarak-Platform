const { test, expect, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

// A laptop. All other tests have the width of a phone.
test.use({ viewport: { width: 1280, height: 720 } });

async function box(locator) {
  // The content arrives hidden, and has no width until it is shown.
  await expect(locator).toBeVisible();
  return locator.evaluate((element) => {
    const { left, right, top, bottom, width } = element.getBoundingClientRect();
    return { left, right, top, bottom, width };
  });
}

test("on a wide screen the results stand beside the filters, and the contact beside the photos", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "شقة على شاشة عريضة");
  await save(page);
  await page.waitForURL((url) => /^\/my\/listings\/[0-9a-f-]{36}$/.test(url.pathname));
  const id = new URL(page.url()).pathname.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto("/search");
  const apply = page.getByRole("button", { name: "تطبيق" });
  await expect(apply).toBeInViewport({ ratio: 1 });
  await expect(page.getByRole("link", { name: "مسح الفلاتر" })).toBeInViewport({ ratio: 1 });
  const filters = await box(page.locator(".filters"));
  const results = await box(page.locator(".results-header"));
  expect(filters.width).toBeLessThan(300);
  expect(results.width).toBeGreaterThan(700);
  expect(results.right).toBeLessThan(filters.left);
  expect(Math.abs(results.top - filters.top)).toBeLessThan(40);
  await expect(page.locator(".card").first()).toBeInViewport();
  // The last field can be reached, and is not hidden by the buttons.
  // The page's script opens the filters. A field focused before that may stay out of view.
  await expect(page.locator(".filters-disclosure")).toHaveAttribute("open");
  await expect(async () => {
    await page.locator("[name=sort]").blur();
    await page.locator("[name=sort]").focus();
    expect((await box(page.locator("[name=sort]"))).bottom).toBeLessThan((await box(apply)).top);
  }).toPass({ timeout: 10_000 });

  await page.goto(`/listings/${id}`);
  const contact = await box(page.locator("aside .panel"));
  const photos = await box(page.locator(".gallery-main"));
  expect(contact.width).toBeGreaterThan(320);
  expect(contact.right).toBeLessThan(photos.left);
  expect(Math.abs(contact.top - photos.top)).toBeLessThan(5);

  // The bar of the comparison covers neither button of the filters.
  await page.getByRole("button", { name: /قارن/ }).first().click();
  await page.goto("/search");
  await expect(page.locator(".compare-bar")).toBeVisible();
  expect((await box(page.locator(".filters"))).bottom).toBeLessThanOrEqual((await box(page.locator(".compare-bar"))).top);

  await page.goto("/");
  const search = await box(page.locator(".search-card"));
  expect((await box(page.locator(".search-card .button"))).left - search.left).toBeLessThan(30);
});
