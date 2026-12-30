const { createHmac, hkdfSync } = require("node:crypto");
const { ready, test, expect, enter, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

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
  await page.locator(".filters-disclosure > summary").click();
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

test("a shop is found among commercial properties, and a warehouse is not", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  const headline = `محل في السوق ${Date.now()}`;
  await fillListing(page, headline);
  await page.selectOption("[name=category]", "CommercialProperty");
  await page.selectOption("[name=commercialSubtype]", "Retail");
  await page.fill("[name=bathroomCount]", "2");
  await page.fill("[name=constructionYear]", "2012");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto("/search");
  await page.locator(".filters-disclosure > summary").click();
  const filters = page.locator("form.filters");
  await expect(filters.locator("[name=commercialSubtype]")).toHaveCount(0);
  await filters.locator("[name=propertyCategory]").selectOption("CommercialProperty");
  await filters.locator("[name=commercialSubtype]").selectOption("Retail");
  await filters.locator("[name=bathroomCountMin]").fill("2");
  await filters.locator("[name=constructionYearMin]").fill("2010");
  await page.getByRole("button", { name: "تطبيق" }).click();
  await expect(page.locator("h1")).toHaveText("محلات تجارية في سوريا");
  const card = page.locator("article.card", { hasText: headline });
  await expect(card.locator(".facts")).toContainText("محل تجاري");

  const others = new URL(page.url());
  others.searchParams.set("commercialSubtype", "HallOrProduction");
  others.searchParams.set("q", headline.split(" ").pop());
  await page.goto(others.href);
  await expect(page.locator("h1")).toContainText("مستودعات وصالات إنتاج في سوريا");
  await page.getByRole("link", { name: /^بلا «النوع التجاري: مستودع \/ صالة إنتاج»/ }).click();
  await expect(card).toBeVisible();
});

test("the features, the year, the parking spaces and the free day of a property are typed, shown and searched for", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  const headline = `بئر وحارس ${Date.now()}`;
  await fillListing(page, headline);
  await page.fill("[name=constructionYear]", "٢٠١٥");
  await page.fill("[name=parkingSpaceCount]", "2");
  const year = new Date().getUTCFullYear() + 1;
  await page.fill("[name=availableFromDate]", `${year}-03-01`);
  await page.getByLabel("بئر", { exact: true }).check();
  await page.getByLabel("حارس", { exact: true }).check();
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await expect(page.locator("[name=constructionYear]")).toHaveValue("2015");
  await expect(page.locator("[name=availableFromDate]")).toHaveValue(`${year}-03-01`);
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto("/search");
  await page.locator(".filters-disclosure > summary").click();
  await page.locator(".filter-features > summary").click();
  await page.locator(".filter-features").getByLabel("بئر", { exact: true }).check();
  await page.locator(".filter-features").getByLabel("حارس", { exact: true }).check();
  await page.getByRole("button", { name: "تطبيق" }).click();
  await page.waitForURL((url) => url.searchParams.getAll("propertyFeature").join() === "WaterWell,SecurityGuard");
  await expect(page.locator("h1")).toHaveText("عقارات في سوريا، المزايا: بئر، حارس");
  await expect(page.locator(".filter-features input:checked")).toHaveCount(2);
  await page.getByRole("link", { name: headline }).first().click();
  await expect(page.locator("h1")).toHaveText(headline);
  await expect(page.getByText("سنة البناء")).toBeVisible();
  await expect(page.getByText("2015", { exact: true })).toBeVisible();
  await expect(page.getByText(/^نُشر في \d+ /)).toBeVisible();
  await expect(page.getByText(new RegExp(`^1 \\S+ ${year}$`))).toBeVisible();

  // The search history of the start page leads back to the same results, with both features.
  await page.goto("/");
  await page.getByRole("link", { name: "عقارات في سوريا، المزايا: بئر، حارس" }).click();
  await page.waitForURL((url) => url.searchParams.getAll("propertyFeature").join() === "WaterWell,SecurityGuard");
  await expect(page.getByRole("link", { name: headline }).first()).toBeVisible();

  // A search with a long name can be saved.
  await page.goto(`/search?propertyFeature=WaterWell&q=${encodeURIComponent("كلمة طويلة ".repeat(9).trim())}`);
  await page.getByRole("button", { name: "احفظ هذا البحث" }).click();
  await expect(page.getByText("تم حفظ البحث")).toBeVisible();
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

test("a rent says what it is paid for, and is searched for by the month", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  await openNewListing(page);
  const headline = `إيجار سنوي ${Date.now()}`;
  await fillListing(page, headline, "2400");
  const period = page.locator("[name=rentPeriod]");
  await expect(period).toHaveCount(0);
  await page.selectOption("[name=transactionIntent]", "Rent");
  await save(page);
  await expect(page.getByText("اختر عن أي مدة هذا الإيجار.")).toBeVisible();
  await period.selectOption("Year");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await expect(period).toHaveValue("Year");
  await expect(page.getByText("2,400 $ سنوياً").first()).toBeVisible();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  // 2,400 a year are 200 a month.
  const card = page.getByRole("link", { name: headline }).first();
  const search = `/search?transactionIntent=Rent&q=${encodeURIComponent(headline)}&priceCurrency=USD`;
  await page.goto(`${search}&priceMin=190&priceMax=210`);
  await expect(card).toBeVisible();
  await expect(page.locator(".price").first()).toHaveText("2,400 $ سنوياً");
  await page.goto(`${search}&priceMin=2000`);
  await expect(page.getByText("لا توجد نتائج مطابقة لكل شروطك.")).toBeVisible();
});

