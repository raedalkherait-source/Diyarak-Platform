const { test, expect, signIn, ready, openNewListing, fillListing, save, newPhone, codeFor, accessible } = require("./helpers.cjs");

test("a moderator confirms a payment, suspends a reported listing and lets it back, and removes a review", async ({ page, browser }) => {
  test.setTimeout(140_000);
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  const headline = `للمراجعة ${digits}`;
  await openNewListing(page);
  await fillListing(page, headline);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const manage = new URL(page.url()).pathname;
  const id = manage.split("/").pop();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();

  // The owner pays for a featured place, and corrects the price.
  const payment = page.locator("form", { has: page.locator("[name=reference]") });
  await ready(payment);
  await page.getByText("اختر المدة وطريقة الدفع").click();
  await payment.locator("[name=reference]").fill(`TX${digits}`);
  await payment.locator("button").click();
  await expect(page.getByText("تم إرسال طلب التمييز")).toBeFocused();
  const edit = page.locator("form.listing-form", { has: page.locator("[name=headline]") });
  await ready(edit);
  await edit.locator("[name=priceAmount]").fill("٤٧٬٥٠٠");
  await edit.locator("button[type=submit]").click();
  await expect(page.getByText("تم حفظ التعديلات")).toBeFocused();
  await expect(page.locator(".panel").first()).toContainText("47,500");

  // A contractor, who somebody else rates.
  await page.goto("/my/contractor");
  const profile = page.locator("form", { has: page.locator("[name=specialty]") });
  await ready(profile);
  await profile.locator("[name=name]").fill(`مقاول ${digits}`);
  await profile.locator("[name=governorate]").selectOption("Aleppo");
  const other = newPhone();
  await profile.locator("[name=phone]").fill(other);
  await profile.locator("button[type=submit]").click();
  // The number is not the one of the account: a code goes there first (ADR-0195).
  await expect(page.getByRole("heading", { name: "أكّد رقم جوالك" })).toBeVisible();
  await expect(page.getByRole("button", { name: "انشر ملفك" })).toHaveCount(0);
  await ready(page.locator("form", { hasText: "أرسل الرمز" }));
  await page.getByRole("button", { name: "أرسل الرمز" }).click();
  await expect(page.getByText("أرسلنا الرمز")).toBeVisible();
  await page.locator("[name=code]").fill(await codeFor(other));
  await page.getByRole("button", { name: "أكّد الرقم" }).click();
  await expect(page.getByText("تأكد رقمك")).toBeVisible();
  const publish = page.getByRole("button", { name: /نشر/ });
  await expect(publish).toBeVisible();
  await ready(page.locator("form", { has: publish }));
  await publish.click();
  await expect(page.getByRole("button", { name: /إلغاء النشر|إخفاء/ })).toBeVisible();
  await page.setInputFiles("input[type=file]", { name: "work.jpg", mimeType: "image/jpeg", buffer: await page.screenshot({ type: "jpeg" }) });
  await expect(page.locator("#photos img")).toHaveCount(1, { timeout: 20_000 });

  const visitor = await (await browser.newContext()).newPage();
  await signIn(visitor);
  await visitor.goto(`/contractors?q=${digits}`);
  await visitor.getByRole("link", { name: `مقاول ${digits}` }).first().click();
  await visitor.waitForURL("**/contractors/*-*");
  const contractor = new URL(visitor.url()).pathname;
  const review = visitor.locator(".review-form");
  await ready(review);
  await review.locator("label.star").nth(4).click();
  await expect(visitor.getByRole("radio", { name: "5 نجوم" })).toBeChecked();
  await visitor.getByRole("radio", { name: "3 نجوم" }).press("Space");
  await visitor.keyboard.press("ArrowDown");
  await expect(visitor.getByRole("radio", { name: "4 نجوم" })).toBeChecked();
  await expect(review.locator("textarea")).toHaveCSS("border-top-left-radius", "10px");
  await review.locator("textarea").fill(`تعليق ${digits}`);
  await review.locator("button").click();
  await expect(visitor.getByText("تم إرسال تقييمك")).toBeVisible();
  await expect(visitor.locator(".review-card")).toContainText(`تعليق ${digits}`);
  await expect(visitor.locator(".review-card").getByRole("img", { name: "4 من 5 نجوم" })).toBeVisible();
  const report = async (of, reason, reader = visitor) => {
    await of.locator("summary").click();
    await of.locator("[name=reason]").selectOption(reason);
    await of.locator("[name=comment]").fill(`بلاغ ${digits}`);
    await of.locator("button").click();
    await expect(reader.getByText("وصل بلاغك")).toBeFocused();
  };
  // Nobody reports what they wrote themselves (ADR-0255).
  await expect(visitor.locator(".review-card .report")).toHaveCount(0);
  // The bell tells the contractor, who answers it (ADR-0256, ADR-0257).
  await page.goto("/my");
  await page.getByRole("button", { name: "الإشعارات (1 جديدة)" }).click();
  await page.getByRole("link", { name: `تقييم جديد: 4 من 5 عن مقاول ${digits}` }).click();
  await page.waitForURL("**#reviews");
  await expect(page.locator(".review-card")).toContainText(`تعليق ${digits}`);
  await page.getByText("ردّ على هذا التقييم").click();
  const answer = page.locator(".review-reply-form form").first();
  await ready(answer);
  await answer.locator("[name=reply]").fill(`رد ${digits}`);
  await answer.getByRole("button", { name: "انشر الرد" }).click();
  await expect(page.getByText("نُشر ردك.")).toBeVisible();
  await expect(page.locator(".review-reply")).toContainText(`رد ${digits}`);
  await expect(answer.locator("[name=reply]")).toBeHidden();
  await visitor.goto("/my");
  await visitor.getByRole("button", { name: "الإشعارات (1 جديدة)" }).click();
  await visitor.getByRole("link", { name: `رد على تقييمك من مقاول ${digits}` }).click();
  await expect(visitor.locator(".review-reply")).toContainText(`رد ${digits}`);
  const reader = await (await browser.newContext()).newPage();
  await reader.goto(contractor);
  await expect(reader.locator(".review-reply")).toContainText(`رد ${digits}`);
  await expect(reader.locator(".review-reply-form")).toHaveCount(0);
  await ready(reader.locator(".review-card .report"));
  await report(reader.locator(".review-card .report"), "Fake", reader);
  await visitor.reload();
  await report(visitor.locator("details.report").last(), "WrongPhone");
  await visitor.goto(`/listings/${id}`);
  await report(visitor.locator("details.report"), "IncorrectInformation");

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.SECOND_MODERATOR_PHONE);
  // Every page says that something waits, but not the ones where moderators decide (ADR-0279).
  await moderator.setViewportSize({ width: 1280, height: 720 });
  await moderator.goto("/prices");
  const waiting = moderator.locator(".site-header").getByRole("link", { name: /^للمراجعة: \d+$/ });
  await expect(waiting).toBeVisible();
  await moderator.setViewportSize({ width: 390, height: 800 });
  await moderator.getByRole("button", { name: /^فتح القائمة \(.*للمراجعة: \d+\)$/ }).click();
  await accessible(moderator);
  await moderator.setViewportSize({ width: 1280, height: 720 });
  await moderator.goto("/faq");
  await waiting.click();
  await moderator.waitForURL("**/admin");
  await expect(waiting).toHaveCount(0);
  await moderator.setViewportSize(page.viewportSize());
  await moderator.goto("/admin");
  const item = (text) => moderator.locator("li.moderation-item, li.my-item", { hasText: text });
  await accessible(moderator);
  // What waits is named at the top, and leads to its queue below the header.
  await moderator.getByRole("link", { name: /^بلاغات \(/ }).click();
  await expect(moderator.getByRole("heading", { name: /^البلاغات المفتوحة/ })).toBeInViewport();
  await ready(item(`TX${digits}`).locator("form").first());
  await item(`TX${digits}`).getByRole("button", { name: "وصل المبلغ" }).click();
  await expect(item(`TX${digits}`)).toHaveCount(0);
  await item(headline).locator("[name=note]").fill("السعر غير واقعي");
  await item(headline).getByRole("button", { name: "إيقاف الإعلان" }).click();
  await expect(item(headline)).toContainText("السبب: السعر غير واقعي");

  expect((await visitor.goto(`/listings/${id}`)).status()).toBe(404);
  await page.goto(manage);
  await expect(page.getByText("السعر غير واقعي")).toBeVisible();
  await page.getByRole("button", { name: "اطلب المراجعة" }).click();
  await expect(page.getByText("تم إرسال طلب المراجعة")).toBeFocused();

  await moderator.reload();
  await expect(item(headline)).toContainText("طلب المعلن المراجعة");
  await ready(item(headline).locator("form"));
  await item(headline).getByRole("button", { name: "إعادة النشر" }).click();
  await expect(item(headline)).toHaveCount(0);
  expect((await visitor.goto(`/listings/${id}`)).status()).toBe(200);
  await visitor.goto(`/search?q=${encodeURIComponent(headline)}`);
  await expect(visitor.locator(".featured-badge")).toBeVisible();
  // The bell tells the owner of the payment and of the last decision about the listing (ADR-0276).
  await page.goto("/my");
  await page.getByRole("button", { name: "الإشعارات (2 جديدة)" }).click();
  await expect(page.getByRole("link", { name: "أكّدت الإدارة دفعتك وفعّلت تمييز إعلانك" })).toBeVisible();
  await expect(page.getByRole("link", { name: "أوقفت الإدارة إعلانك" })).toHaveCount(0);
  await page.getByRole("link", { name: "راجعت الإدارة إعلانك وأعادت نشره" }).click();
  await page.waitForURL(`**${manage}`);

  await moderator.goto("/admin/reviews");
  await accessible(moderator);
  const reported = item(`تعليق ${digits}`).first();
  await ready(reported.locator("form").first());
  // An abusive answer goes without the review (ADR-0256).
  const withAnswer = reported.locator("form", { hasText: "حذف الرد وحده" });
  await withAnswer.locator("[name=note]").fill("رد مسيء");
  await withAnswer.getByRole("button").click();
  await expect(reported.locator(".review-reply")).toHaveCount(0);
  await expect(reported).toContainText(`تعليق ${digits}`);
  await reported.locator("[name=note]").fill("وهمي");
  await reported.getByRole("button", { name: "حذف التقييم" }).click();
  await expect(item(`تعليق ${digits}`)).toHaveCount(0);
  await visitor.goto(contractor);
  await expect(visitor.getByText("لا توجد تقييمات بعد")).toBeVisible();

  // The contractor shows the number of somebody else: down, corrected, and back (ADR-0194).
  await moderator.goto("/admin");
  await moderator.getByRole("link", { name: /المقاولون · تنتظر قرارك/ }).click();
  const reportedProfile = item(`مقاول ${digits}`);
  await expect(reportedProfile).toContainText("رقم الهاتف ليس لهذا المقاول");
  await ready(reportedProfile.locator("form").first());
  await reportedProfile.locator("[name=note]").fill("الرقم لشخص آخر");
  await reportedProfile.getByRole("button", { name: "إيقاف الملف" }).click();
  await expect(reportedProfile).toContainText("السبب: الرقم لشخص آخر");
  // Moderators still see the photo of the work after that (ADR-0215).
  const work = reportedProfile.locator(".photo-grid img");
  await work.scrollIntoViewIfNeeded();
  await expect.poll(() => work.evaluate((image) => image.naturalWidth)).toBeGreaterThan(0);
  expect((await visitor.goto(contractor)).status()).toBe(404);
  await page.goto("/my/contractor");
  await expect(page.getByText("السبب: الرقم لشخص آخر")).toBeVisible();
  await expect(page.getByRole("button", { name: "انشر ملفك" })).toHaveCount(0);
  await ready(page.locator("form", { hasText: "اطلب المراجعة" }));
  await page.getByRole("button", { name: "اطلب المراجعة" }).click();
  await expect(page.getByText("موقوف · بانتظار المراجعة")).toBeVisible();
  await moderator.reload();
  await expect(reportedProfile).toContainText("طلب المقاول المراجعة");
  await ready(reportedProfile.locator("form").first());
  await reportedProfile.getByRole("button", { name: "إعادة النشر" }).click();
  await expect(reportedProfile.getByRole("button", { name: "إيقاف الملف" })).toBeVisible();
  expect((await visitor.goto(contractor)).status()).toBe(200);

  await moderator.goto("/admin/log");
  await expect(moderator.getByText("السعر غير واقعي").first()).toBeVisible();
  await expect(moderator.locator(".moderation-log-item", { hasText: "تأكيد دفعة" }).first()).toContainText("تمييز 7 أيام");

  // The account goes, and everything of it.
  await page.goto("/my/settings");
  await page.locator("[name=confirm]").check();
  await page.getByRole("button", { name: "احذف حسابي نهائياً" }).click();
  await expect(page.getByText("حُذف حسابك وبياناتك نهائياً")).toBeVisible();
  expect((await visitor.goto(`/listings/${id}`)).status()).toBe(404);
  expect((await visitor.goto(contractor)).status()).toBe(404);
  await page.goto("/my");
  await expect(page).toHaveURL(/\/login/);
  await moderator.context().close();
  await visitor.context().close();
});

