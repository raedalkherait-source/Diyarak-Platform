const { test, expect, signIn, ready, accessible, drawWork } = require("./helpers.cjs");

/** The smallest space between two fields that follow each other in a form. */
const space = (form) => form.evaluate((element) => {
  const boxes = [...element.querySelectorAll(":scope > .field")].map((field) => field.getBoundingClientRect());
  return Math.min(...boxes.slice(1).map((box, index) => box.top - boxes[index].bottom));
});

test("an agency adds a project, and visitors see its facts in order", async ({ page, browser }) => {
  test.setTimeout(80_000);
  await page.setViewportSize({ width: 390, height: 1300 });
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  await page.goto("/my/contractor");
  expect(await space(page.locator("form", { has: page.locator("[name=specialty]") }))).toBeGreaterThanOrEqual(12);

  await page.goto("/my/agency");
  const agency = page.locator("form", { has: page.locator("[name=city]") });
  await ready(agency);
  await agency.locator("[name=name]").fill(`مطوّر ${digits}`);
  await agency.locator("[name=governorate]").selectOption("Aleppo");
  await agency.locator("[name=city]").fill("حلب");
  await agency.locator("button[type=submit]").click();
  await expect(page.locator("[name=registrationNumber]")).toBeVisible();

  await page.goto("/my/projects");
  // Visitors would find no number (ADR-0290).
  await page.getByRole("link", { name: "اكتبه في الإعدادات" }).click();
  const contact = page.locator("#contact-phone form");
  await ready(contact);
  await contact.locator("[name=contactPhone]").fill(phone);
  await contact.getByRole("button").click();
  await expect(page.getByText("حفظنا رقم التواصل.")).toBeVisible();
  await page.goto("/my/projects");
  await expect(page.getByText("لم تكتب رقم تواصل بعد")).toHaveCount(0);
  const form = page.locator(".new-project form");
  await ready(form);
  expect(await space(form)).toBeGreaterThanOrEqual(12);
  await form.locator("[name=name]").fill(`أبراج ${digits}`);
  await form.locator("[name=description]").fill("برجان سكنيان قرب الحديقة العامة.\nموقف لكل شقة.");
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=district]").fill("الفرقان");
  await form.locator("[name=totalUnits]").fill("١٢٠٠");
  await form.locator("[name=minPriceUsd]").fill("50000");
  await form.locator("[name=maxPriceUsd]").fill("90000");
  await form.locator("button[type=submit]").click();
  await page.getByRole("button", { name: "نشر", exact: true }).click();
  await page.getByRole("link", { name: `أبراج ${digits}` }).click();
  await page.waitForURL("**/projects/*");

  const facts = page.locator(".facts-table > div");
  await expect(facts.filter({ hasText: "عدد الوحدات" })).toContainText("1,200");
  await expect(facts.filter({ hasText: "المطور" }).getByRole("link")).toHaveText(`مطوّر ${digits}`);
  // Each fact is a box of its own, with its name above it.
  expect(await facts.evaluateAll((boxes) => boxes.every((box) => box.querySelector("dt").getBoundingClientRect().bottom <= box.querySelector("dd").getBoundingClientRect().top + 1))).toBe(true);
  await expect(page.getByText("موقف لكل شقة")).toBeVisible();
  // A visitor reaches the agency from here; the number is not in the page before it is asked for.
  await expect(page.locator("a[href^='tel:']")).toHaveCount(0);
  await page.getByRole("button", { name: "إظهار رقم التواصل" }).click();
  await expect(page.locator(".contact-actions a[href^='tel:']")).toHaveAttribute("href", new RegExp(`${digits}$`));
  await expect(page.getByRole("link", { name: "مراسلة عبر واتساب" })).toHaveAttribute("href", new RegExp(`${digits}\\?`));
  await facts.filter({ hasText: "المطور" }).getByRole("link").click();
  // The owner of the agency does not review it (ADR-0255).
  await expect(page.getByRole("heading", { name: "التقييمات (0)" })).toBeVisible();
  await expect(page.locator(".review-form")).toHaveCount(0);
  await page.goto("/projects");
  await expect(page.locator(".project-card", { hasText: digits }).first()).toContainText("1,200 وحدة");

  // A visitor reports it, and a moderator takes it down and publishes it again (ADR-0191).
  await page.locator("a.project-card", { hasText: digits }).first().click();
  await page.waitForURL("**/projects/*");
  const address = new URL(page.url()).pathname;
  await accessible(page, "a project");
  const report = page.locator("details.report");
  await report.locator("summary").click();
  await report.locator("[name=reason]").selectOption("Abandoned");
  await report.locator("[name=comment]").fill(`لا يوجد بناء ${digits}`);
  await report.locator("button").click();
  await expect(page.getByText("وصل بلاغك")).toBeVisible();

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.FIFTH_MODERATOR_EMAIL, "/admin");
  await moderator.getByRole("link", { name: /المشاريع · تنتظر قرارك/ }).click();
  const item = moderator.locator("li.moderation-item", { hasText: `أبراج ${digits}` });
  await expect(item).toHaveCount(1);
  await expect(item).toContainText(`لا يوجد بناء ${digits}`);
  await ready(item.locator("form").first());
  await item.locator("[name=note]").fill("أرسل رخصة البناء");
  await item.getByRole("button", { name: "إيقاف المشروع" }).click();
  await expect(item.getByRole("button", { name: "إعادة النشر" })).toBeVisible();
  expect((await page.goto(address)).status()).toBe(404);
  await page.goto("/my/projects");
  await expect(page.getByText("السبب: أرسل رخصة البناء")).toBeVisible();
  await expect(page.getByRole("button", { name: "نشر", exact: true })).toHaveCount(0);

  // Its agency cannot delete it, and asks for another look (ADR-0192).
  await expect(page.getByText("حذف المشروع…")).toHaveCount(0);
  await ready(page.locator("form", { hasText: "اطلب المراجعة" }));
  await page.getByRole("button", { name: "اطلب المراجعة" }).click();
  await expect(page.getByText("موقوف · بانتظار المراجعة")).toBeVisible();
  await moderator.reload();
  await expect(item).toContainText("طلب المكتب المراجعة");
  await ready(item.locator("form").first());
  await item.locator("[name=note]").fill("الرخصة غير واضحة");
  await item.getByRole("button", { name: "إبقاء المشروع موقوفاً" }).click();
  await expect(item).toContainText("السبب: الرخصة غير واضحة");
  await page.reload();
  await expect(page.getByText("السبب: الرخصة غير واضحة")).toBeVisible();
  await expect(page.getByRole("button", { name: "اطلب المراجعة" })).toBeVisible();

  await item.getByRole("button", { name: "إعادة النشر" }).click();
  await expect(item.getByRole("button", { name: "إيقاف المشروع" })).toBeVisible();
  expect((await page.goto(address)).status()).toBe(200);

  // Another office uses the agency's name: the agency goes with its project, and comes back (ADR-0196).
  await page.locator(".facts-table > div", { hasText: "المطور" }).getByRole("link").click();
  await page.waitForURL("**/agencies/*");
  const office = new URL(page.url()).pathname;
  await accessible(page, "an agency");
  await report.last().locator("summary").click();
  await report.last().locator("[name=reason]").selectOption("Impersonation");
  await report.last().locator("[name=comment]").fill(`هذا اسم مكتبي ${digits}`);
  await report.last().locator("button").click();
  await expect(page.getByText("وصل بلاغك")).toBeVisible();
  await moderator.goto("/admin");
  await moderator.getByRole("link", { name: /مراجعة المكاتب · تنتظر قرارك/ }).click();
  const reportedOffice = moderator.locator("li.moderation-item", { hasText: `مطوّر ${digits}` });
  await expect(reportedOffice).toContainText(`هذا اسم مكتبي ${digits}`);
  await ready(reportedOffice.locator("form").first());
  await reportedOffice.locator("[name=note]").fill("الاسم لمكتب آخر");
  await reportedOffice.getByRole("button", { name: "إيقاف المكتب" }).click();
  await expect(reportedOffice).toContainText("السبب: الاسم لمكتب آخر");
  expect((await page.goto(office)).status()).toBe(404);
  expect((await page.goto(address)).status()).toBe(404);
  await page.goto("/my/agency");
  await expect(page.getByText("السبب: الاسم لمكتب آخر")).toBeVisible();
  await ready(page.locator("form", { hasText: "اطلب المراجعة" }));
  await page.getByRole("button", { name: "اطلب المراجعة" }).click();
  await expect(page.getByText("موقوف · بانتظار المراجعة")).toBeVisible();
  await moderator.reload();
  await expect(reportedOffice).toContainText("طلب المكتب المراجعة");
  await ready(reportedOffice.locator("form").first());
  await reportedOffice.getByRole("button", { name: "إعادة الإظهار" }).click();
  await expect(reportedOffice).toHaveCount(0);
  expect((await page.goto(office)).status()).toBe(200);
  expect((await page.goto(address)).status()).toBe(200);
  await moderator.context().close();
});