test("a saved listing says that its price went down", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "سعرها سينخفض", "50000");
  await page.locator("[name=priceNegotiable]").check();
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const id = new URL(page.url()).pathname.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto(`/listings/${id}`);
  const favorite = page.locator("button.favorite-button").first();
  await expect(favorite).toBeVisible();
  await favorite.click();
  await expect(favorite).toHaveText(/محفوظ في المفضلة/);
  await page.goto("/my/favorites");
  await expect(page.locator(".card .price")).toContainText("50,000 $");
  // The price is negotiable, and that is no other price (ADR-0258).
  await expect(page.locator(".card .price-change")).toHaveText(["قابل للتفاوض"]);

  await page.goto(`/my/listings/${id}`);
  const form = page.locator("form.listing-form", { has: page.locator("[name=priceAmount]") });
  await ready(form);
  await form.locator("[name=priceAmount]").fill("45000");
  await form.getByRole("button", { name: "حفظ التعديلات" }).click();
  await expect(page.getByText("45,000 $").first()).toBeVisible();
  await page.goto("/my/favorites");
  await expect(page.locator(".price-change.lower")).toHaveText("انخفض السعر، وكان 50,000 $ عندما حفظته");
  // The bell says so too (ADR-0258).
  await page.goto("/my");
  await page.getByRole("button", { name: "الإشعارات (1 جديدة)" }).click();
  await page.getByRole("link", { name: "سعرها سينخفض انخفض السعر، وكان 50,000 $ عندما حفظته. السعر الآن: 45,000 $" }).click();
  await page.waitForURL(`**/listings/${id}`);
});

test("a listing says what a square metre costs", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "لها سعر للمتر", "90000");
  await page.fill("[name=livingArea]", "120");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const id = new URL(page.url()).pathname.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  await page.goto(`/listings/${id}`);
  await expect(page.locator(".facts-table > div", { has: page.getByText("سعر المتر", { exact: true }) }).locator("dd")).toHaveText("750 $");
});

