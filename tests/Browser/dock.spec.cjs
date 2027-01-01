const { test, expect, signIn, openNewListing, fillListing, save, ready } = require("./helpers.cjs");

test.use({ viewport: { width: 390, height: 664 } });

const overlap = (page, one, other) =>
  page.evaluate(([a, b]) => {
    const [first, second] = [a, b].map((selector) => document.querySelector(selector).getBoundingClientRect());
    return first.top < second.bottom - 1 && second.top < first.bottom - 1 && first.left < second.right - 1 && second.left < first.right - 1;
  }, [one, other]);

test("on a phone the number stays within reach, and nothing hides the end of the page", async ({ page }) => {
  test.setTimeout(80_000);
  // It took 26 of the 40 seconds in WebKit on the machines of GitHub.
  test.slow();
  const phone = await signIn(page);
  await openNewListing(page);
  await fillListing(page, "شقة للحافة السفلى");
  await save(page);
  await page.waitForURL((url) => /^\/my\/listings\/[0-9a-f-]{36}$/.test(url.pathname));
  const id = new URL(page.url()).pathname.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  const compared = [1, 2, 3].map((n) => ({ id: `00000000-0000-4000-8000-00000000000${n}`, headline: `إعلان طويل العنوان ${n}`, price: "" }));
  await page.evaluate((items) => localStorage.setItem("diyarak_compare", JSON.stringify(items)), compared);
  let asked = 0;
  page.on("request", (request) => request.url().includes("/api/contact/") && asked++);
  await page.goto(`/listings/${id}`);
  await ready(page.locator(".compare-toggle"));
  const place = page.locator(".contact-actions:visible");
  const bar = page.locator(".contact-bar");
  await place.scrollIntoViewIfNeeded();
  await expect(bar).toHaveCount(0);
  // It does not come under a finger that is down.
  await page.mouse.move(20, 300);
  await page.mouse.down();
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  await page.waitForTimeout(500);
  await expect(bar).toHaveCount(0);
  await page.mouse.up();
  await expect(bar).toBeVisible();
  await place.scrollIntoViewIfNeeded();
  await expect(bar).toHaveCount(0);
  await page.getByRole("heading", { name: "عن المنطقة" }).scrollIntoViewIfNeeded();
  const below = async (locator) => {
    const box = await locator.boundingBox();
    return Math.round(box.y + box.height);
  };
  const button = bar.getByRole("button", { name: "إظهار رقم التواصل" });
  const lower = await below(button);
  await button.click();
  const call = bar.locator(`a[href="tel:${phone}"]`);
  await expect(call).toBeVisible();
  // The advice comes above, and the number where the button was (ADR-0312).
  await expect(bar.getByText("قبل أن تدفع أي مبلغ", { exact: false })).toBeVisible();
  expect(Math.abs((await below(call)) - lower)).toBeLessThan(3);
  expect((await call.boundingBox()).height, "the number is on one line").toBeLessThan(60);
  await place.scrollIntoViewIfNeeded();
  await expect(place.locator(`a[href="tel:${phone}"]`)).toBeVisible();
  expect(asked).toBe(1);

  await page.getByRole("heading", { name: "عن المنطقة" }).scrollIntoViewIfNeeded();
  await expect(bar).toBeVisible();
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  await expect(page.locator(".back-to-top")).toBeVisible();
  expect(await overlap(page, ".dock .compare-bar", ".footer-bottom")).toBe(false);
  expect(await overlap(page, ".contact-bar", ".footer-bottom")).toBe(false);
  expect(await overlap(page, ".back-to-top", ".contact-bar")).toBe(false);
  expect((await page.locator(".compare-bar").boundingBox()).height).toBeLessThan(80);
  // Also with wide letters on the narrowest phones.
  await page.setViewportSize({ width: 320, height: 568 });
  await page.addStyleTag({ content: ".compare-bar { letter-spacing: 1px }" });
  expect((await page.locator(".compare-bar").boundingBox()).height).toBeLessThan(80);
  await page.setViewportSize({ width: 390, height: 664 });

  // A browser within another app has no clipboard for pages.
  await page.evaluate(() => Object.defineProperty(navigator, "clipboard", { value: undefined, configurable: true }));
  await page.getByRole("button", { name: "نسخ الرابط" }).click();
  await expect(page.getByRole("button", { name: "تم النسخ ✓" })).toBeVisible();
  await page.evaluate(() => (document.execCommand = () => false));
  await page.getByRole("button", { name: /نسخ/ }).click();
  await expect(page.getByText("انسخ الرابط بيدك")).toContainText(`/listings/${id}`);
});
