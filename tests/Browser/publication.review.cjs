const { test, expect, signIn, ready, openNewListing, fillListing, save } = require("./helpers.cjs");

// Moderation:ReviewBeforePublication is NewPublishers here, as recommended for the launch (ADR-0108, ADR-0259).

test("a first listing waits for a moderator, is refused, corrected, approved, and changed later", async ({ page, browser }) => {
  test.setTimeout(100_000);
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  const headline = `أول إعلان ${digits}`;
  await openNewListing(page);
  await fillListing(page, headline);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const manage = new URL(page.url()).pathname;
  const open = manage.replace("/my", "");
  const visitor = await (await browser.newContext()).newPage();
  const send = page.getByRole("button", { name: "إرسال للمراجعة" });
  await send.click();
  await expect(page.getByRole("heading", { name: "بانتظار موافقة الإدارة" })).toBeVisible();
  expect((await visitor.goto(open)).status()).toBe(404);

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.MODERATOR_PHONE, "/admin");
  const item = moderator.locator("li.moderation-item, li.my-item", { hasText: headline });
  const refuse = item.locator("form", { hasText: "رفض النشر" });
  await ready(refuse);
  await refuse.locator("[name=note]").fill("أضف عنواناً أوضح");
  await refuse.getByRole("button").click();
  await expect(item).toHaveCount(0);

  await page.reload();
  await expect(page.getByRole("heading", { name: "لم توافق الإدارة على نشر هذا الإعلان" })).toBeVisible();
  await expect(page.getByText("أضف عنواناً أوضح")).toBeVisible();
  const edit = page.locator("form.listing-form", { has: page.locator("[name=headline]") });
  const rename = async (name) => {
    await ready(edit);
    await edit.locator("[name=headline]").fill(name);
    await edit.locator("button[type=submit]").click();
    // The message of an earlier change may still be there.
    await expect(page.getByRole("heading", { level: 1 })).toHaveText(name);
  };
  await rename(`${headline} في حلب`);
  await send.click();
  await expect(page.getByRole("heading", { name: "بانتظار موافقة الإدارة" })).toBeVisible();

  await moderator.reload();
  await ready(item.locator("form").first());
  await item.getByRole("button", { name: "موافقة ونشر" }).click();
  await expect(item).toHaveCount(0);
  expect((await visitor.goto(open)).status()).toBe(200);
  await expect(visitor.getByRole("heading", { name: `${headline} في حلب` })).toBeVisible();

  // What changes afterwards is public at once, and a moderator sees it (ADR-0204).
  await page.reload();
  await rename(`${headline} شيء آخر`);
  await moderator.reload();
  const changed = moderator.locator("li.panel", { hasText: `${headline} شيء آخر` });
  await expect(changed).toContainText(`العنوان السابق: ${headline} في حلب`);
  await ready(changed.locator("form"));
  await changed.getByRole("button", { name: "قبول التعديلات" }).click();
  await expect(changed).toHaveCount(0);
  await visitor.reload();
  await expect(visitor.getByRole("heading", { name: `${headline} شيء آخر` })).toBeVisible();

  // Somebody whose listing was approved does not wait again.
  await openNewListing(page);
  await fillListing(page, `ثاني إعلان ${digits}`);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  await moderator.context().close();
  await visitor.context().close();
});

test("the profile of a contractor and the name of an agency wait too", async ({ page, browser }) => {
  test.setTimeout(100_000);
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  await page.goto("/my/contractor");
  const profile = page.locator("form", { has: page.locator("[name=specialty]") });
  await ready(profile);
  await profile.locator("[name=name]").fill(`مقاول ${digits}`);
  await profile.locator("[name=governorate]").selectOption("Aleppo");
  await profile.locator("[name=phone]").fill(phone);
  await profile.locator("button[type=submit]").click();
  const send = page.getByRole("button", { name: "إرسال للمراجعة" });
  await ready(page.locator("form", { has: send }));
  await send.click();
  await expect(page.getByRole("button", { name: "سحب من المراجعة" })).toBeVisible();

  await page.goto("/my/agency");
  const agency = page.locator("form", { has: page.locator("[name=city]") });
  await ready(agency);
  await agency.locator("[name=name]").fill(`مكتب ${digits}`);
  await agency.locator("[name=city]").fill("حلب");
  await agency.locator("button[type=submit]").click();
  await expect(page.getByText("تم حفظ", { exact: false })).toBeVisible();

  const visitor = await (await browser.newContext()).newPage();
  await visitor.goto(`/contractors?q=${digits}`);
  await expect(visitor.getByRole("link", { name: `مقاول ${digits}` })).toHaveCount(0);

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.SECOND_MODERATOR_PHONE, "/admin");
  await moderator.getByRole("link", { name: /المقاولون · تنتظر قرارك/ }).click();
  const contractor = moderator.locator("li.moderation-item", { hasText: `مقاول ${digits}` });
  await ready(contractor.locator("form").first());
  await contractor.locator("button[value=approve]").click();
  await expect(contractor.getByRole("button", { name: "إيقاف الملف" })).toBeVisible();
  await visitor.reload();
  await expect(visitor.getByRole("link", { name: `مقاول ${digits}` }).first()).toBeVisible();

  await moderator.goto("/admin");
  await moderator.getByRole("link", { name: /مراجعة المكاتب · تنتظر قرارك/ }).click();
  const office = moderator.locator("li.moderation-item", { hasText: `مكتب ${digits}` });
  await ready(office.locator("form").first());
  await office.getByRole("button", { name: "الموافقة على الاسم" }).click();
  await expect(office.getByRole("button", { name: "الموافقة على الاسم" })).toHaveCount(0);
  await page.reload();
  const address = await page.getByRole("link", { name: /صفحة|الصفحة/ }).evaluateAll((links) => links.map((link) => link.getAttribute("href")).find((href) => /^\/agencies\/[0-9a-f]/.test(href)));
  expect(address).toBeTruthy();
  expect((await visitor.goto(address)).status()).toBe(200);
  await moderator.context().close();
  await visitor.context().close();
});

