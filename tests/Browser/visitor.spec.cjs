const { test, expect, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

test("a visitor's buttons say what happened when the server does not answer", async ({ page, context }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "للحفظ والمقارنة");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const id = new URL(page.url()).pathname.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  // What the web server in front of the portal answers while a new version starts.
  const down = (route) => route.fulfill({ status: 502, body: "Bad gateway" });
  await page.route("**/api/**", down);
  await page.goto(`/listings/${id}`);
  await page.getByRole("button", { name: "إظهار رقم التواصل" }).first().click();
  await expect(page.getByText("تعذر إظهار الرقم الآن").first()).toBeVisible();
  // Somebody who is signed in is not sent to the sign-in page.
  const favorite = page.locator("button.favorite-button").first();
  await expect(favorite).toBeVisible();
  await page.unroute("**/api/**", down);
  await favorite.click();
  await expect(favorite).toHaveText(/محفوظ في المفضلة/);
  await page.getByRole("button", { name: "إظهار رقم التواصل" }).first().click();
  await expect(page.locator('a[href^="tel:"]').first()).toBeVisible();

  // Four others fill the comparison. They are not public.
  const others = [1, 2, 3, 4].map((n) => ({ id: `00000000-0000-4000-8000-00000000000${n}`, headline: `إعلان ${n}`, price: "" }));
  await page.evaluate((items) => localStorage.setItem("diyarak_compare", JSON.stringify(items)), others);
  await page.reload();
  const compare = page.locator(".compare-toggle").first();
  await compare.click();
  await expect(page.getByText("تتسع المقارنة لأربعة إعلانات")).toBeVisible();
  // On a phone, the bar shows its listings when asked for.
  const more = page.locator(".compare-bar-toggle");
  if (await more.isVisible()) await more.click();
  for (const n of [2, 3, 4]) await page.getByRole("button", { name: `إزالة إعلان ${n}` }).click();
  await compare.click();
  await expect(compare).toHaveAttribute("aria-pressed", "true");

  await context.route("**/api/listings/**", down);
  await page.goto("/compare");
  await expect(page.getByText("ما زالت محفوظة لديك")).toBeVisible();
  await context.unroute("**/api/listings/**", down);
  await page.getByRole("button", { name: "إعادة المحاولة" }).click();
  await expect(page.getByRole("link", { name: "للحفظ والمقارنة" })).toBeVisible();
  await expect(page.getByText("لم تعد متاحة: «إعلان 1»")).toBeVisible();
});

test("a search that finds nothing leads to what is there", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "أقرب ما يوجد");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto("/search?bedroomCountMin=50&sort=newest");
  await expect(page.getByText("لا توجد نتائج مطابقة لكل شروطك")).toBeVisible();
  await expect(page.getByRole("heading", { name: "أقرب ما يوجد" }).or(page.getByRole("link", { name: /أقرب ما يوجد/ })).first()).toBeVisible();
  await page.getByRole("link", { name: /^بلا «غرف النوم: 50 على الأقل»/ }).click();
  await page.waitForURL((url) => url.pathname === "/search" && !url.searchParams.has("bedroomCountMin"));
  await expect(page.locator(".results-count")).toBeVisible();
});

test("an owner on a phone finds where to add a listing, and gets there after signing in", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 800 });
  await page.goto("/");
  await page.locator(".invitation").getByRole("link", { name: "أضف إعلانك" }).click();
  await page.waitForURL((url) => url.pathname === "/login" && url.searchParams.get("next") === "/my/new");

  await page.goto("/");
  await page.getByRole("button", { name: /القائمة/ }).click();
  const menu = page.getByRole("navigation", { name: "القائمة الرئيسية" });
  await expect(menu.getByRole("link", { name: "تسجيل الدخول" })).toHaveAttribute("href", "/login");
  await menu.getByRole("link", { name: "أضف إعلانك" }).click();
  await page.waitForURL((url) => url.pathname === "/login" && url.searchParams.get("next") === "/my/new");
  await signIn(page, undefined, "/my/new");
  await expect(page.getByRole("heading", { name: "إعلان جديد" })).toBeVisible();
});
