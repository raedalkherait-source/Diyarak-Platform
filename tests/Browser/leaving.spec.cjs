const { test, expect, enter, signIn, ready, openNewListing, fillListing, save, emailOf } = require("./helpers.cjs");

/** A published listing of this account: its address for visitors. */
async function publish(page, headline) {
  await openNewListing(page);
  await fillListing(page, headline);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();
  return new URL(page.url()).pathname.replace("/my", "");
}

test("an owner says that a flat is sold, and deletes a draft", async ({ page, browser }) => {
  const digits = (await signIn(page)).slice(-7);
  const open = await publish(page, `شقة بيعت ${digits}`);
  const visitor = await (await browser.newContext()).newPage();
  expect((await visitor.goto(open)).status()).toBe(200);

  await page.getByText("إنهاء الإعلان نهائياً…").click();
  await page.getByRole("button", { name: "تم البيع" }).click();
  await expect(page.locator(".status-closed")).toBeVisible();
  await expect(page.getByRole("button", { name: "إعادة التفعيل" })).toHaveCount(0);

  // The link that somebody kept says so, and shows nothing of the owner.
  await visitor.goto(open);
  await expect(visitor.locator("main")).toContainText("بيع");
  await expect(visitor.locator("main")).not.toContainText(digits);
  await expect(visitor.getByRole("button", { name: "إظهار رقم التواصل" })).toHaveCount(0);

  await openNewListing(page);
  await fillListing(page, `مسودة ${digits}`);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const draft = new URL(page.url()).pathname;
  await page.getByText("حذف المسودة…").click();
  const remove = page.getByRole("button", { name: "حذف المسودة نهائياً" });
  await ready(page.locator("form", { has: page.getByText("حذف المسودة نهائياً") }));
  await remove.click();
  await page.waitForURL("**/my?notice=deleted");
  await expect(page.getByText(`مسودة ${digits}`)).toHaveCount(0);
  expect((await page.goto(draft)).status()).toBe(404);
  await visitor.context().close();
});

test("somebody takes their data along, closes the agency, and deletes the account", async ({ page, browser }) => {
  test.setTimeout(100_000);
  const phone = await signIn(page);
  const digits = phone.slice(-7);
  const open = await publish(page, `شقة الراحل ${digits}`);

  await page.goto("/my/agency");
  const agency = page.locator("form", { has: page.locator("[name=city]") });
  await ready(agency);
  await agency.locator("[name=name]").fill(`مكتب الراحل ${digits}`);
  await agency.locator("[name=city]").fill("حلب");
  await agency.locator("button[type=submit]").click();
  await expect(page.getByText("تم حفظ", { exact: false })).toBeVisible();
  const office = await page.getByRole("link", { name: "عرض صفحة المكتب العامة" }).getAttribute("href");

  await page.goto("/my/contractor");
  const profile = page.locator("form", { has: page.locator("[name=specialty]") });
  await ready(profile);
  await profile.locator("[name=name]").fill(`مقاول الراحل ${digits}`);
  await profile.locator("[name=governorate]").selectOption("Aleppo");
  await profile.locator("[name=phone]").fill(phone);
  await profile.locator("button[type=submit]").click();
  const show = page.getByRole("button", { name: "انشر ملفك" });
  await ready(page.locator("form", { has: page.getByText("انشر ملفك") }));
  await show.click();
  const contractor = await page.getByRole("link", { name: "عرض صفحتك العامة" }).getAttribute("href");

  const visitor = await (await browser.newContext()).newPage();
  for (const path of [open, office, contractor]) expect((await visitor.goto(path)).status(), path).toBe(200);
  await visitor.goto(`/search?q=${digits}`);
  await expect(visitor.getByText(`شقة الراحل ${digits}`).first()).toBeVisible();
  // The same account on another device.
  const other = await (await browser.newContext()).newPage();
  await signIn(other, phone);

  await page.goto("/my/settings");
  const arriving = page.waitForEvent("download");
  await page.getByRole("link", { name: "تنزيل نسخة من بياناتي" }).click();
  const download = await arriving;
  expect(download.suggestedFilename()).toMatch(/\.json$/);
  const chunks = [];
  for await (const chunk of await download.createReadStream()) chunks.push(chunk);
  const text = Buffer.concat(chunks).toString("utf8");
  const data = JSON.stringify(JSON.parse(text));
  for (const part of [phone, emailOf(phone), `شقة الراحل ${digits}`, `مكتب الراحل ${digits}`, `مقاول الراحل ${digits}`]) expect(data).toContain(part);

  const leave = page.locator("form", { has: page.getByText("احذف حسابي نهائياً") });
  await ready(leave);
  await leave.locator("[name=confirm]").check();
  await leave.getByRole("button").click();
  await expect(leave.getByRole("alert")).toContainText("أغلق المكتب أولاً");

  await page.goto("/my/agency");
  const close = page.locator("form", { has: page.getByText("أغلق المكتب نهائياً") });
  await ready(close);
  await close.locator("[name=confirm]").check();
  await close.getByRole("button").click();
  await page.waitForURL("**/my/agency?notice=closed");
  await expect(close).toHaveCount(0);
  expect((await visitor.goto(office)).status()).toBe(404);
  expect((await visitor.goto(open)).status()).toBe(200);

  // What the browser keeps goes too, but not its settings (ADR-0261).
  await page.goto(`/search?q=${digits}`);
  await page.goto(open);
  await page.evaluate(() => (localStorage.setItem("diyarak_notes", "{}"), localStorage.setItem("diyarak_theme", "dark")));
  const kept = () => page.evaluate(() => [...Object.keys(localStorage), ...Object.keys(sessionStorage)].filter((key) => key.startsWith("diyarak")).sort());
  await expect.poll(kept).toContain("diyarak_recent");
  // Only a deleted account erases them, not a link to the page.
  await visitor.evaluate(() => localStorage.setItem("diyarak_notes", "{}"));
  await visitor.goto("/login?accountDeleted=1");
  await ready(visitor.locator("main form"));
  expect(await visitor.evaluate(() => localStorage.getItem("diyarak_notes"))).toBe("{}");
  await page.goto("/my/settings");
  await ready(leave);
  await leave.locator("[name=confirm]").check();
  await leave.getByRole("button").click();
  await page.waitForURL("**/login?accountDeleted=1");
  await expect(page.getByText("حُذف حسابك وبياناتك نهائياً")).toBeVisible();
  await expect.poll(kept).toEqual(["diyarak_theme"]);
  for (const path of [open, contractor]) expect((await visitor.goto(path)).status(), path).toBe(404);
  await visitor.goto(`/search?q=${digits}`);
  await expect(visitor.locator("main")).toBeVisible();
  await expect(visitor.getByText(`شقة الراحل ${digits}`)).toHaveCount(0);
  await other.goto("/my");
  await expect(other).toHaveURL(/\/login/);

  // The address is free again, and begins with nothing.
  await enter(page, phone);
  await page.waitForURL((url) => url.pathname === "/my");
  await expect(page.locator("main")).not.toContainText(digits);
  await visitor.context().close();
  await other.context().close();
});
