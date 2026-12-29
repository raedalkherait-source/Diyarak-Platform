const { test, expect, newPhone, ready, codeFor, signIn, enter, accessible } = require("./helpers.cjs");

test("somebody with a new number takes the account along, and the old number opens it no more (ADR-0269)", async ({ browser, page }) => {
  const [old, taken, next] = [newPhone(), newPhone(), newPhone()];
  const other = await browser.newContext({ ignoreHTTPSErrors: true });
  const elsewhere = await other.newPage();
  await signIn(elsewhere, taken);
  await other.clearCookies();
  await signIn(elsewhere, old);

  await signIn(page, old);
  await page.goto("/my/settings");
  const section = page.locator("section", { has: page.getByRole("heading", { name: "رقم حسابك" }) });
  await expect(section).toContainText(old);
  await ready(section.locator("form"));

  const send = async (phone) => {
    await section.locator("[name=phone]").fill(phone);
    await section.getByRole("button", { name: "أرسل رمزاً إلى الرقم الجديد" }).click();
  };
  await send(old);
  await expect(section.getByRole("alert")).toContainText("هذا رقم حسابك الآن");

  // Only whoever has the number learns that it has an account.
  await send(taken);
  await expect(section.locator("[name=code]")).toBeVisible();
  await section.locator("[name=code]").fill(await codeFor(taken, 1));
  await section.getByRole("button", { name: "غيّر رقم حسابي" }).click();
  await expect(section.getByRole("alert")).toContainText("لهذا الرقم حساب آخر");

  await send(next);
  await expect(section).toContainText(next);
  await accessible(page, "the code for a new number");
  // A phone short of memory loads the page again when somebody comes back to it.
  await page.reload();
  await ready(section.locator("form"));
  await section.locator("[name=code]").fill(await codeFor(next));
  await section.getByRole("button", { name: "غيّر رقم حسابي" }).click();
  await expect(section.getByRole("status")).toContainText("تغيّر رقم حسابك");
  await expect(section.locator("strong")).toHaveText(next);
  await expect(page.locator(".device-item")).toHaveCount(1);
  await accessible(page, "after the change");

  // The other device is out, and the old number opens a new account.
  await elsewhere.goto("/my/settings");
  await elsewhere.waitForURL((url) => url.pathname === "/login");
  await enter(elsewhere, old);
  await elsewhere.waitForURL((url) => url.pathname.startsWith("/my"));
  await elsewhere.goto("/my/settings");
  await expect(elsewhere.locator(".device-item")).toHaveCount(1);
  await other.close();
});
