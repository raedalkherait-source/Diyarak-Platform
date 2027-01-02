const { test, expect, signIn, enter, ready, accessible, stopLink } = require("./helpers.cjs");

test("a contractor shows photos of the work, and takes them along when the profile goes", async ({ browser, page }) => {
  test.setTimeout(80_000);
  await page.setViewportSize({ width: 390, height: 900 });
  const phone = await signIn(page);
  const name = `دهان ${phone.slice(-7)}`;
  await page.goto("/my/contractor");
  const form = page.locator("form", { has: page.locator("[name=specialty]") });
  await ready(form);
  await form.locator("[name=name]").fill(name);
  await form.locator("[name=specialty]").selectOption("Painting");
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=phone]").fill(phone);
  await form.locator("button[type=submit]").click();
  await expect(page.getByRole("button", { name: "انشر ملفك" })).toBeVisible();

  const buffer = await page.screenshot({ type: "jpeg" });
  await page.setInputFiles("input[type=file]", [1, 2].map((n) => ({ name: `${n}.jpg`, mimeType: "image/jpeg", buffer })));
  const photos = page.locator("#photos img");
  await expect(photos).toHaveCount(2, { timeout: 20_000 });
  expect(new URL(page.url()).pathname).toBe("/my/contractor");
  await photos.last().scrollIntoViewIfNeeded();
  await expect.poll(() => photos.evaluateAll((images) => images.every((image) => image.naturalWidth > 0))).toBe(true);
  const idsOf = async (photo) => /contractor-photo\/([^/]+)\/([^?/]+)/.exec(await photo.getAttribute("src"));
  const [, id, first] = await idsOf(photos.first());

  // The second becomes the cover, and the page stays with its photos.
  await page.locator("#photos").getByRole("button", { name: "اجعل الصورة 2 الغلاف" }).click();
  await expect(photos.last()).toHaveAttribute("src", new RegExp(first));
  const [, , cover] = await idsOf(photos.first());
  const media = `/media/contractors/${id}/photos/${cover}`;
  expect((await page.request.get(media)).status()).toBe(404);

  const publish = page.locator("form", { hasText: "انشر ملفك" });
  await ready(publish);
  await publish.getByRole("button").click();
  await page.getByRole("link", { name: "عرض صفحتك العامة" }).click();
  await page.waitForURL(`**/contractors/${id}`);
  await expect(page.getByRole("heading", { name: "صور من أعماله" })).toBeVisible();
  await expect(page.locator(`img[src*="${cover}"], img[srcset*="${cover}"]`).first()).toBeVisible();
  await expect(page.locator("meta[property='og:image']")).toHaveAttribute("content", new RegExp(media));
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  await page.goto("/contractors?specialty=Painting&governorate=Aleppo");
  // The search takes one of the words, and the filters stay (ADR-0216).
  await expect(page.getByRole("heading", { level: 1 })).toHaveText("مقاولون في حلب — دهان");
  const search = page.getByRole("search");
  await search.locator("[name=q]").fill(phone.slice(-7));
  await search.getByRole("button", { name: "بحث" }).click();
  await page.waitForURL((url) => url.searchParams.get("q") === phone.slice(-7) && url.searchParams.get("specialty") === "Painting" && url.searchParams.get("governorate") === "Aleppo");
  await expect(page.locator(".contractor-card")).toHaveCount(1);
  const card = page.locator(".contractor-card", { hasText: name });
  await expect(card.locator("img")).toBeVisible();
  await expect(card.getByText("2 صور")).toBeVisible();
  await card.locator(".contractor-cover").click();
  await page.waitForURL(`**/contractors/${id}`);
  // The address can change before the page has: opening the next one then would interrupt it.
  await expect(page.getByRole("heading", { level: 1 })).toHaveText(name);

  // A customer signs in where they want to review, and is back there (ADR-0254).
  const context = await browser.newContext({ ignoreHTTPSErrors: true });
  const customer = await context.newPage();
  await customer.goto(`/contractors/${id}`);
  await customer.getByRole("link", { name: "سجّل الدخول لتقييم هذا المقاول" }).click();
  await customer.waitForURL((url) => url.pathname === "/login");
  await enter(customer);
  await customer.waitForURL(`**/contractors/${id}#reviews`);
  const review = customer.locator(".review-form");
  await ready(review);
  await expect(review).toBeInViewport();
  // The page went there, and is not only short enough to show it (ADR-0312).
  await expect.poll(() => customer.locator("#reviews").evaluate((section) => Math.round(section.getBoundingClientRect().top))).toBeLessThan(200);
  await review.getByRole("radio", { name: "4 نجوم" }).check({ force: true });
  await review.getByRole("button", { name: "أرسل التقييم" }).click();
  await expect(customer.getByText("تم إرسال تقييمك")).toBeVisible();
  // It takes the place of the form, and can be taken back there (ADR-0255).
  await expect(review).toHaveCount(0);
  await customer.reload();
  await expect(customer.getByRole("heading", { name: "التقييمات (1)" })).toBeInViewport();
  const own = customer.locator(".own-review");
  await expect(own.getByRole("img", { name: "4 من 5 نجوم" })).toBeVisible();
  await expect(customer.getByText("التقييمات (1)")).toBeVisible();
  await accessible(customer, "a contractor with a review");
  await own.getByText("احذف تقييمك").click();
  await ready(own.locator("form"));
  await own.getByRole("button", { name: "نعم، احذفه" }).click();
  await expect(customer.getByText("حُذف تقييمك.")).toBeVisible();
  await expect(own).toHaveCount(0);
  await expect(customer.getByText("التقييمات (0)")).toBeVisible();
  await expect(review).toBeVisible();
  await page.goto(`/contractors/${id}`);
  await expect(page.getByText("لا توجد تقييمات بعد.")).toBeVisible();
  await expect(page.locator(".review-form")).toHaveCount(0);
  await context.close();

  await page.goto("/my/contractor");
  const hide = page.locator("form", { hasText: "إلغاء النشر" });
  await ready(hide);
  await hide.getByRole("button").click();
  const remove = page.locator("form", { hasText: "احذف الملف نهائياً" });
  await expect(remove).toBeVisible();
  expect((await page.request.get(media)).status()).toBe(404);
  await ready(remove);
  await remove.locator("[name=confirm]").check();
  await remove.getByRole("button").click();
  await expect(page.getByText("حُذف ملفك.")).toBeVisible();
  await expect(page.locator("#photos")).toHaveCount(0);
});

