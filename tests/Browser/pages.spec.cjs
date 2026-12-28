const { test, expect, signIn, mismatch, accessible } = require("./helpers.cjs");

const open = ["/", "/search", "/prices", "/projects", "/agencies", "/contractors", "/tools", "/tools/estimator", "/tools/mortgage", "/compare", "/faq", "/privacy", "/terms", "/contact", "/login"];
const own = ["/my", "/my/new", "/my/agency", "/my/contractor", "/my/favorites", "/my/import", "/my/projects", "/my/searches", "/my/settings"];

/** Each page opens without an error, has one title, and is no wider than the screen. */
async function check(page, paths, width = 320) {
  await page.setViewportSize({ width, height: 640 });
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
    expect.soft(await page.evaluate(() => document.documentElement.scrollWidth), `width of ${path}`).toBeLessThanOrEqual(width);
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

// Whoever cannot see the page, or not its colours, uses it too (ADR-0264).
for (const colorScheme of ["light", "dark"]) {
  test(`the pages can be read out, and their text stands out: ${colorScheme}`, async ({ page }) => {
    test.setTimeout(90_000);
    await page.emulateMedia({ colorScheme, reducedMotion: "reduce" });
    const visit = async (paths) => {
      for (const path of paths) {
        await page.goto(path);
        await expect(page.locator("h1").first(), path).toBeVisible();
        await accessible(page, path);
      }
    };
    await visit(open);
    await page.getByRole("button", { name: "إرسال الرمز" }).click();
    await signIn(page);
    await visit(own);
  });
}

// Just wide enough for two columns, where they are the narrowest.
test("the pages fit a tablet", async ({ page }) => {
  await signIn(page);
  await check(page, [...open.filter((path) => path !== "/login"), ...own], 910);
});