test("a project waits too, is refused, corrected, approved, and changed later", async ({ page, browser }) => {
  test.setTimeout(100_000);
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  await page.goto("/my/agency");
  const agency = page.locator("form", { has: page.locator("[name=city]") });
  await ready(agency);
  await agency.locator("[name=name]").fill(`مطوّر ${digits}`);
  await agency.locator("[name=city]").fill("حلب");
  await agency.locator("button[type=submit]").click();
  await expect(page.getByText("تم حفظ", { exact: false })).toBeVisible();

  await page.goto("/my/projects");
  const form = page.locator(".new-project form");
  await ready(form);
  await form.locator("[name=name]").fill(`أبراج ${digits}`);
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=district]").fill("الفرقان");
  await form.locator("[name=totalUnits]").fill("12");
  await form.locator("button[type=submit]").click();
  const own = page.locator(".my-list > li", { hasText: `أبراج ${digits}` });
  const send = own.getByRole("button", { name: "إرسال للمراجعة" });
  const withdraw = own.getByRole("button", { name: "سحب من المراجعة" });
  await send.click();
  await expect(withdraw).toBeVisible();

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.THIRD_MODERATOR_PHONE, "/admin/agencies/reports");
  const office = moderator.locator("li.moderation-item", { hasText: `مطوّر ${digits}` });
  await ready(office.locator("form").first());
  await office.getByRole("button", { name: "الموافقة على الاسم" }).click();
  await expect(office.getByRole("button", { name: "الموافقة على الاسم" })).toHaveCount(0);
  await moderator.goto("/admin/projects");
  const item = moderator.locator("li.moderation-item", { hasText: `أبراج ${digits}` });
  const refuse = item.locator("form", { hasText: "رفض النشر" });
  await ready(refuse);
  await refuse.locator("[name=note]").fill("أضف وصفاً للمشروع");
  await refuse.getByRole("button").click();
  await expect(item).toHaveCount(0);

  await page.goto("/my/projects");
  await expect(own.getByText("السبب: أضف وصفاً للمشروع")).toBeVisible();
  const edit = own.locator("form", { has: page.locator("[name=description]") });
  const describe = async (text) => {
    await own.getByText("تعديل المشروع", { exact: true }).click();
    await ready(edit);
    await edit.locator("[name=description]").fill(text);
    await edit.locator("button[type=submit]").click();
    await expect(edit.getByText("تم حفظ التعديلات")).toBeVisible();
  };
  await describe("برجان قرب الحديقة العامة.");
  await send.click();
  await expect(withdraw).toBeVisible();
  const visitor = await (await browser.newContext()).newPage();
  await visitor.goto("/projects");
  await expect(visitor.locator(".project-card", { hasText: digits })).toHaveCount(0);

  await moderator.reload();
  await expect(item).toContainText("برجان قرب الحديقة العامة.");
  await ready(item.locator("form").first());
  await item.getByRole("button", { name: "الموافقة والنشر" }).click();
  await expect(item.getByRole("button", { name: "إيقاف المشروع" })).toBeVisible();
  await visitor.reload();
  await visitor.locator("a.project-card", { hasText: digits }).first().click();
  await expect(visitor.getByRole("heading", { level: 1, name: `أبراج ${digits}` })).toBeVisible();

  // What changes afterwards is public at once, and a moderator sees it (ADR-0208).
  await page.goto("/my/projects");
  await describe("ثلاثة أبراج.");
  await visitor.reload();
  await expect(visitor.getByText("ثلاثة أبراج.")).toBeVisible();
  await moderator.reload();
  const accept = item.getByRole("button", { name: "قبول التعديلات" });
  await ready(item.locator("form", { hasText: "قبول التعديلات" }));
  await accept.click();
  await expect(accept).toHaveCount(0);
  await moderator.context().close();
  await visitor.context().close();
});
