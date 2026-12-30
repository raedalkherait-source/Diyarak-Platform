const { test, expect, signIn, enter, newPhone, emailOf, ready, accessible } = require("./helpers.cjs");

test("an administrator starts the transfer of an account, which its owner stops by signing in (ADR-0270)", async ({ page, browser }) => {
  test.setTimeout(80_000);
  const [old, next] = [newPhone(), newPhone()].map(emailOf);
  const owner = await (await browser.newContext()).newPage();
  await signIn(owner, old);

  await signIn(page, process.env.TENTH_MODERATOR_EMAIL, "/admin");
  await page.getByRole("link", { name: "نقل الحسابات" }).click();
  await expect(page.getByRole("heading", { name: "نقل الحسابات" })).toBeVisible();
  const start = page.locator("form", { has: page.locator("[name=oldEmail]") });
  await ready(start);
  await start.locator("[name=oldEmail]").fill(emailOf(newPhone()));
  await start.locator("[name=newEmail]").fill(next);
  await start.locator("[name=reason]").fill("اتصلت به وعرف إعلاناته");
  await start.getByRole("button", { name: "ابدأ النقل" }).click();
  await expect(start.getByRole("alert")).toContainText("لا يفتح البريد القديم أي حساب");
  // What was typed is still there.
  await expect(start.locator("[name=newEmail]")).toHaveValue(next);
  await start.locator("[name=oldEmail]").fill(old);
  await start.getByRole("button", { name: "ابدأ النقل" }).click();
  await expect(page.getByText("بدأ النقل، وأرسلنا تنبيهاً", { exact: false })).toBeVisible();
  const waiting = page.locator("li.moderation-item", { hasText: old });
  await expect(waiting).toContainText(next);
  await accessible(page);

  // The new address cannot sign up in the meantime.
  const early = await (await browser.newContext()).newPage();
  await early.goto("/login");
  await enter(early, next);
  await expect(early.getByRole("alert").filter({ hasText: "ننقل حسابك إلى هذا البريد" })).toBeVisible();
  await early.context().close();

  await owner.context().clearCookies();
  await signIn(owner, old);
  await page.reload();
  await expect(waiting).toHaveCount(0);
  await page.goto("/admin/log");
  await expect(page.locator(".moderation-log-item", { hasText: "بدء نقل حساب إلى بريد آخر" }).filter({ hasText: old })).toContainText("اتصلت به وعرف إعلاناته");
  await owner.context().close();
});
