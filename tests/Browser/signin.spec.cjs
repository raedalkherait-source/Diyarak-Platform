const { test, expect, newPhone, ready, codeFor } = require("./helpers.cjs");

const send = (page) => page.getByRole("button", { name: "إرسال الرمز", exact: true }).click();

test("somebody who comes back from their messages goes on with the code, also after a wrong number", async ({ page }) => {
  const [wrong, phone] = [newPhone(), newPhone()];
  await page.goto("/login?next=/my/new");
  await ready(page.locator("main form"));
  await page.fill("[name=phone]", wrong);
  await send(page);
  await page.getByRole("button", { name: "تغيير الرقم" }).click();
  await expect(page.locator("input[type=tel]")).toHaveValue(wrong);
  await page.fill("input[type=tel]", phone);
  await send(page);
  await expect(page.locator("main form")).toContainText(phone);

  // A phone short of memory loads the page again when somebody comes back to it.
  await page.reload();
  await ready(page.locator("main form"));
  await expect(page.locator("main form")).toContainText(phone);
  await page.fill("[name=code]", `رمز التحقق في ديارك: ${await codeFor(phone)}\nلا تشارك هذا الرمز مع أحد.`);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await page.waitForURL((url) => url.pathname === "/my/new");

  expect((await page.context().cookies()).map((cookie) => cookie.name)).not.toContain("diyarak_code_phone");
});
