const { ready, test, expect, signIn, newListing, openNewListing, fillListing, save, loseAnswers, accessible } = require("./helpers.cjs");

const lost = "انقطع الاتصال قبل أن يصل الرد";
const restored = "أعدنا ما كتبته في هذا النموذج";
const alertOf = (page) => newListing(page).locator(".form-error");

test("somebody signs in, publishes a flat with a photo, and a visitor finds it and gets the number", async ({ page, browser }) => {
  const phone = await signIn(page);
  const headline = `شقة للتجربة ${phone.slice(-7)}`;

  // An incomplete form leads to the first wrong field (ADR-0138).
  await openNewListing(page);
  await save(page);
  await expect(page.locator("[name=transactionIntent]")).toBeFocused();
  await expect(page.locator("[name=headline]")).toHaveAttribute("aria-invalid", "true");
  await expect(page.getByRole("button", { name: "تكبير الخريطة" })).toBeVisible();
  await accessible(page, "the form with errors");

  await fillListing(page, headline);
  await page.fill("textarea[name=description]", "مع مصعد.\n\nقريبة من السوق.");
  // An iPhone's digits come without a minus, so the basement is chosen (ADR-0174).
  await page.locator("[name=floorNumber]").selectOption({ label: "القبو 1" });
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await expect(page.locator("[name=floorNumber]")).toHaveValue("-1");
  await expect(page.locator("textarea[name=description]")).toHaveValue("مع مصعد.\n\nقريبة من السوق.");
  const id = new URL(page.url()).pathname.split("/").pop();

  // What is left to do comes before the long form (ADR-0156).
  const headings = (await page.locator("main h2").allInnerTexts()).map((text) => text.replace(/ \(.*/, ""));
  expect(headings.slice(0, 3)).toEqual(["الصور", "النشر", "تعديل الإعلان"]);

  const photo = await page.screenshot({ type: "jpeg" });
  await page.setInputFiles("input[type=file]", { name: "flat.jpg", mimeType: "image/jpeg", buffer: photo });
  await expect(page.locator(`main img[src*="${id}"]`).first()).toBeVisible();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  await expect(page.getByRole("link", { name: "واتساب" })).toHaveAttribute("href", new RegExp(`^https://wa\\.me/.*listings%2F${id}$`));

  await accessible(page, "the listing of its owner");

  const visitor = await (await browser.newContext()).newPage();
  await visitor.goto(`/search?q=${encodeURIComponent(headline)}`);
  await expect(visitor.getByRole("link", { name: headline }).first()).toBeVisible();
  // A word of the description, with another prefix and with one of the headline (ADR-0219).
  await visitor.goto(`/search?q=${encodeURIComponent(`المصعد ${phone.slice(-7)}`)}`);
  await expect(visitor.locator(".results-count")).toBeVisible();
  await visitor.getByRole("link", { name: headline }).first().click();
  await visitor.waitForURL(`**/listings/${id}`);
  await expect(visitor.locator("h1")).toHaveText(headline);
  await expect(visitor.locator("main")).toContainText("القبو 1");
  expect(await visitor.locator(".listing-description").innerText()).toBe("مع مصعد.\n\nقريبة من السوق.");
  await expect(visitor.locator("meta[name=description]")).toHaveAttribute("content", /مع مصعد\. قريبة من السوق\.$/);
  await visitor.getByRole("button", { name: "إظهار رقم التواصل" }).first().click();
  await expect(visitor.locator(`a[href="tel:${phone}"]`).first()).toBeVisible();
  await accessible(visitor, "a listing");
  await visitor.locator(".gallery-open").click();
  await expect(visitor.getByRole("dialog")).toBeVisible();
  await accessible(visitor, "the large photo");
  await visitor.context().close();
});

test("a listing is saved once when the answer is lost, the page is reloaded and the form is sent again", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "أول إرسال ضاع رده");
  await page.fill("textarea[name=description]", "وصف محفوظ");
  const arrive = await loseAnswers(page, "**/my/new");
  await save(page);
  await expect(alertOf(page)).toContainText(lost);
  await arrive();

  // Typed after it was sent, so it is not saved, and belongs to the same listing.
  await page.fill("[name=headline]", "إرسال ثان مصحح");
  await page.reload();
  await expect(page.getByText(restored)).toBeVisible();
  await expect(page.locator("[name=governorate]")).toHaveValue("Aleppo");
  await expect(page.locator("[name=headline]")).toHaveValue("إرسال ثان مصحح");
  await expect(page.locator("textarea[name=description]")).toHaveValue("وصف محفوظ");
  // On a slow phone React's next step comes a moment later, and somebody leaves the page before it.
  await page.evaluate(() => {
    const post = MessagePort.prototype.postMessage;
    MessagePort.prototype.postMessage = function (...given) { setTimeout(() => post.apply(this, given), 200); };
  });
  await save(page);
  await page.waitForURL("**/my/listings/*");

  await page.goto("/my");
  await expect(page.locator(".my-item")).toHaveCount(1);
  await expect(page.locator(".my-item")).toContainText("إرسال ثان مصحح");
  await openNewListing(page);
  await expect(page.locator("[name=headline]")).toHaveValue("");
});

