const { test, expect, signIn, openNewListing, fillListing, save, ready } = require("./helpers.cjs");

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
  // Now and then WebKit does not find the button here. The report shows only the first page, so say what this one holds.
  await notes.click().catch(async (error) => {
    const state = await visitor.evaluate(() => ({
      address: location.href,
      ready: document.readyState,
      visibility: document.visibilityState,
      waiting: document.querySelectorAll("[hidden][id^='S:'], template[id^='B:']").length,
      html: document.documentElement.outerHTML.length,
      text: document.body?.innerText.slice(0, 600),
    }));
    throw new Error(`${error.message}\n${JSON.stringify(state, null, 2)}`);
  });
  arrive();
  await expect(visitor.locator(".listing-notes textarea")).toHaveValue("اتصل مساءً");
  await visitor.waitForTimeout(300);
  await expect(visitor.locator(".listing-notes textarea")).toBeVisible();
  await visitor.context().close();
});

test("a page that comes to life does not move away under the finger", async ({ page }) => {
  // So low that the photos and the button are not on the screen together.
  await page.setViewportSize({ width: 390, height: 300 });
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "نشر فور رفع الصور");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const path = new URL(page.url()).pathname;
  const publish = page.getByRole("button", { name: "نشر الإعلان" });

  // Nobody touched it: it shows the photos.
  await page.goto("/my");
  let arrive = await openEarly(page, `${path}#photos`);
  await expect(publish).toBeVisible();
  arrive();
  await expect(page.locator("#photos")).toBeFocused();

  // The finger is on the button when the scripts run.
  await page.goto("/my");
  arrive = await openEarly(page, `${path}#photos`);
  await publish.scrollIntoViewIfNeeded();
  await publish.hover();
  await page.mouse.down();
  arrive();
  await ready(page.locator("form.publish"));
  await page.waitForTimeout(300);
  await page.mouse.up();
  await expect(page.locator(".status-published")).toBeVisible();
});

test("the text of a page appears before its scripts, also when the browser draws no frame", async ({ page, browser }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "نص بلا إطار");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const path = new URL(page.url()).pathname.replace("/my/", "/");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  const visitor = await (await browser.newContext()).newPage();
  await visitor.addInitScript(() => {
    window.requestAnimationFrame = () => 0;
  });
  const arrive = await openEarly(visitor, path);
  await expect(visitor.getByRole("heading", { level: 1, name: "نص بلا إطار" })).toBeVisible({ timeout: 5000 });
  arrive();
  await visitor.context().close();
});

test("the form for a listing follows what was chosen before its scripts arrived", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  for (const [mode, category] of [["عند الاتصال", "Plot"], ["سعر محدد", "Apartment"]]) {
    const arrive = await openEarly(page, "/my/new");
    const chosen = page.locator("[name=category]");
    await page.selectOption("[name=transactionIntent]", "Rent");
    await chosen.selectOption(category);
    await page.getByText(mode, { exact: true }).click();
    arrive();
    await ready(page.locator("form.listing-form"));

    // Without this React shows the fields for no choice at all.
    await expect(page.locator("[name=bedroomCount]")).toBeVisible({ visible: category === "Apartment" });
    await expect(page.locator("[name=rentPeriod]")).toBeVisible({ visible: category === "Apartment" });
    await expect(page.locator("[name=priceAmount]")).toBeVisible({ visible: category === "Apartment" });

    // Another choice draws the form again, which must not take the early ones back.
    await page.selectOption("[name=transactionIntent]", "Sell");
    await expect(chosen).toHaveValue(category);
    await expect(page.locator("[name=priceMode]:checked")).toHaveValue(category === "Plot" ? "onRequest" : "known");
    await page.getByRole("button", { name: "حفظ كمسودة والمتابعة لإضافة الصور" }).click();
    await expect(page.getByText("أدخل المدينة.")).toBeVisible();
    await expect(page.getByText("اختر نوع العقار.")).toHaveCount(0);
    await page.evaluate(() => sessionStorage.clear());
  }
});