test("the owner turns emails about reviews off in the settings, or with the link of one of them (ADR-0326)", async ({ browser, page }) => {
  const phone = await signIn(page);
  await page.goto("/my/settings");
  await expect(page.getByRole("heading", { name: "رقم التواصل" })).toBeVisible();
  const section = page.locator("#review-emails");
  // Nobody can review an account without a page.
  await expect(section).toHaveCount(0);

  await page.goto("/my/contractor");
  const form = page.locator("form", { has: page.locator("[name=specialty]") });
  await ready(form);
  await form.locator("[name=name]").fill(`دهان ${phone.slice(-7)}`);
  await form.locator("[name=specialty]").selectOption("Painting");
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=phone]").fill(phone);
  await form.locator("button[type=submit]").click();
  await expect(page.getByRole("button", { name: "انشر ملفك" })).toBeVisible();

  await page.goto("/my/settings#review-emails");
  const off = section.getByRole("button", { name: "أوقف رسائل التقييمات" });
  const on = section.getByRole("button", { name: "فعّل رسائل التقييمات" });
  await ready(section.locator("form"));
  await off.click();
  await expect(on).toBeVisible();
  await page.reload();
  await ready(section.locator("form"));
  await on.click();
  await expect(off).toBeVisible();

  // The link needs no sign-in, and opening it alone stops nothing.
  const session = (await page.context().cookies()).find((cookie) => cookie.name === "diyarak_session").value;
  const context = await browser.newContext({ ignoreHTTPSErrors: true });
  const reader = await context.newPage();
  await reader.goto(`/api${stopLink(session, "reviews")}`);
  await reader.waitForURL((url) => url.pathname === "/alerts/stop/reviews");
  await page.reload();
  await expect(off).toBeVisible();
  await accessible(reader, "stopping emails about reviews");
  await ready(reader.locator("main form"));
  await reader.getByRole("button", { name: "أوقف رسائل التقييمات" }).click();
  await expect(reader.getByRole("status").filter({ hasText: "أوقفنا رسائل التقييمات" })).toBeVisible();
  await page.reload();
  await expect(on).toBeVisible();

  // A link from an alert for a search is not one from these emails.
  await reader.goto(stopLink(session).replace("/alerts/stop?", "/alerts/stop/reviews?"));
  await ready(reader.locator("main form"));
  await reader.getByRole("button", { name: "أوقف رسائل التقييمات" }).click();
  await expect(reader.locator("form [role=alert]")).toContainText("الرابط ناقص");
  await context.close();
});

