const { test, expect, newPhone, emailOf, ready, codeFor, enter, signIn, openNewListing, fillListing, save, accessible } = require("./helpers.cjs");

const send = (page) => page.getByRole("button", { name: "إرسال الرمز", exact: true }).click();

test("somebody who comes back from their mail goes on with the code, also after a wrong address", async ({ page }) => {
  const [wrong, email] = [newPhone(), newPhone()].map(emailOf);
  await page.goto("/login?next=/my/new");
  await ready(page.locator("main form"));
  await page.fill("[name=email]", wrong);
  await send(page);
  await page.getByRole("button", { name: "تغيير البريد" }).click();
  await expect(page.locator("input[type=email]")).toHaveValue(wrong);
  await page.fill("input[type=email]", email);
  await send(page);
  await expect(page.locator("main form")).toContainText(email);

  // A phone short of memory loads the page again when somebody comes back to it.
  await page.reload();
  await ready(page.locator("main form"));
  await expect(page.locator("main form")).toContainText(email);
  await page.fill("[name=code]", `رمز التحقق في ديارك: ${await codeFor(email)}\nلا تشارك هذا الرمز مع أحد.`);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await page.waitForURL((url) => url.pathname === "/my/new");

  expect((await page.context().cookies()).map((cookie) => cookie.name)).not.toContain("diyarak_code_email");
});

test("signing in leads back to the page, and finishes the save that a session which had ended stopped", async ({ browser, page }) => {
  const search = `/search?governorate=Aleppo&q=${Date.now()}`;
  const isSearch = (url) => url.pathname + url.search === search;
  await page.setViewportSize({ width: 1200, height: 800 });
  await page.goto(search);
  await page.locator(".header-account").getByRole("link", { name: "تسجيل الدخول" }).click();
  await page.waitForURL((url) => url.pathname === "/login");
  await enter(page);
  await page.waitForURL(isSearch);
  await expect(page.getByRole("button", { name: "احفظ هذا البحث" })).toBeVisible();

  // The person signs out of every device on another one.
  const other = await browser.newContext({ ignoreHTTPSErrors: true });
  await other.addCookies(await page.context().cookies());
  const settings = await other.newPage();
  await settings.goto("/my/settings");
  await settings.getByRole("button", { name: "الخروج من كل الأجهزة" }).click();
  await settings.waitForURL((url) => url.searchParams.get("signedOut") === "all");
  await other.close();

  await page.getByRole("button", { name: "احفظ هذا البحث" }).click();
  await expect(page.getByText("انتهت الجلسة")).toBeVisible();
  await enter(page);
  await page.waitForURL(isSearch);
  await expect(page.getByText("تم حفظ البحث")).toBeVisible();
  await page.reload();
  await expect(page.getByRole("button", { name: "احفظ هذا البحث" })).toBeVisible();
});

test("the bell tells of new listings of a saved search until they are seen", async ({ page }) => {
  const word = `جرس${Date.now()}`;
  await signIn(page);
  await page.goto(`/search?q=${word}`);
  await page.getByRole("button", { name: "احفظ هذا البحث" }).click();
  await expect(page.getByText("تم حفظ البحث")).toBeVisible();
  await page.goto("/my");
  await expect(page.getByRole("button", { name: "الإشعارات", exact: true })).toBeVisible();

  await openNewListing(page);
  await fillListing(page, `شقة ${word}`);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();
  // Every page says so in its header, also behind the button of a phone's menu (ADR-0277).
  await page.evaluate(() => sessionStorage.removeItem("diyarak_notifications"));
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto("/prices");
  await expect(page.locator(".site-header").getByRole("link", { name: "إعلاناتي (إشعارات جديدة: 1)" })).toBeVisible();
  // The pages after it know already.
  const asked = [];
  page.on("request", (request) => { if (request.url().endsWith("/api/notifications")) asked.push(request.url()); });
  await page.setViewportSize({ width: 390, height: 800 });
  await page.getByRole("button", { name: "فتح القائمة (إشعارات جديدة: 1)" }).click();
  await accessible(page);
  await page.getByRole("link", { name: "مكاتب", exact: true }).click();
  await page.waitForURL("**/agencies");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  await page.goto("/faq");
  await expect(page.getByRole("button", { name: "فتح القائمة (إشعارات جديدة: 1)" })).toBeVisible();
  expect(asked).toEqual([]);
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto("/my");
  await page.getByRole("button", { name: "الإشعارات (1 جديدة)" }).click();
  await expect(page.locator(".site-header").getByRole("link", { name: "إعلاناتي", exact: true })).toBeVisible();
  // On a phone the list stays on the screen.
  await page.setViewportSize({ width: 320, height: 700 });
  const list = page.getByRole("region", { name: "الإشعارات" });
  await expect(list.locator(".notification-item.read")).toHaveCount(0);
  const { left, right } = await list.evaluate((element) => element.getBoundingClientRect().toJSON());
  expect(left).toBeGreaterThanOrEqual(0);
  expect(right).toBeLessThanOrEqual(320);
  await page.getByRole("link", { name: "إعلانات جديدة: 1" }).click();
  await page.waitForURL("**/my/searches");
  // Read already, on this device.
  await page.goto("/my");
  await expect(page.getByRole("button", { name: "الإشعارات", exact: true })).toBeVisible();
});

test("a visitor whose network has asked for too many numbers gets this one by signing in", async ({ browser, page }) => {
  const phone = await signIn(page);
  await openNewListing(page);
  await fillListing(page, `شقة برقم ${Date.now()}`);
  await save(page);
  await page.waitForURL(/\/my\/listings\/[0-9a-f-]{36}/);
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByRole("link", { name: "عرض الصفحة العامة" })).toBeVisible();
  const listing = `/listings/${page.url().match(/[0-9a-f-]{36}/)[0]}`;

  const context = await browser.newContext({ ignoreHTTPSErrors: true });
  const visitor = await context.newPage();
  let asked = 0;
  await visitor.route("**/api/contact/*", async (route) => {
    asked += 1;
    const signedIn = (await context.cookies()).some((cookie) => cookie.name === "diyarak_refresh");
    return signedIn ? route.continue() : route.fulfill({ status: 429, json: { error: "rate_limited", signedIn } });
  });
  await visitor.goto(listing);
  await visitor.getByRole("button", { name: "إظهار رقم التواصل" }).first().click();
  await visitor.getByRole("link", { name: "سجّل الدخول لإظهار الرقم" }).click();
  await visitor.waitForURL((url) => url.pathname === "/login");
  await enter(visitor);
  await visitor.waitForURL((url) => url.pathname === listing);
  await expect(visitor.locator(`a[href="tel:${phone}"]:visible`)).toBeVisible();
  expect(asked).toBe(2);
  await context.close();
});

test("an address that looks mistyped is asked about before a code is sent", async ({ page }) => {
  const name = `slip${Date.now()}`;
  await page.goto("/login");
  await ready(page.locator("main form"));
  await page.fill("[name=email]", `${name}@gmial.com`);
  await page.getByRole("button", { name: "إرسال الرمز" }).click();
  await expect(page.locator("main [role=alert]")).toContainText(`${name}@gmail.com`);
  await expect(page.locator("[name=email]")).toHaveValue(`${name}@gmial.com`);

  await page.getByRole("button", { name: "نعم، أرسله" }).click();
  await expect(page.locator("[name=code]")).toBeVisible();
  await expect(page.locator("main form")).toContainText(`${name}@gmail.com`);
});