test("a listing that nobody answers can be sent again", async ({ page }) => {
  await page.clock.install();
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "طلب بقي معلقاً");
  // The first one stands still: it neither arrives nor fails.
  let sent = 0;
  await page.route("**/my/new", (route) => {
    if (route.request().method() !== "POST" || ++sent > 1) return route.fallback();
  });
  await save(page);
  await expect(page.getByRole("button", { name: "جارٍ الحفظ…" })).toBeDisabled();
  await expect.poll(() => sent).toBe(1);
  await page.clock.fastForward(91_000);
  await expect(alertOf(page)).toContainText("طال الانتظار ولم يصل الرد");
  await expect(page.locator("[name=headline]")).toHaveValue("طلب بقي معلقاً");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.goto("/my");
  await expect(page.locator(".my-item h2")).toHaveText(["طلب بقي معلقاً"]);
});

test("the next listing does not replace one that was saved without an answer", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  // An answer about a missing field is an answer, and does not count as lost.
  await save(page);
  await expect(page.locator("[name=headline]")).toHaveAttribute("aria-invalid", "true");
  await fillListing(page, "محفوظ بلا رد");
  const arrive = await loseAnswers(page, "**/my/new");
  await save(page);
  await expect(alertOf(page)).toContainText(lost);
  await arrive();

  // On a slow connection nobody can type over the saved listing before its answer is here.
  let answer;
  const held = new Promise((resolve) => { answer = resolve; });
  await page.route("**/my/new", async (route) => {
    if (route.request().method() === "POST") await held;
    await route.fallback();
  });
  await page.reload();
  await expect(page.getByText("نتحقق هل حُفظ إعلانك السابق")).toBeVisible();
  await expect(page.locator("[inert] [name=headline]")).toHaveCount(1);
  answer();
  await expect(page.getByRole("status").filter({ hasText: "إعلانك السابق «محفوظ بلا رد» محفوظ" })).toBeVisible();
  await expect(page.getByText(restored)).toHaveCount(0);
  await expect(page.locator("[name=headline]")).toHaveValue("");
  await expect(page.locator("[inert]")).toHaveCount(0);
  await fillListing(page, "إعلان آخر");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.goto("/my");
  await expect(page.locator(".my-item h2")).toHaveText(["إعلان آخر", "محفوظ بلا رد"]);
});

test("the form stays while offline, and comes back after the sign-in has ended", async ({ page, context }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "كتبته قبل الانقطاع");
  await context.setOffline(true);
  await save(page);
  await expect(alertOf(page)).toContainText(lost);
  await expect(page.locator("[name=headline]")).toHaveValue("كتبته قبل الانقطاع");
  await expect(page.locator("[name=category]")).toHaveValue("Apartment");
  await context.setOffline(false);

  const cookies = await context.cookies();
  await context.clearCookies();
  await save(page);
  await page.waitForURL("**/login?*");
  await expect(page.getByText("انتهت الجلسة")).toBeVisible();
  expect(new URL(page.url()).searchParams.get("next")).toBe("/my/new");

  await context.addCookies(cookies);
  await openNewListing(page);
  await expect(page.getByText(restored)).toBeVisible();
  await expect(page.locator("[name=headline]")).toHaveValue("كتبته قبل الانقطاع");

  // The next person in the same tab does not see it (ADR-0142).
  await context.clearCookies();
  await signIn(page);
  await openNewListing(page);
  await expect(page.locator("[name=headline]")).toHaveValue("");
  await expect(page.getByText(restored)).toHaveCount(0);
});

