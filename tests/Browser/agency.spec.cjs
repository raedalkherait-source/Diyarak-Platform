const { test, expect, signIn, ready } = require("./helpers.cjs");

const file = [
  "نوع العقار,نوع العرض,صفة المعلن,عنوان الإعلان,المحافظة,المدينة,السعر,العملة",
  'شقة,للبيع,مكتب عقاري,شقة من ملف أولى,حلب,حلب,"50,000",دولار',
  "بيت,للبيع,مكتب عقاري,بيت من ملف ثان,حمص,حمص,70000,دولار",
].join("\r\n");

test("an agency imports a file once, and a moderator refuses its verification with a reason", async ({ page, browser }) => {
  const phone = await signIn(page);
  const name = `مكتب التجربة ${phone.slice(-7)}`;
  await page.goto("/my/agency");
  const profile = page.locator("form", { has: page.locator("[name=city]") });
  await ready(profile);
  await profile.locator("[name=name]").fill(name);
  await profile.locator("[name=governorate]").selectOption("Aleppo");
  await profile.locator("[name=city]").fill("حلب");
  await profile.locator("button[type=submit]").click();
  const request = page.locator("form", { has: page.locator("[name=registrationNumber]") });
  await request.locator("[name=registrationNumber]").fill("TEST-77");
  await request.locator("button[type=submit]").click();
  await expect(request).toHaveCount(0);

  await page.goto("/my/import");
  const upload = page.locator(".import-form");
  await ready(upload);
  const csv = { name: "listings.csv", mimeType: "text/csv", buffer: Buffer.from(`\uFEFF${file}`) };
  await page.setInputFiles("#csv", csv);
  await upload.locator("button").click();
  await expect(page.getByText("الإعلانات التي حُفظت مسودات: 2")).toBeVisible();
  await page.setInputFiles("#csv", csv);
  await upload.locator("button").click();
  await expect(page.getByText("كل إعلانات الملف موجودة لديك أصلاً")).toBeVisible();

  const moderator = await (await browser.newContext()).newPage();
  await signIn(moderator, process.env.MODERATOR_PHONE);
  await moderator.goto("/admin");
  const item = moderator.locator("li.moderation-item", { hasText: name });
  const note = item.locator("[name=note]");
  await ready(item.locator("form").last());

  // While offline the reason stays, with a message (ADR-0141).
  await note.fill("السجل غير واضح");
  await moderator.context().setOffline(true);
  await item.getByRole("button", { name: "رفض" }).click();
  await expect(item.locator(".form-error")).toContainText("انقطع الاتصال");
  await moderator.context().setOffline(false);
  // Enter in the reason refuses. It used to verify the agency.
  await note.press("Enter");
  await expect(item).toHaveCount(0);
  await moderator.context().close();

  await page.goto("/my/agency");
  await expect(page.getByText("سبب الرفض: السجل غير واضح")).toBeVisible();
});
