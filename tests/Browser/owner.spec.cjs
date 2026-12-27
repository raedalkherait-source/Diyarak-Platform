const { test, expect, ready, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

test("on a phone an owner sees the listings at once, and finds the rest behind one button", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "شقة في أول الصفحة");
  await save(page);
  await page.waitForURL((url) => /^\/my\/listings\/[0-9a-f-]{36}$/.test(url.pathname));
  await page.goto("/my");
  const title = page.locator(".my-item h2").first();
  await expect(title).toBeInViewport({ ratio: 1 });

  const more = page.locator(".more-menu > summary");
  const items = page.locator(".more-menu-items");
  await ready(page.locator(".more-menu"));
  for (const close of [() => page.keyboard.press("Escape"), () => page.locator("h1").click(), () => more.click()]) {
    await more.click();
    await expect(items.getByRole("link", { name: "الإعدادات" })).toBeInViewport({ ratio: 1 });
    await close();
    await expect(items).toBeHidden();
  }
  // Every name is on the narrowest phone too.
  await page.setViewportSize({ width: 320, height: 568 });
  await more.click();
  const box = await items.boundingBox();
  expect(box.x).toBeGreaterThanOrEqual(0);
  expect(box.x + box.width).toBeLessThanOrEqual(320);
  await expect(items.getByRole("link").first()).toHaveCSS("padding-right", "16px");
  await page.setViewportSize({ width: 390, height: 844 });

  await items.getByRole("button", { name: "تسجيل الخروج" }).click();
  await page.waitForURL((url) => url.pathname === "/");
  await page.goto("/my");
  await page.waitForURL((url) => url.pathname === "/login");
});