test("land is found by its area in dunums", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "أرض تُبحث بالدونم", "64321");
  await page.selectOption("[name=category]", "Plot");
  await page.fill("[name=livingArea]", "3500");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto("/search?propertyCategory=Plot&priceMin=64321&priceMax=64321");
  const found = page.getByRole("link", { name: "أرض تُبحث بالدونم" }).first();
  await expect(found).toBeVisible();
  await page.locator(".filters-disclosure > summary").click();
  await page.fill("[name=livingAreaMin]", "3.5");
  await page.selectOption("[name=livingAreaUnit]", "Dunum");
  await page.getByRole("button", { name: "تطبيق" }).click();
  await page.waitForURL("**livingAreaUnit=Dunum**");
  await expect(found).toBeVisible();
  await expect(page.locator("[name=livingAreaUnit]")).toHaveValue("Dunum");

  // Too large by a little: the page names the area in the unit of the search.
  await page.goto("/search?propertyCategory=Plot&priceMin=64321&priceMax=64321&livingAreaMin=3.6&livingAreaUnit=Dunum");
  await expect(page.getByText("لا توجد نتائج مطابقة لكل شروطك.")).toBeVisible();
  await expect(page.getByRole("link", { name: "بلا «المساحة: من 3.6 دونم»" })).toBeVisible();
});

test("results can be sorted by the price of a square metre", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  // Earlier runs left the same listings behind.
  const run = Date.now();
  // The cheaper one costs more by the square metre.
  for (const [price, area] of [["71000", "71"], ["72000", "144"]]) {
    await openNewListing(page);
    await fillListing(page, `متر ${price} رقم ${run}`, price);
    await page.fill("[name=livingArea]", area);
    await save(page);
    await page.waitForURL("**/my/listings/*");
    await page.getByRole("button", { name: "نشر الإعلان" }).click();
    await expect(page.locator(".status-published")).toBeVisible();
  }

  await page.goto(`/search?priceMin=71000&priceMax=72000&q=${run}`);
  await expect(page.locator(".card").first()).toBeVisible();
  await expect(page.locator(".card", { hasText: "سعر المتر:" })).toHaveCount(0);
  await page.locator(".filters-disclosure > summary").click();
  await page.selectOption("[name=sort]", "meter_price_asc");
  await page.getByRole("button", { name: "تطبيق" }).click();
  await page.waitForURL("**sort=meter_price_asc**");
  const cards = page.locator(".card:not(.featured) .card-body");
  await expect(cards.first()).toBeVisible();
  await expect(cards.first()).toContainText("سعر المتر: 500 $");
  await expect(cards.first()).toContainText("متر 72000");
  await expect(cards.last()).toContainText("سعر المتر: 1,000 $");
});

test("a listing is shown as saved only when it is, and saved although the visitor leaves the page", async ({ page, browserName }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "حُفظ عند المغادرة", "50000");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const id = new URL(page.url()).pathname.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  await page.goto(`/listings/${id}`);
  const favorite = page.locator("button.favorite-button").first();
  await expect(favorite).toBeVisible();

  let answer;
  const answered = new Promise((resolve) => (answer = resolve));
  const slowly = async (route) => {
    if (route.request().method() === "GET") return route.fallback();
    await answered;
    return route.continue();
  };
  await page.route("**/api/favorites/**", slowly);
  await favorite.click();
  await expect(favorite).toHaveText(/جارٍ الحفظ/);
  await expect(favorite).toHaveAttribute("aria-pressed", "false");
  answer();
  await expect(favorite).toHaveText(/محفوظ في المفضلة/);
  await favorite.click();
  await expect(favorite).toHaveText(/احفظ الإعلان/);
  await page.unroute("**/api/favorites/**", slowly);

  // Safari's engine now and then drops what a page sends while it is left.
  if (browserName === "webkit") return;
  await favorite.evaluate((button) => {
    button.click();
    location.assign("/faq");
  });
  await page.waitForURL("**/faq");
  await expect(async () => {
    await page.goto("/my/favorites");
    await expect(page.locator(".card")).toHaveCount(1, { timeout: 1000 });
  }).toPass({ timeout: 15_000 });
});

