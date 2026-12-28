const { test, expect, newPhone, ready, codeFor } = require("./helpers.cjs");

const send = (page) => page.getByRole("button", { name: "إرسال الرمز", exact: true }).click();

test("somebody who comes back from their messages goes on with the code, also after a wrong number", async ({ page }) => {
  const [wrong, phone] = [newPhone(), newPhone()];
  await page.goto("/login?next=/my/new");
  await ready(page.locator("main form"));
  await page.fill("[name=phone]", wrong);
  await send(page);
  await page.getByRole("button", { name: "تغيير الرقم" }).click();
  await expect(page.locator("input[type=tel]")).toHaveValue(wrong);
  await page.fill("input[type=tel]", phone);
  await send(page);
  await expect(page.locator("main form")).toContainText(phone);

  // A phone short of memory loads the page again when somebody comes back to it.
  await page.reload();
  await ready(page.locator("main form"));
  await expect(page.locator("main form")).toContainText(phone);
  await page.fill("[name=code]", `رمز التحقق في ديارك: ${await codeFor(phone)}\nلا تشارك هذا الرمز مع أحد.`);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await page.waitForURL((url) => url.pathname === "/my/new");

  expect((await page.context().cookies()).map((cookie) => cookie.name)).not.toContain("diyarak_code_phone");
});

/** Fills in the sign-in page that is open. */
async function enter(page, phone) {
  await ready(page.locator("main form"));
  await page.fill("[name=phone]", phone);
  await send(page);
  await page.fill("[name=code]", await codeFor(phone));
  await page.getByRole("button", { name: "دخول", exact: true }).click();
}

test("signing in leads back to the page, and finishes the save that a session which had ended stopped", async ({ browser, page }) => {
  const search = `/search?governorate=Aleppo&q=${Date.now()}`;
  const isSearch = (url) => url.pathname + url.search === search;
  await page.setViewportSize({ width: 1200, height: 800 });
  await page.goto(search);
  await page.locator(".header-account").getByRole("link", { name: "تسجيل الدخول" }).click();
  await page.waitForURL((url) => url.pathname === "/login");
  await enter(page, newPhone());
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
  await enter(page, newPhone());
  await page.waitForURL(isSearch);
  await expect(page.getByText("تم حفظ البحث")).toBeVisible();
  await page.reload();
  await expect(page.getByRole("button", { name: "احفظ هذا البحث" })).toBeVisible();
});