test("details typed on a draft survive a photo, and publishing saves them", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "تفاصيل كُتبت ولم تُحفظ");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const details = page.locator("form.listing-form", { has: page.locator("[name=livingArea]") });
  const kept = page.getByText("أعدنا ما كتبته هنا ولم يُحفظ بعد.");
  await ready(details);
  await expect(kept).toHaveCount(0);
  await page.fill("[name=district]", "الحمدانية");
  await page.fill("[name=livingArea]", "abc");

  // The page loads afresh to show the photo (ADR-0157).
  await page.setInputFiles("input[type=file]", { name: "flat.jpg", mimeType: "image/jpeg", buffer: await page.screenshot({ type: "jpeg" }) });
  await expect(page.locator(".photo-grid img")).toHaveCount(1);
  await expect(kept).toBeVisible();
  await expect(page.locator("[name=district]")).toHaveValue("الحمدانية");

  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("لم يُنشر الإعلان")).toBeVisible();
  await expect(page.locator("[name=livingArea]")).toBeFocused();

  // Publishing is refused after the details are saved: the form can still save again.
  await page.fill("[name=livingArea]", "120");
  await page.fill("[name=priceAmount]", "abc");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("لأن تعديلاته لم تُحفظ")).toBeVisible();
  await expect(page.locator("[name=priceAmount]")).toBeFocused();
  await page.fill("[name=priceAmount]", "46000");
  await page.route("**/publish", (route) => route.abort());
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تعذّر النشر")).toBeVisible();
  await page.unroute("**/publish");
  await page.fill("[name=totalRooms]", "4");
  await page.fill("textarea[name=description]", "كُتب في المسودة");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  await expect(page.locator("[name=district]")).toHaveValue("الحمدانية");
  await expect(page.locator("[name=livingArea]")).toHaveValue("120");
  await expect(page.locator("[name=totalRooms]")).toHaveValue("4");
  await expect(page.locator("[name=priceAmount]")).toHaveValue("46000");
  await expect(page.locator("textarea[name=description]")).toHaveValue("كُتب في المسودة");
  await expect(kept).toHaveCount(0);

  // The other form of a published listing, and dropping what was typed.
  await ready(page.locator("form.listing-form").first());
  await page.fill("[name=headline]", "عنوان لم يُحفظ");
  await page.reload();
  await expect(kept).toBeVisible();
  await expect(page.locator("[name=headline]")).toHaveValue("عنوان لم يُحفظ");
  await page.getByRole("button", { name: "تجاهل ما كتبته" }).click();
  await expect(page.locator("[name=headline]")).toHaveValue("تفاصيل كُتبت ولم تُحفظ");
  await page.reload();
  await ready(page.locator("form.listing-form").first());
  await expect(kept).toHaveCount(0);
});

test("a button pressed before the page's script has arrived does its work", async ({ page, context, browser }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "نشر قبل اكتمال الصفحة");
  await save(page);
  await page.waitForURL("**/my/listings/*");

  const early = await (await browser.newContext({ javaScriptEnabled: false, storageState: await context.storageState() })).newPage();
  await early.goto(new URL(page.url()).pathname);
  await early.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(early.locator(".status-published")).toBeVisible();
  await early.fill("[name=headline]", "عنوان جديد قبل الاكتمال");
  await early.getByRole("button", { name: "حفظ التعديلات" }).click();
  await expect(early.locator("h1")).toHaveText("عنوان جديد قبل الاكتمال");
  await early.fill("[name=district]", "الحمدانية");
  await early.getByRole("button", { name: "حفظ تفاصيل العقار" }).click();
  await expect(early.getByText("تم حفظ تفاصيل العقار.")).toBeVisible();
  await expect(early.locator("[name=district]")).toHaveValue("الحمدانية");
  await early.context().close();
});

test("the form works without the map when its files do not arrive, and the map can be asked for again", async ({ page }) => {
  await signIn(page);
  const html = await (await page.request.get("/my/new")).text();
  // The files that the page itself does not name are the ones that the map asks for.
  const isLate = (url) => url.pathname.includes("/chunks/") && !html.includes(url.pathname.replace("/_next/", ""));
  await page.route(isLate, (route) => route.abort());
  await openNewListing(page);
  await expect(page.getByText("تعذر تحميل الخريطة")).toBeVisible();
  await expect(page.locator(".incomplete-page")).toBeHidden();
  await fillListing(page, "بلا خريطة");

  await page.unroute(isLate);
  await page.getByRole("button", { name: "إعادة تحميل الخريطة" }).click();
  await expect(page.locator(".leaflet-container")).toBeVisible();
  await expect(page.locator("[name=headline]")).toHaveValue("بلا خريطة");
  await page.locator(".leaflet-container").click();
  await expect(page.getByText("تم تحديد الموقع.")).toBeVisible();
  await save(page);
  await page.waitForURL("**/my/listings/*");
});