test("the filters fit the kind of property, and those left from another kind hide no land", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "أرض بعد بحث عن شقة", "73737");
  await page.selectOption("[name=category]", "Plot");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto("/search?propertyCategory=Apartment&priceMin=73737&priceMax=73737&bedroomCountMin=3&constructionYearMin=2010");
  await page.locator(".filters-disclosure > summary").click();
  const filters = page.locator("form.filters");
  await expect(filters.locator("[name=bedroomCountMin]")).toBeVisible();
  await filters.locator("[name=propertyCategory]").selectOption("Plot");
  for (const name of ["bedroomCountMin", "bathroomCountMin", "constructionYearMin", "finishingLevel"])
    await expect(filters.locator(`[name=${name}]`)).toBeHidden();
  await expect(filters.locator("[name=legalTitleType]")).toBeVisible();
  await page.getByRole("button", { name: "تطبيق" }).click();
  await page.waitForURL("**propertyCategory=Plot**");
  await expect(page.getByRole("link", { name: "أرض بعد بحث عن شقة" }).first()).toBeVisible();
  await expect(page.getByRole("link", { name: /^بلا «/ })).toHaveCount(0);
});

test("the estimator opens with the property of the listing", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "أرض للتقدير", "50000");
  await page.selectOption("[name=category]", "Plot");
  await page.fill("[name=livingArea]", "2.5");
  await page.selectOption("[name=livingAreaUnit]", "Dunum");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const id = new URL(page.url()).pathname.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  await page.goto(`/listings/${id}`);
  await expect(page.getByRole("link", { name: "أراضٍ أخرى في حلب" })).toHaveAttribute("href", /propertyCategory=Plot/);
  await page.getByRole("link", { name: "تقدير قيمة عقار كهذا في حلب" }).click();
  await expect(page.locator(".calculator-inputs select").first()).toHaveValue("Aleppo");
  await expect(page.getByLabel("نوع العقار")).toHaveValue("Plot");
  await expect(page.locator(".calculator-inputs input")).toHaveValue("2.5");
  await expect(page.getByText("= 2,500 م²")).toBeVisible();
});

