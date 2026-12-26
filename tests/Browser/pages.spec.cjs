const { test, expect, signIn, mismatch } = require("./helpers.cjs");

const open = ["/", "/search", "/prices", "/projects", "/contractors", "/tools", "/tools/estimator", "/tools/mortgage", "/compare", "/faq", "/privacy", "/contact", "/login"];
const own = ["/my", "/my/new", "/my/agency", "/my/contractor", "/my/favorites", "/my/import", "/my/projects", "/my/searches", "/my/settings"];

/** Each page opens without an error, has one title, and is no wider than a small phone. */
async function check(page, paths) {
  await page.setViewportSize({ width: 320, height: 640 });
  const refused = [];
  let opened = [];
  const differ = new Set();
  // A late error can belong to the page before.
  page.on("pageerror", (error) => mismatch.test(String(error)) && opened.slice(-2).forEach((path) => differ.add(path)));
  page.on("console", (message) => message.text().includes("Content Security Policy") && refused.push(message.text()));
  for (const path of paths) {
    opened.push(path);
    const response = await page.goto(path);
    expect.soft(response.status(), path).toBe(200);
    await expect.soft(page.locator("h1"), path).toHaveCount(1);
    // The content arrives hidden, and has no width until it is shown.
    await expect(page.locator("h1").first(), path).toBeVisible();
    expect.soft(await page.evaluate(() => document.documentElement.scrollWidth), `width of ${path}`).toBeLessThanOrEqual(320);
  }
  expect(refused).toEqual([]);

  await page.waitForTimeout(300);
  const again = [...differ];
  differ.clear();
  for (const path of again) {
    opened = [path];
    await page.goto(path);
    await page.waitForTimeout(500);
  }
  expect([...differ], "pages that differ from what the server sent").toEqual([]);
}

test("the public pages open and fit a small phone", ({ page }) => check(page, open));

test("the pages of an account open and fit a small phone", async ({ page }) => {
  await signIn(page);
  await check(page, own);
});