test("moderators find a price that is far too low, until it is accepted or corrected", async ({ page, browser }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const run = Date.now();
  // No other test has listings in this governorate.
  for (const price of ["50000", "60000", "70000", "2000", "3000"]) {
    await openNewListing(page);
    await fillListing(page, `شقة بسعر ${price} رقم ${run}`, price);
    await page.selectOption("[name=governorate]", "AsSuwayda");
    await page.fill("[name=city]", "السويداء");
    await page.fill("[name=livingArea]", "100");
    await save(page);
    await page.waitForURL("**/my/listings/*");
    await page.getByRole("button", { name: "نشر الإعلان" }).click();
    await expect(page.locator(".status-published")).toBeVisible();
  }

  const edit = page.url();

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.SEVENTH_MODERATOR_PHONE, "/admin");
  const chip = moderator.getByRole("link", { name: "أسعار غير معتادة" });
  await expect(chip).toContainText(/للنظر فيها: \d+/);
  await chip.click();
  await moderator.waitForURL("**/admin/prices");
  const found = moderator.locator("li.moderation-item", { hasText: `رقم ${run}` });
  await expect(found).toHaveCount(2);
  // One is right: it goes, and does not come back (ADR-0272).
  const right = found.filter({ hasText: "شقة بسعر 2000" });
  await ready(right.locator("form"));
  await right.getByRole("button", { name: "السعر صحيح" }).click();
  await expect(found).toHaveCount(1);
  await moderator.reload();
  await expect(found).toHaveCount(1);
  await expect(found).toContainText("أقل بكثير من المعتاد: سعر المتر 30 $، والوسيط في السويداء");
  // The same on the page of a listing (ADR-0273).
  await found.getByRole("link").click();
  await expect(moderator.locator("h1")).toHaveText(`شقة بسعر 3000 رقم ${run}`);
  const accept = moderator.getByRole("button", { name: "السعر صحيح" });
  await ready(moderator.locator("form", { has: accept }));
  await accept.click();
  await expect(accept).toHaveCount(0);
  await expect(moderator.locator("section", { has: moderator.getByRole("heading", { name: "سجل القرارات" }) })).toContainText("قبول سعر غير معتاد");

  // Another price has not been looked at, and one like the others needs no look.
  for (const [price, count] of [["2900", 1], ["60000", 0]]) {
    await page.goto(edit);
    await ready(page.locator("form.listing-form", { has: page.locator("[name=priceAmount]") }));
    await page.fill("[name=priceAmount]", price);
    await page.getByRole("button", { name: "حفظ التعديلات" }).click();
    await page.waitForURL("**notice=updated**");
    await moderator.goto("/admin/prices");
    await expect(moderator.getByRole("heading", { name: "أسعار غير معتادة" })).toBeVisible();
    await expect(found).toHaveCount(count);
  }
  await moderator.context().close();
});
