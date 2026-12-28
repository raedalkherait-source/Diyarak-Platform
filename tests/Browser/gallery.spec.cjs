const { test, expect, signIn, openNewListing, fillListing, save, ready } = require("./helpers.cjs");

test.use({ hasTouch: true, isMobile: true });

/** A finger that moves sideways over an element, as the browser reports it. */
const swipe = (locator, distance) =>
  locator.evaluate((element, by) => {
    const { left, top, width, height } = element.getBoundingClientRect();
    const at = (type, x) =>
      element.dispatchEvent(new PointerEvent(type, { bubbles: true, isPrimary: true, pointerId: 7, pointerType: "touch", clientX: x, clientY: top + height / 2 }));
    at("pointerdown", left + width / 2);
    at("pointerup", left + width / 2 + by);
  }, distance);

test("a finger turns the photos, and back closes the large photo instead of leaving", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "شقة بثلاث صور");
  await save(page);
  await page.waitForURL((url) => /^\/my\/listings\/[0-9a-f-]{36}$/.test(url.pathname));
  const id = new URL(page.url()).pathname.split("/").pop();
  const photo = await page.screenshot({ type: "jpeg" });
  await page.setInputFiles("input[type=file]", [1, 2, 3].map((n) => ({ name: `${n}.jpg`, mimeType: "image/jpeg", buffer: photo })));
  await expect(page.locator(`main img[src*="${id}"]`)).toHaveCount(3);
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto("/search");
  await page.goto(`/listings/${id}`);
  await ready(page.locator(".gallery-open"));
  const place = page.locator(".gallery-nav span");
  // Arabic is read from the right, so the next photo comes in from the left.
  // The page listens for fingers a moment after `ready`: an effect of React adds the listeners.
  await expect(async () => {
    if ((await place.textContent()) === "1 من 3") await swipe(page.locator(".gallery-open"), 120);
    await expect(place).toHaveText("2 من 3", { timeout: 1000 });
  }).toPass({ timeout: 10_000 });
  await swipe(page.locator(".gallery-open"), 10);
  await swipe(page.locator(".gallery-open"), -120);
  await expect.soft(place).toHaveText("1 من 3");

  const large = page.getByRole("dialog");
  await page.locator(".gallery-open").click();
  await expect(large).toBeVisible();
  await page.keyboard.press("ArrowLeft");
  await expect.soft(large.locator(".lightbox-counter")).toHaveText("2 من 3");
  await large.getByRole("button", { name: "إغلاق" }).click();
  await expect(large).toHaveCount(0);

  await page.locator(".gallery-open").click();
  await swipe(large.locator(".lightbox-content"), 120);
  await expect.soft(large.locator(".lightbox-counter")).toHaveText("3 من 3");
  await page.goBack();
  await expect(large).toHaveCount(0);
  await expect.soft(page).toHaveURL(new RegExp(`/listings/${id}$`));
  // Closing left nothing behind: the next step back leaves the listing.
  await page.goBack();
  await expect.soft(page).toHaveURL(/\/search$/);
});

test("the menu closes by back, and when only the filter of the page changes", async ({ page }) => {
  await page.goto("/faq");
  await page.goto("/search?transactionIntent=Sell");
  const toggle = page.locator(".mobile-nav-toggle");
  const menu = page.locator(".mobile-nav-panel");
  await ready(toggle);
  await toggle.click();
  await expect(menu).toBeVisible();
  await page.goBack();
  await expect(menu).toHaveCount(0);
  await expect.soft(page).toHaveURL(/transactionIntent=Sell/);

  await page.goto("/search?transactionIntent=Sell");
  await ready(toggle);
  await toggle.click();
  await menu.getByRole("link", { name: "إيجار" }).click();
  await expect(page).toHaveURL(/transactionIntent=Rent/);
  await expect.soft(menu).toHaveCount(0);
  await page.goBack();
  await expect.soft(page).toHaveURL(/transactionIntent=Sell/);
});
