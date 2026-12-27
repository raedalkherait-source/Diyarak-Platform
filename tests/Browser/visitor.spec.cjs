const { test, expect, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

test("a visitor's buttons say what happened when the server does not answer", async ({ page, context }) => {
  test.setTimeout(80_000);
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

  await page.goto("/search");
  await page.locator(".filters-disclosure summary").click();
  await page.locator("form.filters [name=q]").fill("مرصد فلكي");
  await page.locator("form.filters [name=q]").press("Enter");
  await page.waitForURL((url) => url.searchParams.get("q") === "مرصد فلكي");
  await expect(page.locator("h1")).toContainText("فيها «مرصد فلكي»");
  await expect(page.getByRole("link", { name: /^بلا «كلمة في الإعلان: مرصد فلكي»/ })).toBeVisible();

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

test("results follow the price order that is chosen", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  // The cheaper one is older, so that the newest first is not the lowest price first.
  for (const price of ["61000", "62000"]) {
    await openNewListing(page);
    await fillListing(page, `مرتب ${price}`, price);
    await save(page);
    await page.waitForURL("**/my/listings/*");
    await page.getByRole("button", { name: "نشر الإعلان" }).click();
    await expect(page.locator(".status-published")).toBeVisible();
  }

  // The API sorted by date whatever was chosen (ADR-0211).
  const prices = async (sort) => {
    await page.goto(`/search?sort=${sort}&priceMin=61000&priceMax=62000&priceCurrency=USD`);
    await expect(page.locator("[name=sort]")).toHaveValue(sort);
    return page.locator(".card:not(.featured) .price").evaluateAll((all) => all.map((price) => Number(price.textContent.replace(/[^\d]/g, ""))));
  };
  const up = await prices("price_asc");
  expect(up[0]).toBe(61000);
  expect(up).toEqual([...up].sort((a, b) => a - b));
  const down = await prices("price_desc");
  expect(down[0]).toBe(62000);
  expect(down).toEqual([...down].sort((a, b) => b - a));
  await expect(page.getByText("الأسعار بالدولار أولاً")).toHaveCount(0);
  await page.goto("/search?sort=price_asc");
  await expect(page.getByText("الأسعار بالدولار أولاً")).toBeVisible();
});

test("a visitor's exchange rate shows prices in the other currency, on every page", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "سعر بعملتين", "63000");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const id = new URL(page.url()).pathname.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  // The site knows no rate (ADR-0212).
  await page.goto("/search?priceMin=63000&priceMax=63000&priceCurrency=USD");
  const card = page.locator(".card", { hasText: "سعر بعملتين" }).first();
  await expect(card.locator(".price")).toHaveText("63,000 $");
  await expect(page.locator(".price-converted")).toHaveCount(0);

  await page.getByRole("button", { name: "تحويل العملة" }).click();
  const rate = page.getByLabel("كم ليرة جديدة سعر الدولار؟");
  await rate.fill("صفر");
  await page.getByRole("button", { name: "حفظ", exact: true }).click();
  await expect(page.getByText("اكتب رقماً أكبر من صفر.")).toBeVisible();
  // A rate in old pounds is a hundredfold too high (ADR-0214).
  await rate.fill("11800");
  await page.getByRole("button", { name: "حفظ", exact: true }).click();
  await expect(page.getByText("إن كان هذا السعر بالليرة القديمة")).toBeVisible();
  await page.getByRole("button", { name: /الدولار =/ }).click();
  await rate.fill("١١٨");
  await page.getByRole("button", { name: "حفظ", exact: true }).click();
  await expect(page.getByText("إن كان هذا السعر بالليرة القديمة")).toHaveCount(0);
  await expect(card.locator(".price-converted")).toHaveText("≈ 7,434,000 ل.س جديدة");
  await expect(card.locator(".price")).toHaveText("63,000 $");

  await page.goto(`/listings/${id}`);
  await expect(page.locator(".price-converted:visible").first()).toHaveText("≈ 7,434,000 ل.س جديدة");

  await page.goto("/my/settings");
  await page.getByRole("button", { name: "الدولار = 118 ل.س جديدة" }).click();
  await page.getByRole("button", { name: "إيقاف التحويل" }).click();
  await expect(page.getByRole("button", { name: "تحويل العملة" })).toBeVisible();
});