test("reviews of a stopped account are not shown, and are back when it may publish again (ADR-0322)", async ({ browser, page }) => {
  test.setTimeout(90_000);
  const phone = await signIn(page);
  const form = page.locator("form", { has: page.locator("[name=specialty]") });
  await page.goto("/my/contractor");
  await ready(form);
  await form.locator("[name=name]").fill(`سباك ${phone.slice(-7)}`);
  await form.locator("[name=specialty]").selectOption("Plumbing");
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=phone]").fill(phone);
  await form.locator("button[type=submit]").click();
  const publish = page.locator("form", { hasText: "انشر ملفك" });
  await ready(publish);
  await publish.getByRole("button").click();
  await page.getByRole("link", { name: "عرض صفحتك العامة" }).click();
  await page.waitForURL("**/contractors/*");
  const profile = new URL(page.url()).pathname;

  const author = await (await browser.newContext()).newPage();
  await signIn(author);
  await author.goto(profile);
  const review = author.locator(".review-form");
  await ready(review);
  await review.getByRole("radio", { name: "نجمة واحدة" }).check({ force: true });
  await review.getByRole("button", { name: "أرسل التقييم" }).click();
  await expect(author.getByText("تم إرسال تقييمك")).toBeVisible();
  await page.reload();
  await expect(page.getByText("التقييمات (1)")).toBeVisible();

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.THIRTEENTH_MODERATOR_EMAIL, "/admin");
  // From the review to the account of its author (ADR-0323).
  await moderator.goto("/admin/reviews");
  const written = moderator.locator("li.moderation-item", { hasText: `سباك ${phone.slice(-7)}` });
  await written.getByRole("link", { name: "حساب الكاتب" }).click();
  await expect(moderator.getByRole("heading", { name: "التقييمات التي كتبها (1)" })).toBeVisible();
  await expect(moderator.getByText("تقييمات كتبها، عددها 1", { exact: false })).toBeVisible();
  const stop = moderator.locator("form", { has: moderator.locator("[name=note]") });
  await ready(stop);
  await stop.locator("[name=note]").fill("تقييمات كاذبة");
  await stop.getByRole("button").click();
  await expect(moderator.getByText("كتب تقييمات عددها 1", { exact: false })).toBeVisible();
  await accessible(moderator);
  await page.reload();
  await expect(page.getByText("التقييمات (0)")).toBeVisible();

  const account = moderator.url();
  await moderator.goto("/admin/reviews");
  await expect(written).toContainText("لا يظهر للزوار: كاتبه موقوف.");
  await moderator.goto(account);
  const allow = moderator.locator("form", { hasText: "السماح بالنشر من جديد" });
  await ready(allow);
  await allow.getByRole("button").click();
  await expect(moderator.getByText("يستطيع الحساب النشر من جديد", { exact: false })).toBeVisible();
  await page.reload();
  await expect(page.getByText("التقييمات (1)")).toBeVisible();
  await author.context().close();
  await moderator.context().close();
});

