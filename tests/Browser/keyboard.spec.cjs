const { test, expect, signIn, ready, openNewListing, fillListing, save } = require("./helpers.cjs");

/** Presses it the way somebody without a mouse does. */
async function press(locator) {
  await locator.focus();
  await locator.press("Enter");
}

test("the focus stays with what a button answered", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "بلوحة المفاتيح");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const id = new URL(page.url()).pathname.split("/").pop();

  // The answer of a page that was loaded again (ADR-0148).
  await press(page.getByRole("button", { name: "نشر الإعلان" }));
  await expect(page.getByText("تم نشر الإعلان")).toBeFocused();
  await press(page.getByRole("button", { name: "إيقاف مؤقت" }));
  await expect(page.getByText("تم إيقاف الإعلان مؤقتاً")).toBeFocused();
  await press(page.getByRole("button", { name: "إعادة التفعيل" }));
  await expect(page.getByText("عاد الإعلان للظهور")).toBeFocused();

  await page.goto(`/listings/${id}`);
  const favorite = page.locator("button.favorite-button").first();
  await expect(favorite).toBeVisible();
  // Switched off while it saves.
  await press(favorite);
  await expect(favorite).toHaveText(/محفوظ في المفضلة/);
  await expect(favorite).toBeFocused();
  // Replaced by the number.
  await press(page.getByRole("button", { name: "إظهار رقم التواصل" }).first());
  await expect(page.locator('a[href^="tel:"]').first()).toBeFocused();

  // Somebody who has gone on is not called back.
  await favorite.focus();
  await favorite.press("Enter");
  await page.locator(".compare-toggle").first().focus();
  await expect(favorite).toHaveText(/احفظ الإعلان/);
  await page.waitForTimeout(300);
  await expect(page.locator(".compare-toggle").first()).toBeFocused();

  await page.goto("/search?category=Apartment");
  const search = page.locator(".save-search-form");
  await ready(search);
  await press(search.locator("button"));
  await expect(search.locator(".success")).toBeFocused();
  // The last one of a list, and the list with it.
  await page.goto("/my/searches");
  const remove = page.getByRole("button", { name: "حذف" });
  await ready(page.locator("form", { has: remove }));
  await press(remove);
  await expect(remove).toHaveCount(0);
  await expect.poll(() => page.evaluate(() => Boolean(document.activeElement?.closest("main")))).toBe(true);
});
