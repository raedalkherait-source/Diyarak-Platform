const { test, expect, signIn, newPhone, emailOf, ready, openNewListing, fillListing, save, accessible } = require("./helpers.cjs");

test("a moderator stops everything of an account, and its owner neither publishes nor comes back unseen (ADR-0310, ADR-0311)", async ({ page, browser }) => {
  test.setTimeout(120_000);
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  const publish = async (headline) => {
    await openNewListing(page);
    await fillListing(page, headline);
    await save(page);
    await page.waitForURL("**/my/listings/*");
    await page.getByRole("button", { name: "نشر الإعلان" }).click();
  };
  await publish(`أول ${digits}`);
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();
  const listing = new URL(page.url()).pathname.replace("/my", "");

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.ELEVENTH_MODERATOR_EMAIL, "/admin");
  await moderator.goto(`/admin${listing}`);
  await moderator.getByRole("link", { name: "كل ما نشره المعلن" }).click();
  await moderator.waitForURL("**/admin/publishers/*");
  await expect(moderator.getByText("إعلانات منشورة أو متوقفة مؤقتاً، عددها 1", { exact: false })).toBeVisible();
  await accessible(moderator);
  const decision = moderator.locator("form", { has: moderator.locator("[name=note]") });
  await ready(decision);
  await decision.locator("[name=note]").fill("إعلانات احتيالية");
  await decision.getByRole("button", { name: "إيقاف النشر وإخفاء كل ما سبق" }).click();
  await expect(moderator.getByText("أُوقف النشر من الحساب", { exact: false })).toBeVisible();
  await accessible(moderator);

  await page.goto("/my");
  await expect(page.getByText("السبب: إعلانات احتيالية")).toBeVisible();
  await accessible(page);
  await publish(`ثان ${digits}`);
  await expect(page.getByText("أوقفت الإدارة النشر من حسابك. السبب في صفحة «إعلاناتي».")).toBeVisible();

  // Somebody with the same number and another address waits, and is somebody else after all.
  const back = await (await browser.newContext()).newPage();
  const other = emailOf(newPhone());
  await signIn(back, other);
  await openNewListing(back);
  await fillListing(back, `عاد ${digits}`);
  await back.fill("[name=contactPhone]", `0${phone.slice(4)}`);
  await save(back);
  await back.waitForURL("**/my/listings/*");
  await back.getByRole("button", { name: "إرسال للمراجعة" }).click();
  await expect(back.getByText("بانتظار موافقة الإدارة").first()).toBeVisible();
  await moderator.goto(`/admin${new URL(back.url()).pathname.replace("/my", "")}`);
  await expect(moderator.getByText("رقم هذا المعلن هو رقم حساب أوقفنا نشره", { exact: false })).toBeVisible();
  await moderator.goto("/admin");
  await expect(moderator.getByRole("link", { name: /حسابات أوقف نشرها · للنظر فيها/ })).toBeVisible();
  await moderator.goto("/admin/publishers");
  await accessible(moderator);
  await moderator.getByRole("link", { name: other }).click();
  await moderator.waitForURL("**/admin/publishers/*");
  await accessible(moderator);
  const clear = moderator.locator("form", { hasText: "هذا شخص آخر" });
  await ready(clear);
  await clear.getByRole("button").click();
  await expect(moderator.getByText("سُجّل أنه شخص آخر", { exact: false })).toBeVisible();
  await back.context().close();

  await moderator.goto("/admin/publishers");
  await expect(moderator.getByText(other)).toHaveCount(0);
  await expect(moderator.locator("li.moderation-item", { hasText: "إعلانات احتيالية" }).first()).toBeVisible();
  await moderator.goto("/admin/log");
  await expect(moderator.locator(".moderation-log-item", { hasText: "إيقاف النشر من حساب" }).first()).toContainText("إعلانات احتيالية");
  await moderator.goBack();
  await moderator.goto(`/admin${listing}`);
  const reinstate = moderator.locator("form", { hasText: "إعادة النشر" });
  await ready(reinstate);
  await reinstate.getByRole("button", { name: "إعادة النشر" }).click();
  await expect(moderator.getByText("اسمح له بالنشر أولاً", { exact: false })).toBeVisible();
  await moderator.getByRole("link", { name: "كل ما نشره المعلن" }).click();
  const allow = moderator.locator("form", { hasText: "السماح بالنشر من جديد" });
  await ready(allow);
  await allow.getByRole("button").click();
  await expect(moderator.getByText("يستطيع الحساب النشر من جديد", { exact: false })).toBeVisible();

  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();
  await moderator.context().close();
});