test("an estimate comes from the district when three listings there are known", async ({ page }) => {
  test.setTimeout(180_000);
  await signIn(page);
  let id;
  // No other test has listings in this governorate.
  for (const [district, price] of [["خان أرنبة", "50000"], ["خان ارنبه", "60000"], ["خان أرنبة", "90000"]]) {
    await openNewListing(page);
    await fillListing(page, `شقة في خان أرنبة بسعر ${price}`, price);
    await page.selectOption("[name=governorate]", "Quneitra");
    await page.fill("[name=city]", "القنيطرة");
    await page.fill("[name=district]", district);
    await page.fill("[name=livingArea]", "100");
    await save(page);
    await page.waitForURL("**/my/listings/*");
    id ??= new URL(page.url()).pathname.split("/").pop();
    await page.getByRole("button", { name: "نشر الإعلان" }).click();
    await expect(page.locator(".status-published")).toBeVisible();
  }
  // A page of another test may have asked for its prices before: they are kept for a minute, and half of one more.
  await expect(async () => {
    await page.goto(`/listings/${id}`);
    await expect(page.locator(".facts-table > div", { has: page.getByText("السعر الوسيط للمتر في خان أرنبة") }).locator("dd")).toContainText("600 $", { timeout: 2000 });
  }).toPass({ timeout: 100_000, intervals: [3000] });
  // Its owner sees the same, and a price that is far off is pointed out before anybody else sees it (ADR-0246).
  await page.goto(`/my/listings/${id}`);
  const nearby = page.locator("section.panel", { has: page.getByRole("heading", { name: "سعرك مقارنة بالإعلانات القريبة" }) });
  await expect(nearby).toContainText("سعر المتر في إعلانك أقل من الوسيط في خان أرنبة بنحو 17%.");
  await openNewListing(page);
  await fillListing(page, "شقة بسعر فيه صفر زائد", "600000");
  await page.selectOption("[name=governorate]", "Quneitra");
  await page.fill("[name=district]", "خان أرنبة");
  await page.fill("[name=livingArea]", "100");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await expect(nearby.locator(".form-error")).toContainText("أعلى بكثير من الوسيط في خان أرنبة");
  // The list says so too, before several drafts are published together (ADR-0249).
  const edit = page.url();
  await page.goto("/my");
  const drafted = page.locator(".my-item", { hasText: "شقة بسعر فيه صفر زائد" });
  await expect(drafted).toContainText("خان أرنبة، حلب · 100 م²");
  await expect(drafted.locator(".warning")).toContainText("أعلى بكثير من الوسيط في خان أرنبة");
  await expect(page.locator(".my-item .warning")).toHaveCount(1);
  await expect(page.locator(".bulk-actions .warning")).toContainText("سعرها بعيد عن المعتاد: 1.");
  await page.goto(edit);
  await ready(page.locator("form.listing-form", { has: page.locator("[name=priceAmount]") }));
  await page.fill("[name=priceAmount]", "60000");
  await page.getByRole("button", { name: "حفظ التعديلات" }).click();
  await page.waitForURL("**notice=updated**");
  await expect(nearby).toContainText("قريب من الوسيط");
  await expect(nearby.locator(".form-error")).toHaveCount(0);

  await page.goto(`/listings/${id}`);
  await page.getByRole("link", { name: "تقدير قيمة عقار كهذا في القنيطرة" }).click();
  const district = page.getByLabel("الحي أو المدينة");
  await expect(district).toHaveValue("خان أرنبة");
  const sale = page.locator(".estimate-result").first();
  await expect(sale.locator(".price")).toHaveText("60,000 $");
  await expect(sale).toContainText("من إعلاناتخان أرنبة");

  // Another governorate and back: its districts are fetched.
  await page.locator(".calculator-inputs select").first().selectOption("Damascus");
  await expect(sale).not.toContainText("خان أرنبة");
  await page.locator(".calculator-inputs select").first().selectOption("Quneitra");
  await expect(district).toBeVisible();
  await district.selectOption("خان أرنبة");
  await expect(sale.locator(".price")).toHaveText("60,000 $");
});

test("a flat is found by its floor and its parking space", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  const run = Date.now();
  const headline = `طابق ثالث مع موقف رقم ${run}`;
  await fillListing(page, headline, "50000");
  await page.selectOption("[name=floorNumber]", "3");
  await page.fill("[name=parkingSpaceCount]", "1");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto(`/search?q=${run}`);
  await page.locator(".filters-disclosure > summary").click();
  const filters = page.locator("form.filters");
  // The wrong way round, as somebody in a hurry chooses them.
  await filters.locator("[name=floorMin]").selectOption("4");
  await filters.locator("[name=floorMax]").selectOption("1");
  await filters.locator("[name=parkingSpaceCountMin]").fill("1");
  await page.getByRole("button", { name: "تطبيق" }).click();
  await page.waitForURL("**floorMin=4**");
  await expect(page.locator("article.card", { hasText: headline })).toBeVisible();

  await page.goto(`/search?q=${run}&floorMin=-1&floorMax=0`);
  await expect(page.getByRole("link", { name: /^بلا «الطابق: من القبو 1 إلى الطابق الأرضي»/ })).toBeVisible();
});

test("a home is found when it is free by the day that it is needed", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  const run = Date.now();
  const headline = `فارغة في آذار رقم ${run}`;
  await fillListing(page, headline, "50000");
  const year = new Date().getUTCFullYear() + 1;
  await page.fill("[name=availableFromDate]", `${year}-03-15`);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  await page.goto(`/search?q=${run}`);
  await page.locator(".filters-disclosure > summary").click();
  await page.locator("form.filters [name=availableBy]").fill(`${year}-03-15`);
  await page.getByRole("button", { name: "تطبيق" }).click();
  await page.waitForURL("**availableBy=**");
  await expect(page.locator("article.card", { hasText: headline })).toBeVisible();

  await page.goto(`/search?q=${run}&availableBy=${year}-03-14`);
  await page.getByRole("link", { name: /^بلا «جاهز للاستلام بتاريخ: / }).click();
  await expect(page.locator("article.card", { hasText: headline })).toBeVisible();
});

