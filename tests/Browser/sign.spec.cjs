const { test, expect, signIn, openNewListing, fillListing, save, accessible } = require("./helpers.cjs");

test("an owner prints a sheet for the door, with the price or without it", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "شقة بورقة على الباب");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const listing = new URL(page.url()).pathname;
  await page.goto(`${listing}/sign`);
  await expect(page.getByText("تُطبع الورقة لإعلان منشور فقط")).toBeVisible();
  await page.goto(listing);
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();

  await page.getByRole("link", { name: "ورقة برمز للتعليق على العقار" }).click();
  const sheet = page.getByRole("region", { name: "الورقة" });
  await expect(sheet.getByRole("heading", { name: "شقة بورقة على الباب" })).toBeVisible();
  await expect(sheet.getByRole("img", { name: "رمز يفتح الإعلان" })).toBeVisible();
  await accessible(page);
  await page.evaluate(() => { window.print = () => { document.title = "printed"; }; });
  await page.getByRole("button", { name: "اطبع الورقة" }).click();
  await expect(page).toHaveTitle("printed");

  // On the paper there is nothing but the sheet.
  await page.emulateMedia({ media: "print" });
  await expect(sheet.locator(".sign-price")).toBeVisible();
  for (const other of [page.locator(".site-header"), page.locator(".site-footer"), page.getByRole("button", { name: "اطبع الورقة" }), page.getByLabel("السعر على الورقة")]) await expect(other).toBeHidden();
  await page.emulateMedia({ media: null });
  await page.getByLabel("السعر على الورقة").uncheck();
  await page.emulateMedia({ media: "print" });
  await expect(sheet.locator(".sign-price")).toBeHidden();
});
