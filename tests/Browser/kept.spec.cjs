const { test, expect, signIn, enter, ready, openNewListing, fillListing, save } = require("./helpers.cjs");

/** Ends the session from another device, as somebody does who lost their phone. */
async function endSession(browser, page) {
  const other = await browser.newContext({ ignoreHTTPSErrors: true });
  await other.addCookies(await page.context().cookies());
  const settings = await other.newPage();
  await settings.goto("/my/settings");
  await settings.getByRole("button", { name: "الخروج من كل الأجهزة" }).click();
  await settings.waitForURL((url) => url.searchParams.get("signedOut") === "all");
  await other.close();
}

const back = "أعدنا ما كتبته هنا ولم يُحفظ بعد.";

test("a profile, a project and a review are not lost when the session ends before they are sent", async ({ browser, page }) => {
  test.setTimeout(90_000);
  await page.setViewportSize({ width: 390, height: 800 });
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  const at = (path) => (url) => url.pathname === path;

  await page.goto("/my/contractor");
  let form = page.locator("form", { has: page.locator("[name=specialty]") });
  await ready(form);
  await form.locator("[name=name]").fill(`مقاول ${digits}`);
  await form.locator("[name=description]").fill("ترميم وتمديدات.\nعشرون سنة خبرة.");
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=specialty]").selectOption({ index: 2 });
  const specialty = await form.locator("[name=specialty]").inputValue();
  await form.locator("[name=phone]").fill(`0${phone.slice(4)}`);
  await endSession(browser, page);
  await form.locator("button[type=submit]").click();
  await expect(page.getByText("انتهت الجلسة")).toBeVisible();
  await enter(page, phone);
  await page.waitForURL(at("/my/contractor"));
  await expect(page.getByText(back)).toBeInViewport();
  await expect(form.locator("[name=description]")).toHaveValue("ترميم وتمديدات.\nعشرون سنة خبرة.");
  await expect(form.locator("[name=specialty]")).toHaveValue(specialty);
  await form.locator("button[type=submit]").click();
  await expect(page.getByRole("button", { name: "انشر ملفك" })).toBeVisible();
  await expect(page.getByText(back)).toHaveCount(0);
  // Saving a change on the same page leaves nothing behind, although the number is kept in another form.
  await ready(form);
  await form.locator("[name=district]").fill("الحمدانية");
  await form.locator("button[type=submit]").click();
  await expect(page.getByText("تم حفظ التعديلات")).toBeVisible();
  await page.reload();
  await expect(form.locator("[name=district]")).toHaveValue("الحمدانية");
  await expect(page.getByText(back)).toHaveCount(0);
  await page.getByRole("button", { name: "انشر ملفك" }).click();
  await page.getByRole("link", { name: "عرض صفحتك العامة" }).click();
  await page.waitForURL(/\/contractors\/[0-9a-f-]+/);
  // The address can change before the page has.
  await expect(page.getByRole("heading", { level: 1 })).toHaveText(`مقاول ${digits}`);
  const profile = page.url();

  await page.goto("/my/agency");
  form = page.locator("form", { has: page.locator("[name=city]") });
  await ready(form);
  await form.locator("[name=name]").fill(`مكتب ${digits}`);
  await form.locator("[name=city]").fill("حلب");
  await page.reload();
  await expect(page.getByText(back)).toBeVisible();
  await expect(form.locator("[name=name]")).toHaveValue(`مكتب ${digits}`);
  await form.locator("button[type=submit]").click();
  await expect(page.locator("[name=registrationNumber]")).toBeVisible();
  await expect(page.getByText(back)).toHaveCount(0);

  // A project is added once, although its answer got lost and the page was loaded again.
  await page.goto("/my/projects");
  form = page.locator(".new-project form");
  await ready(form);
  await form.locator("[name=name]").fill(`أبراج ${digits}`);
  await form.locator("[name=governorate]").selectOption("Aleppo");
  await form.locator("[name=district]").fill("الفرقان");
  await form.locator("[name=totalUnits]").fill("12");
  const lose = async (route) => {
    if (route.request().method() !== "POST") return route.fallback();
    await route.fetch({ maxRedirects: 0 });
    return route.abort();
  };
  await page.route("**/my/projects", lose);
  await form.locator("button[type=submit]").click();
  await expect(form.getByRole("alert")).toBeVisible();
  await page.unroute("**/my/projects", lose);
  await page.reload();
  await expect(page.locator(".my-list > li")).toHaveCount(1);
  await expect(page.getByText(back)).toHaveCount(0);
  await expect(form.locator("[name=name]")).toHaveValue("");
  // An edit comes back in its folded form.
  const edit = page.locator(".my-list form", { has: page.locator("[name=totalUnits]") });
  await page.getByText("تعديل المشروع").click();
  await ready(edit);
  await edit.locator("[name=description]").fill("برجان قرب الحديقة.");
  await page.reload();
  await expect(edit.locator("[name=description]")).toBeVisible();
  await expect(edit.locator("[name=description]")).toHaveValue("برجان قرب الحديقة.");
  await edit.locator("button[type=submit]").click();
  await expect(page.getByText("تم حفظ التعديلات.")).toBeVisible();
  await expect(page.getByText(back)).toHaveCount(0);

  // A customer writes a review, and somebody else who signs in instead does not get to see it.
  const context = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 390, height: 800 } });
  const customer = await context.newPage();
  const customerPhone = await signIn(customer);
  await customer.goto(profile);
  const review = customer.locator("form.review-form");
  await ready(review);
  await review.getByText("★").or(review.getByText("☆")).nth(3).click();
  await review.locator("[name=comment]").fill("عمل نظيف وفي موعده.");
  await endSession(browser, customer);
  await review.getByRole("button", { name: "أرسل التقييم" }).click();
  await expect(customer.getByText("انتهت الجلسة")).toBeVisible();
  await enter(customer);
  await customer.waitForURL(profile);
  await ready(review);
  await expect(review.locator("[name=comment]")).toHaveValue("");
  await customer.context().clearCookies();
  await signIn(customer, customerPhone);
  await customer.goto(profile);
  await expect(customer.getByText(back)).toBeInViewport();
  await expect(review.locator("[name=comment]")).toHaveValue("عمل نظيف وفي موعده.");
  await expect(review.getByRole("radio", { name: "4 نجوم" })).toBeChecked();
  await review.getByRole("button", { name: "أرسل التقييم" }).click();
  await expect(customer.getByText("تم إرسال تقييمك")).toBeVisible();
  await context.close();

  // The owner's answer comes back too.
  await page.goto(`${profile}#reviews`);
  await page.getByText("ردّ على هذا التقييم").click();
  const reply = page.locator("form", { has: page.locator("[name=reply]") });
  await ready(reply);
  await reply.locator("[name=reply]").fill("شكراً لثقتك.");
  await page.reload();
  await expect(reply.locator("[name=reply]")).toBeVisible();
  await expect(reply.locator("[name=reply]")).toHaveValue("شكراً لثقتك.");
  await reply.getByRole("button", { name: "انشر الرد" }).click();
  await expect(page.getByText("نُشر ردك.")).toBeVisible();
  await expect(page.getByText(back)).toHaveCount(0);
});

test("a form that the browser once sent without the session asks for no new code (ADR-0318)", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "طلب بلا جلسة");
  let sent = false;
  await page.route("**/my/new", (route) => {
    const request = route.request();
    if (request.method() !== "POST" || sent) return route.fallback();
    sent = true;
    return route.continue({ headers: { ...request.headers(), "x-test-without-cookies": "1" } });
  });
  await save(page);
  await expect(page.getByText("أعدنا ما كتبته في هذا النموذج ولم يُحفظ بعد.")).toBeVisible();
  expect(new URL(page.url()).pathname).toBe("/my/new");
  await expect(page.locator("[name=headline]")).toHaveValue("طلب بلا جلسة");
  await ready(page.locator("form.listing-form"));
  await save(page);
  await page.waitForURL("**/my/listings/*");
});