test("a home is looked for in Damascus and its countryside at once", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  const run = Date.now();
  for (const [governorate, city] of [["Damascus", "دمشق"], ["RifDimashq", "جرمانا"], ["Homs", "حمص"]]) {
    await openNewListing(page);
    await fillListing(page, `شقة في ${city} رقم ${run}`, "50000");
    await page.selectOption("[name=governorate]", governorate);
    await page.fill("[name=city]", city);
    await save(page);
    await page.waitForURL("**/my/listings/*");
    await page.getByRole("button", { name: "نشر الإعلان" }).click();
    await expect(page.locator(".status-published")).toBeVisible();
  }

  await page.goto(`/search?q=${run}`);
  await expect(page.locator("article.card")).toHaveCount(3);
  await page.locator(".filters-disclosure > summary").click();
  await page.locator("form.filters [name=governorate]").selectOption({ label: "دمشق وريفها" });
  await page.fill("[name=priceMax]", "60000");
  await page.getByRole("button", { name: "تطبيق" }).click();
  await page.waitForURL("**governorate=DamascusAndRif**");
  await expect(page.locator("h1")).toContainText("دمشق وريفها");
  await expect(page.locator("article.card")).toHaveCount(2);
  await expect(page.locator("article.card", { hasText: "حمص" })).toHaveCount(0);

  // The saved search opens the same.
  await page.getByRole("button", { name: /احفظ/ }).first().click();
  await expect(page.getByText(/تم حفظ|حُفظ|محفوظ/).first()).toBeVisible();
  await page.goto("/my/searches");
  await expect(page.getByRole("heading", { name: /دمشق وريفها/ })).toBeVisible();
  await expect(page.locator(".saved-search")).toContainText("السعر: حتى 60,000 $");
  await page.getByRole("button", { name: "عرض النتائج" }).click();
  await page.waitForURL("**governorate=DamascusAndRif**");
  await expect(page.locator("form.filters [name=governorate]")).toHaveValue("DamascusAndRif");
  await expect(page.locator("article.card")).toHaveCount(2);

  // Each condition above the results can be taken back alone (ADR-0244).
  const conditions = page.getByRole("list", { name: "شروط البحث" });
  await expect(conditions.getByRole("link")).toHaveCount(3);
  await conditions.getByRole("link", { name: "أزل الشرط: المحافظة: دمشق وريفها" }).click();
  await page.waitForURL((url) => !url.searchParams.has("governorate") && url.searchParams.get("priceMax") === "60000");
  await expect(page.locator("article.card")).toHaveCount(3);
  await expect(conditions.getByRole("link")).toHaveCount(2);
  // The form shows the search that is open, not the one before.
  await expect(page.locator("form.filters [name=governorate]")).toHaveValue("");
});

