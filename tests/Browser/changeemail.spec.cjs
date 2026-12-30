const { test, expect, newPhone, emailOf, ready, codeFor, signIn, enter, openNewListing, fillListing, save, accessible } = require("./helpers.cjs");

test("somebody with a new address takes the account along, and the old address opens it no more (ADR-0269)", async ({ browser, page }) => {
  const [old, taken, next] = [newPhone(), newPhone(), newPhone()].map(emailOf);
  const other = await browser.newContext({ ignoreHTTPSErrors: true });
  const elsewhere = await other.newPage();
  await signIn(elsewhere, taken);
  await other.clearCookies();
  await signIn(elsewhere, old);

  await signIn(page, old);
  await page.goto("/my/settings");
  const section = page.locator("section", { has: page.getByRole("heading", { name: "بريد حسابك" }) });
  await expect(section).toContainText(old);
  await ready(section.locator("form"));

  const send = async (email) => {
    await section.locator("[name=email]").fill(email);
    await section.getByRole("button", { name: "أرسل رمزاً إلى البريد الجديد" }).click();
  };
  await send(old);
  await expect(section.getByRole("alert")).toContainText("هذا بريد حسابك الآن");

  // Only whoever has the address learns that it has an account.
  await send(taken);
  await expect(section.locator("[name=code]")).toBeVisible();
  await section.locator("[name=code]").fill(await codeFor(taken, 1));
  await section.getByRole("button", { name: "غيّر بريد حسابي" }).click();
  await expect(section.getByRole("alert")).toContainText("لهذا البريد حساب آخر");

  await send(next);
  await expect(section).toContainText(next);
  await accessible(page, "the code for a new address");
  // A phone short of memory loads the page again when somebody comes back to it.
  await page.reload();
  await ready(section.locator("form"));
  await section.locator("[name=code]").fill(await codeFor(next));
  await section.getByRole("button", { name: "غيّر بريد حسابي" }).click();
  await expect(section.locator("[role=status]")).toContainText("تغيّر بريد حسابك");
  await expect(section.locator("strong")).toHaveText(next);
  await expect(page.locator(".device-item")).toHaveCount(1);
  await accessible(page, "after the change");

  // The other device is out, and the old address opens a new account.
  await elsewhere.goto("/my/settings");
  await elsewhere.waitForURL((url) => url.pathname === "/login");
  await enter(elsewhere, old);
  await elsewhere.waitForURL((url) => url.pathname.startsWith("/my"));
  await elsewhere.goto("/my/settings");
  await expect(elsewhere.locator(".device-item")).toHaveCount(1);
  await other.close();
});

test("the number that visitors call is one for all listings, and is changed in the settings (ADR-0290)", async ({ browser, page }) => {
  const phone = await signIn(page);
  await openNewListing(page);
  // Nobody has to give a number, but then nobody can be called.
  await fillListing(page, `شقة برقمين ${phone.slice(-7)}`);
  await page.fill("[name=contactPhone]", "");
  await save(page);
  await expect(page.locator(".field-error")).toContainText("أدخل رقم جوال صحيح");
  await page.fill("[name=contactPhone]", `0${phone.slice(4)}`);
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.getByText("تم نشر الإعلان")).toBeVisible();
  const listing = `/listings/${page.url().match(/[0-9a-f-]{36}/)[0]}`;
  await openNewListing(page);
  await expect(page.locator("[name=contactPhone]")).toHaveValue(phone);

  await page.goto("/my/settings#contact-phone");
  const section = page.locator("#contact-phone");
  await ready(section.locator("form"));
  await section.locator("[name=contactPhone]").fill("011 222");
  await section.getByRole("button", { name: "احفظ رقم التواصل" }).click();
  await expect(section.getByRole("alert")).toContainText("أدخل رقم جوال صحيح");
  await accessible(page, "a wrong contact number");
  const other = newPhone();
  await section.locator("[name=contactPhone]").fill(other);
  await section.getByRole("button", { name: "احفظ رقم التواصل" }).click();
  await expect(section.locator("[role=status]")).toHaveText("حفظنا رقم التواصل.");

  const visitor = await (await browser.newContext({ ignoreHTTPSErrors: true })).newPage();
  await visitor.goto(listing);
  await visitor.getByRole("button", { name: "إظهار رقم التواصل" }).first().click();
  await expect(visitor.locator(`a[href="tel:${other}"]`).first()).toBeVisible();
  // The address that opens the account is nobody else's business.
  expect(await visitor.content()).not.toContain(emailOf(phone));
  await visitor.context().close();
});
