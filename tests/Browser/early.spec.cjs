const { test, expect, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

/** Holds the page's own scripts back, as a slow line does, until the returned function is called. */
async function holdScripts(page) {
  let arrive;
  const arrived = new Promise((resolve) => (arrive = resolve));
  const isScript = (url) => url.pathname.startsWith("/_next/static/chunks/") && url.pathname.endsWith(".js");
  await page.route(isScript, async (route) => {
    await arrived;
    await route.continue();
  });
  return () => arrive();
}

async function openEarly(page, path) {
  const arrive = await holdScripts(page);
  await page.goto(path, { waitUntil: "commit" });
  return arrive;
}

test("the menu opens although it was pressed before the page was ready, and only once", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const arrive = await openEarly(page, "/faq");
  const menu = page.getByRole("button", { name: "فتح القائمة" });
  await menu.click();
  await menu.click();
  await expect(menu).toHaveAttribute("aria-busy", "true");
  arrive();
  const panel = page.locator(".mobile-nav-panel");
  await expect(panel).toBeVisible();
  await page.waitForTimeout(300);
  await expect(panel).toBeVisible();
  await expect(page.locator("[aria-busy=true]")).toHaveCount(0);
  await page.keyboard.press("Escape");
  await expect(panel).toBeHidden();
  await menu.click();
  await expect(panel).toBeVisible();
});

test("the chosen theme is there before the page is ready", async ({ page }) => {
  await page.goto("/faq");
  await page.evaluate(() => localStorage.setItem("diyarak_theme", "dark"));
  const arrive = await openEarly(page, "/contact");
  await expect(page.locator("h1")).toBeVisible();
  await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
  arrive();
  await expect(page.getByRole("button", { name: /الحالي: داكن/ })).toBeVisible();
});

test("a visitor gets the number, and a kept note stays open, when pressed early", async ({ page, browser }) => {
  const phone = await signIn(page);
  await openNewListing(page);
  await fillListing(page, "ضغط قبل اكتمال الصفحة");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const path = new URL(page.url()).pathname.replace("/my/", "/");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  const visitor = await (await browser.newContext()).newPage();
  let arrive = await openEarly(visitor, path);
  await visitor.getByRole("button", { name: "إظهار رقم التواصل" }).first().click();
  arrive();
  await expect(visitor.locator(`a[href="tel:${phone}"]`).first()).toBeVisible();

  const notes = visitor.getByRole("button", { name: "ملاحظاتي الخاصة" });
  await notes.click();
  await visitor.fill(".listing-notes textarea", "اتصل مساءً");
  await visitor.locator(".listing-notes").getByRole("button", { name: "حفظ" }).click();
  await visitor.unrouteAll();
  arrive = await openEarly(visitor, path);
  await notes.click();
  arrive();
  await expect(visitor.locator(".listing-notes textarea")).toHaveValue("اتصل مساءً");
  await visitor.waitForTimeout(300);
  await expect(visitor.locator(".listing-notes textarea")).toBeVisible();
  await visitor.context().close();
});