test("photos of a project are shown to visitors, with the first as its cover", async ({ page }) => {
  test.setTimeout(80_000);
  await page.setViewportSize({ width: 390, height: 900 });
  const digits = (await signIn(page)).slice(-7);
  await page.goto("/my/agency");
  const agency = page.locator("form", { has: page.locator("[name=city]") });
  await ready(agency);
  await agency.locator("[name=name]").fill(`عمران ${digits}`);
  await agency.locator("[name=governorate]").selectOption("Aleppo");
  await agency.locator("[name=city]").fill("حلب");
  await agency.locator("button[type=submit]").click();
  await expect(page.locator("[name=registrationNumber]")).toBeVisible();
  await page.goto("/my/projects");
  const form = page.locator(".new-project form");
  await ready(form);
  await form.locator("[name=name]").fill(`ضاحية ${digits}`);
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=district]").fill("الفرقان");
  await form.locator("[name=totalUnits]").fill("20");
  await form.locator("button[type=submit]").click();

  await page.getByRole("link", { name: "أضف صوراً للمشروع" }).click();
  await page.waitForURL("**/my/projects/*");
  const id = new URL(page.url()).pathname.split("/").pop();
  const buffer = await page.screenshot({ type: "jpeg" });
  await page.setInputFiles("input[type=file]", [1, 2].map((n) => ({ name: `${n}.jpg`, mimeType: "image/jpeg", buffer })));
  const photos = page.locator("#photos img");
  await expect(photos).toHaveCount(2, { timeout: 20_000 });
  await expect.poll(() => photos.evaluateAll((images) => images.every((image) => image.naturalWidth > 0))).toBe(true);
  const first = /project-photo\/[^/]+\/([^?/]+)/.exec(await photos.first().getAttribute("src"))[1];

  // The second becomes the cover, and the page stays with its photos.
  await page.locator("#photos").getByRole("button", { name: "اجعل الصورة 2 الغلاف" }).click();
  await expect(photos.last()).toHaveAttribute("src", new RegExp(first));
  const cover = /project-photo\/[^/]+\/([^?/]+)/.exec(await photos.first().getAttribute("src"))[1];

  expect((await page.request.get(`/media/projects/${id}/photos/${cover}`)).status()).toBe(404);
  await page.goto("/my/projects");
  await expect(page.getByRole("link", { name: "صور المشروع (2)" })).toBeVisible();
  await page.getByRole("button", { name: "نشر", exact: true }).click();
  await page.getByRole("link", { name: `ضاحية ${digits}` }).click();
  await page.waitForURL(`**/projects/${id}`);
  await expect(page.locator(`img[src*="${cover}"], img[srcset*="${cover}"]`).first()).toBeVisible();
  await expect(page.locator("meta[property='og:image']")).toHaveAttribute("content", new RegExp(`/media/projects/${id}/photos/${cover}`));
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  await page.goto("/projects");
  const card = page.locator(".project-card", { hasText: `ضاحية ${digits}` }).first();
  await expect(card.locator("img")).toBeVisible();
  await expect(card.getByText("2 صور")).toBeVisible();

  // The page of the agency shows its projects, and not only that it has no listings (ADR-0210).
  await card.click();
  await page.waitForURL(`**/projects/${id}`);
  await page.getByRole("link", { name: `عمران ${digits}` }).first().click();
  await page.waitForURL("**/agencies/*");
  await expect(page.getByRole("heading", { name: "مشاريع المكتب على المخطط" })).toBeVisible();
  await expect(page.getByText("لا توجد إعلانات منشورة")).toHaveCount(0);
  await expect(page.locator(".project-card")).toHaveCount(1);
  await page.goto(`/projects?agency=${new URL(page.url()).pathname.split("/").pop()}`);
  await expect(page.locator(".project-card")).toHaveCount(1);
  await page.getByRole("link", { name: "كل المشاريع" }).click();
  await page.waitForURL((url) => url.pathname === "/projects" && !url.search);
});