test("the calculators count with what was typed before their scripts arrived", async ({ page }) => {
  const arrive = await openEarly(page, "/tools/mortgage");
  await page.locator("input[inputmode=numeric]").fill("abc");
  arrive();
  await expect(page.getByText("أدخل المبلغ بالأرقام، مثل 50000.")).toBeVisible();
  await page.locator("input[inputmode=numeric]").fill("60000");
  await expect(page.getByText("أدخل المبلغ بالأرقام، مثل 50000.")).toHaveCount(0);
});

test("a photo chosen before React has started is uploaded (ADR-0316)", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "صورة قبل الأوان");
  await save(page);
  await page.waitForURL((url) => /^\/my\/listings\/[0-9a-f-]{36}$/.test(url.pathname));
  const photo = await page.screenshot();

  // On a slow line the button is there long before the scripts are.
  let arrive;
  const chosen = new Promise((resolve) => (arrive = resolve));
  await page.route((url) => url.pathname.startsWith("/_next/static/") && url.pathname.endsWith(".js"), async (route) => {
    await chosen;
    await route.fallback();
  });
  await page.goto(page.url(), { waitUntil: "commit" });
  await page.locator("input[type=file]").setInputFiles({ name: "home.png", mimeType: "image/png", buffer: photo });
  arrive();
  await expect(page.locator("#photos img")).toHaveCount(1, { timeout: 20_000 });
});

test("a report that was sent before the page was ready arrives, and its text stays out of the address (ADR-0317)", async ({ page, browser }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "بلاغ قبل الأوان");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const path = new URL(page.url()).pathname.replace("/my/", "/");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  const visitor = await (await browser.newContext()).newPage();
  const sent = [];
  visitor.on("request", (request) => request.url().includes("/api/report/") && sent.push(request.postDataJSON()));
  const arrive = await openEarly(visitor, path);
  await visitor.getByText("الإبلاغ عن هذا الإعلان").click();
  await visitor.locator(".report-form [name=reason]").selectOption({ index: 1 });
  await visitor.locator(".report-form [name=comment]").fill("الصور ليست لهذا البيت");
  const button = visitor.locator(".report-form [type=submit]");
  await button.click();
  await button.click();
  await expect(visitor.locator(".report-form")).toHaveAttribute("aria-busy", "true");
  arrive();
  await expect(visitor.getByText("شكراً، وصل بلاغك")).toBeVisible();
  expect(sent.map((report) => report.comment)).toEqual(["الصور ليست لهذا البيت"]);
  expect(new URL(visitor.url()).search).toBe("");
  await visitor.context().close();
});

test("all drafts are chosen although the button was pressed before the page was ready (ADR-0317)", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "مسودة للاختيار");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const arrive = await openEarly(page, "/my");
  await page.getByRole("button", { name: /اختر كل مسودات الصفحة/ }).click();
  arrive();
  await expect(page.locator("[name=draft]")).toBeChecked();
});

test("a contractor is rated with the star that was chosen before the page was ready (ADR-0317)", async ({ page, browser }) => {
  test.setTimeout(80_000);
  const phone = await signIn(page);
  await page.goto("/my/contractor");
  const form = page.locator("form", { has: page.locator("[name=specialty]") });
  await ready(form);
  await form.locator("[name=name]").fill(`كهربائي ${phone.slice(-7)}`);
  await form.locator("[name=specialty]").selectOption("Electrical");
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=phone]").fill(phone);
  await form.locator("button[type=submit]").click();
  const publish = page.locator("form", { hasText: "انشر ملفك" });
  await ready(publish);
  await publish.getByRole("button").click();
  const path = await page.getByRole("link", { name: "عرض صفحتك العامة" }).getAttribute("href");

  const customer = await (await browser.newContext()).newPage();
  await signIn(customer);
  const arrive = await openEarly(customer, path);
  const review = customer.locator(".review-form");
  await review.getByRole("radio", { name: "4 نجوم" }).check({ force: true });
  arrive();
  await expect(review.locator(".star.filled")).toHaveCount(4);
  await review.getByRole("button", { name: "أرسل التقييم" }).click();
  await expect(customer.getByText("تم إرسال تقييمك")).toBeVisible();
  await customer.context().close();
});
