const { test, expect, signIn, ready, openNewListing, fillListing, save, newPhone, accessible } = require("./helpers.cjs");

test("an administrator makes somebody a moderator, and ends it", async ({ page, browser }) => {
  test.setTimeout(80_000);
  await signIn(page, process.env.EIGHTH_MODERATOR_PHONE, "/admin");
  await page.getByRole("link", { name: "المشرفون" }).click();
  await page.waitForURL("**/admin/moderators");
  await accessible(page);
  const add = page.locator("form", { has: page.locator("[name=phone]") });
  await ready(add);
  const phone = newPhone();
  const local = phone.replace("+963", "0");
  await add.locator("[name=phone]").fill(local);
  await add.getByRole("button", { name: "إضافة" }).click();
  await expect(page.getByText("لم يسجّل أحد الدخول إلى ديارك بهذا الرقم بعد", { exact: false })).toBeVisible();

  const helper = await (await browser.newContext()).newPage();
  await signIn(helper, phone);
  await helper.goto("/admin");
  await expect(helper.getByText("هذه الصفحة مخصصة لفريق المراجعة فقط.")).toBeVisible();
  await add.locator("[name=phone]").fill(local);
  await add.getByRole("button", { name: "إضافة" }).click();
  await expect(page.getByText("أُضيف المشرف", { exact: false })).toBeVisible();
  await helper.goto("/admin");
  await expect(helper.getByRole("heading", { name: "مراجعة الإعلانات" })).toBeVisible();
  // Moderators choose no others.
  await helper.goto("/admin/moderators");
  await expect(helper.getByText("إدارة المشرفين لمديري المنصة فقط.")).toBeVisible();

  const added = page.locator("li.moderation-item", { hasText: phone });
  await ready(added.locator("form"));
  await added.locator("[name=confirm]").check();
  await added.getByRole("button", { name: "إزالة" }).click();
  await expect(page.getByText("أُزيل المشرف", { exact: false })).toBeVisible();
  await expect(added).toHaveCount(0);
  await helper.goto("/admin");
  await expect(helper.getByText("هذه الصفحة مخصصة لفريق المراجعة فقط.")).toBeVisible();
  await helper.context().close();
});

test("a moderator refuses a payment, dismisses reports and revokes a package", async ({ page, browser }) => {
  test.setTimeout(120_000);
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  const headline = `للوحة ${digits}`;
  await openNewListing(page);
  await fillListing(page, headline);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const manage = new URL(page.url()).pathname;
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();
  const payment = page.locator("form", { has: page.locator("[name=reference]") });
  await ready(payment);
  await page.getByText("اختر المدة وطريقة الدفع").click();
  await payment.locator("[name=reference]").fill(`TX${digits}`);
  await payment.locator("button").click();
  await expect(page.getByText("تم إرسال طلب التمييز")).toBeFocused();
  const visitor = await (await browser.newContext()).newPage();
  await visitor.goto(manage.replace("/my", ""));
  const report = visitor.locator("details.report");
  await ready(report.locator("form"));
  await report.locator("summary").click();
  await report.locator("[name=reason]").selectOption("IncorrectInformation");
  await report.locator("button").click();
  await expect(visitor.getByText("وصل بلاغك")).toBeFocused();

  await page.goto("/my/agency");
  const agency = page.locator("form", { has: page.locator("[name=city]") });
  await ready(agency);
  await agency.locator("[name=name]").fill(`مكتب ${digits}`);
  await agency.locator("[name=city]").fill("حلب");
  await agency.locator("button[type=submit]").click();
  await expect(page.getByText("تم حفظ", { exact: false })).toBeVisible();

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.NINTH_MODERATOR_PHONE, "/admin");
  const item = (text) => moderator.locator("li.moderation-item, li.my-item", { hasText: text });
  const order = item(`TX${digits}`);
  await ready(order.locator("form").last());
  await order.locator("[name=note]").fill("لم يصل المبلغ");
  await order.getByRole("button", { name: "رفض" }).click();
  await expect(order).toHaveCount(0);
  await page.goto(manage);
  await expect(page.getByText("لم يصل المبلغ")).toBeVisible();

  await item(headline).getByRole("button", { name: "رفض البلاغات" }).click();
  await expect(item(headline)).toHaveCount(0);
  expect((await visitor.reload()).status()).toBe(200);

  await moderator.goto(`/admin/agencies?q=${digits}`);
  await moderator.getByRole("link", { name: `مكتب ${digits}` }).click();
  const add = moderator.locator(".package-form");
  await ready(add);
  await add.locator("[name=listingQuota]").fill("40");
  await add.locator("button").click();
  await expect(moderator.locator(".agency-quota")).toContainText("40 إعلان نشط");
  await page.goto("/my");
  await expect(page.locator(".quota-bar")).toContainText("باقة 40 إعلان");
  const added = moderator.locator("li.moderation-item");
  await ready(added.locator("form"));
  await added.locator("[name=confirm]").check();
  await added.getByRole("button", { name: "إلغاء الباقة" }).click();
  await expect(moderator.locator(".agency-quota")).toContainText("الحصة المجانية");
  await page.reload();
  await expect(page.locator(".quota-bar")).toContainText("الباقة المجانية");
  await moderator.context().close();
  await visitor.context().close();
});

test("somebody signs out another device, which then has to sign in", async ({ page, browser }) => {
  const phone = await signIn(page);
  const other = await (await browser.newContext()).newPage();
  await signIn(other, phone);

  await page.goto("/my/settings");
  const device = page.locator(".device-item");
  await expect(device).toHaveCount(2);
  await ready(page.locator(".device-sign-out"));
  await page.locator(".device-sign-out button").click();
  await expect(device).toHaveCount(1);
  await expect(device).toContainText("هذا الجهاز");
  await other.goto("/my");
  await expect(other).toHaveURL(/\/login\?/);
  await page.reload();
  await expect(page.getByRole("heading", { name: "الإعدادات" })).toBeVisible();
  await other.context().close();
});