test("what is typed as soon as the form answers is not replaced by an older state of it", async ({ page }) => {
  test.setTimeout(80_000);
  await signIn(page);
  // On a slow phone somebody types between two steps of React, which does them one message at a time.
  await page.addInitScript(() => {
    const steps = Number(sessionStorage.getItem("test_steps"));
    const post = MessagePort.prototype.postMessage;
    const field = () => document.querySelector("form.listing-form [name=headline]");
    const answers = () => Object.keys(field() ?? {}).some((key) => key.startsWith("__reactProps"));
    let done = -1;
    const type = (round) => {
      const kept = sessionStorage.getItem("diyarak_new_listing") !== null;
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value").set.call(field(), `عنوان ${round}`);
      field().dispatchEvent(new Event("input", { bubbles: true }));
      if (!kept && round < 50) return type(round + 1);
      document.querySelector("form.listing-form [name=city]").value = "حلب";
      window.typedLast = field().value;
    };
    MessagePort.prototype.postMessage = function (...given) {
      setTimeout(() => {
        if (answers() && (done += 1) === steps) type(1);
        post.apply(this, given);
      }, 20);
    };
    // React may be finished before that many steps.
    setTimeout(() => { if (done < steps) { done = steps; type(1); } }, 1_500);
  });
  for (let steps = 0; steps < 6; steps += 1) {
    await page.evaluate((value) => {
      sessionStorage.removeItem("diyarak_new_listing");
      sessionStorage.setItem("test_steps", value);
    }, steps);
    await page.goto("/my/new");
    await page.waitForFunction(() => window.typedLast);
    await page.waitForTimeout(500);
    await expect(page.locator("[name=headline]"), `after ${steps} steps`).toHaveValue(await page.evaluate(() => window.typedLast));
    await expect(page.locator("[name=city]"), `after ${steps} steps`).toHaveValue("حلب");
    await expect(page.getByText(restored)).toHaveCount(0);
  }
});

test("land is measured in dunums, also after an edit", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "أرض بالدونم", "50000");
  await page.selectOption("[name=category]", "Plot");
  await page.fill("[name=livingArea]", "2.5");
  await page.selectOption("[name=livingAreaUnit]", "Dunum");
  await expect(page.getByText("= 2,500 م²")).toBeVisible();
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const details = page.locator("form.listing-form", { has: page.locator("[name=livingArea]") });
  await expect(details.locator("[name=livingAreaUnit]")).toHaveValue("Dunum");
  await details.locator("[name=district]").fill("خان العسل");
  await details.locator("button[type=submit]").click();
  await page.waitForURL("**notice=property-updated");
  await page.reload();
  await expect(page.locator("[name=livingArea]")).toHaveValue("2.5");
  await expect(page.locator("[name=livingAreaUnit]")).toHaveValue("Dunum");
});

test("land is not asked for rooms, and a wrong choice loses nothing", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "أرض بلا غرف", "50000");
  await page.fill("[name=bedroomCount]", "3");
  await page.selectOption("[name=category]", "Plot");
  for (const name of ["totalRooms", "bedroomCount", "bathroomCount", "floorNumber", "constructionYear", "finishingLevel"])
    await expect(page.locator(`[name=${name}]`)).toBeHidden();
  await expect(page.getByLabel("مصعد")).toBeHidden();
  await expect(page.getByLabel("بئر")).toBeVisible();
  await expect(page.locator("[name=legalTitleType]")).toBeVisible();
  await page.selectOption("[name=category]", "Apartment");
  await expect(page.locator("[name=bedroomCount]")).toHaveValue("3");
  await expect(page.locator("[name=bedroomCount]")).toBeVisible();

  await page.selectOption("[name=category]", "Plot");
  await page.fill("[name=livingArea]", "500");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await expect(page.locator("[name=livingArea]")).toHaveValue("500");
  await expect(page.locator("[name=bedroomCount]")).toBeHidden();
  await expect(page.locator("[name=bedroomCount]")).toHaveValue("");
});