test("a price says that it is negotiable", async ({ page }) => {
  await signIn(page);
  const headline = `شقة قابلة للتفاوض ${Date.now()}`;
  await openNewListing(page);
  await fillListing(page, headline, "50000");
  await page.getByLabel("السعر قابل للتفاوض").check();
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await expect(page.locator(".panel").first()).toContainText("50,000 $ · قابل للتفاوض");
  await expect(page.getByLabel("السعر قابل للتفاوض")).toBeChecked();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  const owner = page.url().split("?")[0];

  const said = page.locator("main").getByText("قابل للتفاوض", { exact: true });
  await page.goto(`/search?q=${headline.split(" ").pop()}`);
  await expect(page.locator("article.card")).toHaveCount(1);
  await expect(said).toBeVisible();
  await page.locator(".filters-disclosure > summary").click();
  await page.locator("form.filters [name=negotiable]").check();
  await page.getByRole("button", { name: "تطبيق" }).click();
  await page.waitForURL("**negotiable=true**");
  await expect(page.locator("article.card")).toHaveCount(1);
  await page.goto(owner.replace("/my", ""));
  await expect(said.locator("visible=true")).toHaveCount(1);

  // Taken back by its owner.
  await page.goto(owner);
  const form = page.locator("form.listing-form", { has: page.locator("[name=priceNegotiable]") });
  await ready(form);
  await page.getByLabel("السعر قابل للتفاوض").uncheck();
  await page.getByRole("button", { name: "حفظ التعديلات" }).click();
  await page.waitForURL("**notice=updated**");
  await expect(page.locator(".panel").first()).not.toContainText("قابل للتفاوض");
  // Not found any more: the page offers the search without this condition. The API keeps an answer for a minute.
  const search = `/search?priceMin=1&q=${encodeURIComponent(headline)}`;
  await page.goto(`${search}&negotiable=true`);
  await expect(page.locator(".results-count")).toHaveCount(0);
  await expect(page.locator("main a", { hasText: "السعر قابل للتفاوض" })).toHaveAttribute("href", /^(?!.*negotiable)/);
});

test("the last searches and the listings opened last can be erased from the browser", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  const addresses = [];
  for (const headline of [`شقة أولى ${Date.now()}`, `شقة ثانية ${Date.now()}`]) {
    await openNewListing(page);
    await fillListing(page, headline);
    await save(page);
    await page.waitForURL("**/my/listings/*");
    await page.getByRole("button", { name: "نشر الإعلان" }).click();
    await expect(page.locator(".status-published")).toBeVisible();
    addresses.push(page.url().split("?")[0].replace("/my", ""));
  }

  await page.goto(addresses[0]);
  // A page remembers its listing once its scripts run.
  const remembered = () => page.evaluate(() => JSON.parse(localStorage.getItem("diyarak_recent") ?? "[]").length);
  await expect.poll(remembered).toBe(1);
  await page.goto(addresses[1]);
  const viewed = page.locator(".recently-viewed");
  await expect(viewed.getByRole("link")).toHaveCount(1);
  await viewed.getByRole("button", { name: "مسح الإعلانات التي شاهدتها" }).click();
  await expect(page.getByText("مُسحت الإعلانات التي شاهدتها")).toBeFocused();
  await expect(viewed).toHaveCount(0);
  await page.goto(addresses[0]);
  await expect.poll(remembered).toBe(1);
  await expect(viewed).toHaveCount(0);

  await page.goto("/search?governorate=Homs&priceMax=70000");
  await expect.poll(() => page.evaluate(() => localStorage.getItem("diyarak_search_history"))).toContain("70,000");
  await page.goto("/");
  await expect(page.locator(".search-history").getByRole("link")).toHaveCount(1);
  await page.getByRole("button", { name: "مسح عمليات البحث الأخيرة" }).click();
  await expect(page.getByText("مُسحت عمليات بحثك الأخيرة")).toBeFocused();
  expect(await page.evaluate(() => localStorage.getItem("diyarak_search_history"))).toBeNull();

  // Something else in its place breaks no page.
  await page.evaluate(() => localStorage.setItem("diyarak_search_history", "null"));
  await page.reload();
  await expect(page.getByRole("button", { name: "ابحث", exact: true })).toBeVisible();
  await expect(page.locator(".search-history")).toHaveCount(0);
});

/** The address in an alert to whoever this session belongs to, as AlertStopTokens writes it. */
function stopLink(session) {
  const user = Buffer.from(JSON.parse(Buffer.from(session.split(".")[1], "base64url")).sub.replaceAll("-", ""), "hex");
  const key = hkdfSync("sha256", Buffer.from(process.env.BROWSER_TEST_SIGNING_KEY, "base64"), "", "diyarak/stop-saved-search-alerts/1", 32);
  return `/alerts/stop?t=${Buffer.concat([user, createHmac("sha256", Buffer.from(key)).update(user).digest()]).toString("base64url")}`;
}