test("moderators see that two contractors show the same photo of their work (ADR-0327)", async ({ browser, page }) => {
  test.setTimeout(80_000);
  // A picture that no other test and no earlier run shows.
  // The 64 broad waves that fingerprints are made of (ADR-0313), half of them clearly strong. In noise many are close to
  // the middle, and two sizes of it then differ.
  const signs = Array.from({ length: 64 }, (_, index) => ({ sign: index < 32 ? 1 : -1, order: Math.random() }))
    .sort((a, b) => a.order - b.order).map(({ sign }) => sign);
  const drawn = await page.evaluate((waves) => [960, 480].map((width) => {
    const canvas = Object.assign(document.createElement("canvas"), { width, height: width });
    const context = canvas.getContext("2d");
    const picture = context.createImageData(width, width);
    const heights = Array.from({ length: width }, (_, at) =>
      Array.from({ length: 8 }, (_, wave) => Math.cos(((2 * at + 1) * (wave + 1) * Math.PI) / (2 * width))));
    for (let y = 0; y < width; y++) {
      const row = Array.from({ length: 8 }, (_, across) =>
        heights[y].reduce((sum, height, down) => sum + height * waves[down * 8 + across], 0));
      for (let x = 0; x < width; x++) {
        const shade = 128 + 18 * row.reduce((sum, height, across) => sum + height * heights[x][across], 0);
        picture.data.set([shade, shade, shade, 255], (y * width + x) * 4);
      }
    }
    context.putImageData(picture, 0, 0);
    return canvas.toDataURL("image/jpeg", 0.9).split(",")[1];
  }), signs);
  const [original, smaller] = drawn.map((text) => Buffer.from(text, "base64"));

  const publish = async (owner, trade, buffer) => {
    const phone = await signIn(owner);
    const name = `${trade} ${phone.slice(-7)}`;
    await owner.goto("/my/contractor");
    const form = owner.locator("form", { has: owner.locator("[name=specialty]") });
    await ready(form);
    await form.locator("[name=name]").fill(name);
    await form.locator("[name=specialty]").selectOption("Carpentry");
    await form.locator("[name=governorate]").selectOption("Homs");
    await form.locator("[name=phone]").fill(phone);
    await form.locator("button[type=submit]").click();
    await expect(owner.getByRole("button", { name: "انشر ملفك" })).toBeVisible();
    await owner.setInputFiles("input[type=file]", { name: "work.jpg", mimeType: "image/jpeg", buffer });
    await expect(owner.locator("#photos img")).toHaveCount(1, { timeout: 20_000 });
    const send = owner.locator("form", { hasText: "انشر ملفك" });
    await ready(send);
    await send.getByRole("button").click();
    await expect(owner.getByRole("link", { name: "عرض صفحتك العامة" })).toBeVisible();
    return name;
  };
  const first = await publish(page, "نجار", original);
  const other = await (await browser.newContext()).newPage();
  const second = await publish(other, "نجارة", smaller);

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.FOURTEENTH_MODERATOR_EMAIL, "/admin");
  await moderator.goto("/admin/contractors");
  for (const [name, twin] of [[first, second], [second, first]]) {
    const item = moderator.locator("li.moderation-item", { has: moderator.getByRole("heading", { name, exact: true }) });
    await expect(item).toContainText("مقاولون آخرون لديهم الصور نفسها");
    await expect(item.locator(".report-list li")).toHaveText([`${twin} · منشور · الصور المتشابهة: 1`]);
  }
  await accessible(moderator, "contractors with the same photo");
  await other.context().close();
  await moderator.context().close();
});
