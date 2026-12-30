const { test, expect, signIn } = require("./helpers.cjs");

// The site leaves out what headless browsers tell.
const userAgent = "Mozilla/5.0 (Linux; Android 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/80.0.3987.99 Mobile Safari/537.36";

test("a moderator learns that a page failed for somebody", async ({ page, browser }) => {
  const visitor = await browser.newContext({ userAgent, serviceWorkers: "block" });
  const theirs = await visitor.newPage();
  await signIn(theirs);
  await theirs.addInitScript(() => {
    crypto.randomUUID = () => {
      throw new TypeError("a missing function");
    };
  });
  await theirs.goto("/my/new");
  await expect(theirs.getByRole("heading", { name: "حدث خطأ غير متوقع" })).toBeVisible();
  await visitor.close();

  await signIn(page, process.env.THIRD_MODERATOR_EMAIL, "/admin");
  await page.getByText("صفحات تعطلت عند زوار").click();
  await expect(page.locator("details.system-problems li")).toHaveText(/^\/my\/new — Chrome 80 — (مرة واحدة|مرتين)$/);
});