test("what a visitor wanted to save is saved once they have signed in", async ({ browser, page }) => {
  await signIn(page);
  const headline = `شقة للحفظ ${Date.now()}`;
  await openNewListing(page);
  await fillListing(page, headline);
  await save(page);
  await page.waitForURL(/\/my\/listings\/[0-9a-f-]{36}/);
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByRole("link", { name: "عرض الصفحة العامة" })).toBeVisible();
  const listing = `/listings/${page.url().match(/[0-9a-f-]{36}/)[0]}`;

  const context = await browser.newContext({ ignoreHTTPSErrors: true });
  const visitor = await context.newPage();
  await visitor.goto(listing);
  await visitor.getByRole("link", { name: "احفظ الإعلان" }).click();
  await enter(visitor);
  await visitor.waitForURL((url) => url.pathname === listing);
  await expect(visitor.locator("button.favorite-button").first()).toHaveText(/محفوظ في المفضلة/);

  // Taking it back lasts: only the first visit after signing in saves it.
  await visitor.locator("button.favorite-button").first().click();
  await expect(visitor.locator("button.favorite-button").first()).toHaveText(/احفظ الإعلان/);
  await visitor.reload();
  await expect(visitor.locator("button.favorite-button").first()).toHaveText(/احفظ الإعلان/);
  await context.clearCookies();

  // A search that finds nothing says that it can be saved. Messages about it are one more press.
  await visitor.goto(`/search?governorate=Aleppo&q=${Date.now()}`);
  await expect(visitor.locator(".empty")).toContainText("لتتابع الإعلانات الجديدة");
  await visitor.getByRole("link", { name: "احفظ هذا البحث" }).click();
  await enter(visitor);
  await visitor.waitForURL((url) => url.pathname === "/search");
  await expect(visitor.getByText("تم حفظ البحث")).toBeVisible();
  await visitor.getByRole("button", { name: "نبّهني بالبريد" }).click();
  await expect(visitor.getByText("فُعّل التنبيه")).toBeVisible();
  await expect(visitor.getByRole("button", { name: "التنبيه مفعّل" })).toHaveCount(1);

  // The link in an alert stops them without a sign-in, and only when asked (ADR-0291).
  const cookies = await context.cookies();
  const link = stopLink(cookies.find((cookie) => cookie.name === "diyarak_session").value);
  await context.clearCookies();
  await visitor.goto(`/api${link}`);
  await visitor.waitForURL((url) => url.pathname === "/alerts/stop");
  const state = async () => {
    const page = await context.newPage();
    await context.addCookies(cookies);
    await page.goto("/my/searches");
    const pressed = await page.locator(".saved-search button[aria-pressed]").getAttribute("aria-pressed");
    await page.close();
    await context.clearCookies();
    return pressed;
  };
  expect(await state()).toBe("true");
  await visitor.getByRole("button", { name: "أوقف التنبيهات" }).click();
  await expect(visitor.getByRole("status").filter({ hasText: "أوقفنا تنبيهات" })).toBeVisible();
  expect(await state()).toBe("false");
  await visitor.goto(link.slice(0, -1));
  await visitor.getByRole("button", { name: "أوقف التنبيهات" }).click();
  await expect(visitor.locator("form [role=alert]")).toContainText("الرابط ناقص");
  await context.close();
});

test("whoever goes back at once from a pressed link stays there", async ({ page }) => {
  await page.setViewportSize({ width: 1200, height: 800 });
  await page.goto("/faq");
  await page.getByRole("navigation", { name: "التنقل الرئيسي" }).getByRole("link", { name: "أسعار" }).click();
  await page.waitForURL("**/prices");
  await page.goBack();
  await page.waitForURL("**/faq");
  // Longer than the page of a pressed link may take to appear (ADR-0165).
  await page.waitForTimeout(3_500);
  expect(new URL(page.url()).pathname).toBe("/faq");
});
