const { test, expect, signIn, newPhone, emailOf, ready, openNewListing, fillListing, save, accessible } = require("./helpers.cjs");

/** A photo as it is and after another app. Unlike the photos of other tests, which run at the same time. */
async function photoTwice(browser) {
  const canvas = await (await browser.newContext({ viewport: { width: 800, height: 600 } })).newPage();
  await canvas.setContent(`<body style="margin:0;background:#999">${Array.from({ length: 8 }, () =>
    `<i style="position:absolute;left:${Math.random() * 600}px;top:${Math.random() * 400}px;width:${100 + Math.random() * 400}px;height:${100 + Math.random() * 300}px;background:hsl(${Math.random() * 360} 50% ${Math.random() * 100}%)"></i>`).join("")}`);
  const photos = [await canvas.screenshot({ type: "jpeg" }), await canvas.screenshot({ type: "jpeg", quality: 30 })];
  await canvas.context().close();
  return photos;
}

async function addPhoto(owner, buffer) {
  await owner.setInputFiles("input[type=file]", { name: "home.jpg", mimeType: "image/jpeg", buffer });
  await expect(owner.locator("#photos img")).toHaveCount(1, { timeout: 20_000 });
}

test("a moderator stops everything of an account, and its owner neither publishes nor comes back unseen (ADR-0310, ADR-0311, ADR-0321)", async ({ page, browser }) => {
  test.setTimeout(120_000);
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  const [home, copy] = await photoTwice(browser);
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
  await addPhoto(page, home);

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

  // Nor with other numbers and the same photo, which went through another app (ADR-0313).
  const again = await (await browser.newContext()).newPage();
  await signIn(again);
  await openNewListing(again);
  await fillListing(again, `صور ${digits}`);
  await save(again);
  await again.waitForURL("**/my/listings/*");
  await expect(again.getByRole("button", { name: "نشر الإعلان" })).toBeVisible();
  await addPhoto(again, copy);
  await again.getByRole("button", { name: "إرسال للمراجعة" }).click();
  await expect(again.getByText("بانتظار موافقة الإدارة").first()).toBeVisible();
  await moderator.goto("/admin");
  await expect(moderator.locator("#pending ~ ul li", { hasText: `صور ${digits}` })).toContainText("فيه صور كانت عند حساب موقوف");
  await moderator.getByRole("link", { name: `صور ${digits}` }).click();
  await expect(moderator.getByText("في هذا الإعلان صور كانت عند حساب أوقفنا نشره", { exact: false })).toBeVisible();
  await expect(moderator.locator("li", { hasText: `أول ${digits}` })).toContainText("صور متشابهة: 1 · حساب موقوف");
  await accessible(moderator);
  await again.context().close();

  await moderator.goto("/admin/publishers");
  await expect(moderator.getByText(other)).toHaveCount(0);
  await expect(moderator.locator("li.moderation-item", { hasText: "إعلانات احتيالية" }).first()).toBeVisible();
  await moderator.goto("/admin/log");
  // Another test may stop an account at the same moment.
  await expect(moderator.locator(".moderation-log-item", { hasText: "إيقاف النشر من حساب" }).filter({ hasText: "إعلانات احتيالية" }).first()).toBeVisible();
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

  // A stop by mistake gives back what it took (ADR-0321).
  const second = new URL(page.url()).pathname.replace("/my", "");
  await moderator.reload();
  await ready(decision);
  await decision.locator("[name=note]").fill("بالخطأ");
  await decision.getByRole("button", { name: "إيقاف النشر وإخفاء كل ما سبق" }).click();
  await expect(moderator.getByText("أُوقف النشر من الحساب", { exact: false })).toBeVisible();
  expect((await page.goto(second)).status()).toBe(404);
  const restore = moderator.locator("form", { hasText: "كان الإيقاف خطأً" });
  await expect(moderator.getByText("وعددها 1", { exact: false })).toBeVisible();
  await accessible(moderator);
  await ready(restore);
  await restore.getByRole("button").click();
  await expect(moderator.getByText("وعادت إعلاناته كما كانت قبل الإيقاف", { exact: false })).toBeVisible();
  await accessible(moderator);
  expect((await page.goto(second)).status()).toBe(200);
  await moderator.context().close();
});

test("an owner hears that the photos are in another listing, and those of one taken down wait (ADR-0319, ADR-0320)", async ({ page, browser }) => {
  test.setTimeout(120_000);
  const digits = (await signIn(page)).slice(-7);
  const [home, copy] = await photoTwice(browser);
  const draft = async (headline, photo) => {
    await openNewListing(page);
    await fillListing(page, headline);
    await save(page);
    await page.waitForURL("**/my/listings/*");
    await expect(page.getByRole("button", { name: "نشر الإعلان" })).toBeVisible();
    await addPhoto(page, photo);
    return new URL(page.url()).pathname;
  };
  const first = await draft(`الأصل ${digits}`, home);
  await expect(page.getByText("موجودة في إعلان آخر لك", { exact: false })).toHaveCount(0);
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();

  const second = await draft(`المكرر ${digits}`, copy);
  await expect(page.getByText("صور هذا الإعلان موجودة في إعلان آخر لك", { exact: false })).toBeVisible();
  await expect(page.getByRole("link", { name: `الأصل ${digits}` })).toHaveAttribute("href", first);
  await expect(page.getByRole("button", { name: "نشر الإعلان" })).toBeVisible();
  await accessible(page);

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.TWELFTH_MODERATOR_EMAIL, "/admin");
  await moderator.goto(first.replace("/my", "/admin"));
  const decision = moderator.locator("form.suspend-form");
  await ready(decision);
  await decision.locator("[name=note]").fill("السعر غير صحيح");
  await decision.getByRole("button", { name: "إيقاف الإعلان" }).click();
  await expect(moderator.getByText("سبب الإيقاف: السعر غير صحيح")).toBeVisible();

  await page.reload();
  await expect(page.getByText("صور من إعلان لك أوقفته الإدارة", { exact: false })).toBeVisible();
  await accessible(page);
  await page.getByRole("button", { name: "إرسال للمراجعة" }).click();
  await expect(page.getByText("بانتظار موافقة الإدارة").first()).toBeVisible();

  await moderator.goto("/admin");
  await expect(moderator.locator("#pending ~ ul li", { hasText: `المكرر ${digits}` })).toContainText("فيه صور إعلان أوقفته الإدارة للمعلن نفسه");
  await moderator.goto(second.replace("/my", "/admin"));
  await expect(moderator.getByText("نشر المعلن هذه الصور في إعلان أوقفته الإدارة", { exact: false })).toBeVisible();
  await expect(moderator.locator("li", { hasText: `الأصل ${digits}` })).toContainText("صور متشابهة: 1");
  await accessible(moderator);

  // Nor does it help to publish without photos and to add them afterwards (ADR-0320).
  await openNewListing(page);
  await fillListing(page, `بلا صور ${digits}`);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();
  await addPhoto(page, copy);
  await moderator.goto("/admin");
  await expect(moderator.locator("#changed ~ ul li", { hasText: `بلا صور ${digits}` })).toContainText("فيه صور إعلان أوقفته الإدارة للمعلن نفسه");
  await accessible(moderator);
  await moderator.context().close();
});
