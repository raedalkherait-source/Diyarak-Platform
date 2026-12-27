const { test, expect, signIn, ready } = require("./helpers.cjs");

test("a message from the contact page reaches a moderator, who closes it", async ({ page, browser }) => {
  const digits = String(Date.now()).slice(-7);
  const text = `السطر الأول ${digits}\nالسطر الثاني`;
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/contact");
  const form = page.locator(".contact-form");
  await ready(form);
  await form.locator("[name=name]").fill(`سامر ${digits}`);
  await form.locator("[name=contact]").fill("٠٩١٢ ٣٤٥");
  await form.locator("[name=topic]").selectOption("Complaint");
  await form.locator("[name=message]").fill(text);

  // Nobody could answer half a number.
  await form.getByRole("button").click();
  await expect(form.getByRole("alert")).toContainText("لا يمكننا الرد على هذا العنوان");
  await form.locator("[name=contact]").fill("٠٩١٢ ٣٤٥ ٦٧٨");

  // Without a connection what was typed stays, and the second press sends it.
  await page.context().setOffline(true);
  await form.getByRole("button").click();
  await expect(form.getByRole("alert")).toContainText("انقطع الاتصال");
  await expect(form.locator("[name=message]")).toHaveValue(text);
  await expect(form.locator("[name=topic]")).toHaveValue("Complaint");
  await page.context().setOffline(false);
  await form.getByRole("button").click();
  await expect(page.getByText("وصلت رسالتك إلى فريق ديارك")).toBeVisible();

  const moderator = await (await browser.newContext()).newPage();
  await moderator.setViewportSize({ width: 390, height: 844 });
  await signIn(moderator, process.env.SIXTH_MODERATOR_PHONE, "/admin");
  await moderator.getByRole("link", { name: /الرسائل · تنتظر الرد/ }).click();
  const item = moderator.locator("li.panel", { hasText: `سامر ${digits}` });
  await expect(item).toContainText("شكوى");
  await expect(item.locator(".message-text")).toHaveText(text, { useInnerText: true });
  await expect(item.getByRole("link", { name: "الرد عبر واتساب" })).toHaveAttribute("href", "https://wa.me/963912345678");
  await ready(item.locator("form"));
  await item.getByRole("button", { name: "إغلاق وحذف" }).click();
  await expect(item).toHaveCount(0);
  await moderator.goto("/admin/log");
  await expect(moderator.getByText("إغلاق رسالة").first()).toBeVisible();
  await moderator.context().close();
});