test("moderators see that the projects of two agencies show the same photo (ADR-0328)", async ({ browser, page }) => {
  test.setTimeout(80_000);
  const [original, smaller] = await drawWork(page);
  const publish = async (owner, buffer) => {
    const digits = (await signIn(owner)).slice(-7);
    await owner.goto("/my/agency");
    const agency = owner.locator("form", { has: owner.locator("[name=city]") });
    await ready(agency);
    await agency.locator("[name=name]").fill(`مكتب ${digits}`);
    await agency.locator("[name=governorate]").selectOption("Homs");
    await agency.locator("[name=city]").fill("حمص");
    await agency.locator("button[type=submit]").click();
    await expect(owner.locator("[name=registrationNumber]")).toBeVisible();
    await owner.goto("/my/projects");
    const form = owner.locator(".new-project form");
    await ready(form);
    await form.locator("[name=name]").fill(`حدائق ${digits}`);
    await form.locator("[name=governorate]").selectOption("Homs");
    await form.locator("[name=district]").fill("الوعر");
    await form.locator("[name=totalUnits]").fill("20");
    await form.locator("button[type=submit]").click();
    await owner.getByRole("link", { name: "أضف صوراً للمشروع" }).click();
    await owner.waitForURL("**/my/projects/*");
    await owner.setInputFiles("input[type=file]", { name: "front.jpg", mimeType: "image/jpeg", buffer });
    await expect(owner.locator("#photos img")).toHaveCount(1, { timeout: 20_000 });
    await owner.goto("/my/projects");
    const send = owner.locator("form", { has: owner.getByRole("button", { name: "نشر", exact: true }) });
    await ready(send);
    await send.getByRole("button", { name: "نشر", exact: true }).click();
    await expect(owner.getByRole("link", { name: `حدائق ${digits}` })).toBeVisible();
    return digits;
  };
  const first = await publish(page, original);
  const other = await (await browser.newContext()).newPage();
  const second = await publish(other, smaller);

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.FIFTEENTH_MODERATOR_EMAIL, "/admin");
  await moderator.goto("/admin/projects");
  for (const [digits, twin] of [[first, second], [second, first]]) {
    const item = moderator.locator("li.moderation-item", { has: moderator.getByRole("heading", { name: `حدائق ${digits}`, exact: true }) });
    await expect(item).toContainText("مشاريع لمكاتب أخرى فيها الصور نفسها");
    await expect(item.locator(".report-list li")).toHaveText([`حدائق ${twin} — مكتب ${twin} · منشور · الصور المتشابهة: 1`]);
  }
  await accessible(moderator, "projects with the same photo");
  await other.context().close();
  await moderator.context().close();
});
