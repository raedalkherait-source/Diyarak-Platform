const { test, expect, ready, signIn } = require("./helpers.cjs");

const banner = (page) => page.locator(".incomplete-page");

/** Keeps one file of a page from arriving, until the returned function is called. */
async function loseFile(page, part, moment = () => new Promise((resolve) => setTimeout(resolve, 200))) {
  const isLost = (url) => url.pathname.startsWith("/_next/") && url.pathname.includes(part);
  // A file is lost on its way: after the text of the page, which asks for it.
  await page.route(isLost, async (route) => {
    await moment();
    await route.abort();
  });
  return () => page.unroute(isLost);
}

test("the error page opens the page when the connection is back", async ({ page }) => {
  await signIn(page);
  const arrive = await loseFile(page, "app/my/new/page");
  await page.locator('main a[href="/my/new"]').first().click();
  await expect(page.getByRole("heading", { name: "لم يكتمل تحميل الصفحة" })).toBeVisible();
  await expect(banner(page)).toBeHidden();
  await arrive();
  await page.getByRole("button", { name: "إعادة المحاولة" }).click();
  await expect(page.locator("form.listing-form")).toBeVisible();
});

test("a page opened by its address leads to the error page when its own file does not arrive", async ({ page }) => {
  // Once React has started: before that, nobody waits for the file yet, and the banner tells (below).
  const arrive = await loseFile(page, "app/compare/page", () => ready(page.locator(".mobile-nav-toggle")));
  await page.goto("/compare");
  await expect(page.getByRole("heading", { name: "لم يكتمل تحميل الصفحة" })).toBeVisible();
  await expect(banner(page)).toBeHidden();
  await arrive();
  await page.getByRole("button", { name: "إعادة المحاولة" }).click();
  await expect(page.getByRole("heading", { name: "مقارنة الإعلانات" })).toBeVisible();
});

test("a page whose own file is lost before the others arrive says that it is incomplete", async ({ page }) => {
  const arrive = await loseFile(page, "app/compare/page");
  await page.route((url) => /\/_next\/.*(webpack|main-app)/.test(url.pathname), async (route) => {
    await banner(page).waitFor();
    await route.continue();
  });
  await page.goto("/compare");
  await ready(page.locator(".mobile-nav-toggle"));
  await expect(banner(page)).toBeVisible();
  await arrive();
  await page.unrouteAll();
  await banner(page).getByRole("link").click();
  await expect(page.getByRole("heading", { name: "مقارنة الإعلانات" })).toBeVisible();
  await expect(banner(page)).toBeHidden();
});

// Without the files that all pages share, React does not start at all.
for (const [path, part] of [["/search", "main-app"], ["/login", "webpack"]]) {
  test(`${path} says that it is incomplete when a file does not arrive, and can be loaded again`, async ({ page }) => {
    const arrive = await loseFile(page, part);
    await page.goto(path);
    await expect(banner(page)).toBeVisible();
    await arrive();
    await banner(page).getByRole("link").click();
    await expect(page.locator("h1")).toBeVisible();
    await expect(banner(page)).toBeHidden();
  });
}

test("a link whose page arrives but does not appear is opened by the browser", async ({ page }) => {
  // The fault itself comes about once in a few hundred presses, so the address is held back instead.
  await page.addInitScript(() => {
    history.pushState = () => {};
  });
  await page.goto("/search?bedroomCountMin=50&sort=newest");
  await page.getByRole("link", { name: "الرئيسية" }).first().click();
  await page.waitForURL((url) => url.pathname === "/", { timeout: 10_000 });
  await expect(page.locator("h1")).toBeVisible();
});
