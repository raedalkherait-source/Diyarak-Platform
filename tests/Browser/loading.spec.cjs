const { test, expect, ready, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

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

/** Loses each matching file so many times, and lets it through then. */
async function loseTimes(page, pattern, times) {
  const asked = new Map();
  await page.route((url) => url.pathname.startsWith("/_next/static/") && pattern.test(url.pathname), async (route) => {
    const file = new URL(route.request().url()).pathname;
    asked.set(file, (asked.get(file) ?? 0) + 1);
    // Not at once: the text of the page has to be there (ADR-0144).
    await new Promise((resolve) => setTimeout(resolve, 200));
    return asked.get(file) <= times ? route.abort() : route.fallback();
  });
  return asked;
}

test("a page all of whose scripts got lost at first comes to life by itself", async ({ page }) => {
  const asked = await loseTimes(page, /\.js$/, 1);
  await page.goto("/compare");
  await expect(page.getByRole("heading", { name: "مقارنة الإعلانات" })).toBeVisible();
  await ready(page.locator(".mobile-nav-toggle"));
  await expect(banner(page)).toBeHidden();
  expect(asked.size).toBeGreaterThan(4);
});

/** A page that is just being loaded again cannot be asked, and is not styled yet. */
const styled = (page) => page.evaluate(() => getComputedStyle(document.body).margin === "0px").catch(() => false);

test("a page whose style sheet got lost twice is styled in the end", async ({ page }) => {
  const asked = await loseTimes(page, /\.css$/, 2);
  await page.goto("/compare");
  await expect.poll(() => styled(page), { timeout: 10_000 }).toBe(true);
  expect([...asked.values()][0]).toBeGreaterThanOrEqual(3);
  await expect(banner(page)).toBeHidden();
  await expect(page.locator(".mobile-nav-panel")).toBeHidden();
});

for (const part of ["app/layout", "main-app", ""]) {
  test(`scripts that got lost while the style sheet was on its way are asked for again: ${part || "all"}`, async ({ page }) => {
    await page.route((url) => /^\/_next\/static\/.*\.css$/.test(url.pathname), async (route) => {
      await new Promise((resolve) => setTimeout(resolve, 1500));
      await route.fallback();
    });
    const asked = await loseTimes(page, new RegExp(`${part}.*\\.js$`), 1);
    await page.goto("/compare");
    await ready(page.locator(".mobile-nav-toggle"));
    await expect(page.getByRole("heading", { name: "مقارنة الإعلانات" })).toBeVisible();
    await expect(banner(page)).toBeHidden();
    expect(asked.size).toBeGreaterThan(0);
  });
}

test("files that the browser still has are not taken for lost", async ({ page }) => {
  for (const visit of [() => page.goto("/compare"), () => page.goto("/faq"), () => page.goto("/compare"), () => page.reload(), () => page.goBack()]) {
    await visit();
    await ready(page.locator(".mobile-nav-toggle"));
    const again = await page.evaluate(() => performance.getEntriesByType("resource").filter((file) => file.initiatorType === "fetch" && /\/_next\/static\//.test(file.name)).map((file) => file.name));
    expect(again).toEqual([]);
  }
});

test("the page says so when a script that got lost early stays lost", async ({ page }) => {
  await page.route((url) => /^\/_next\/static\/.*\.css$/.test(url.pathname), async (route) => {
    await new Promise((resolve) => setTimeout(resolve, 1500));
    await route.fallback();
  });
  await loseTimes(page, /main-app.*\.js$/, 99);
  await page.goto("/compare");
  await expect(banner(page)).toBeVisible({ timeout: 10_000 });
});

test("a style sheet that got lost before the page could notice is asked for again", async ({ page }) => {
  // On a slow device the browser gives up on the file before the script runs that waits for that.
  await page.addInitScript(() => addEventListener("error", (event) => event.target.tagName === "LINK" && event.stopImmediatePropagation(), true));
  const asked = await loseTimes(page, /\.css$/, 1);
  await page.goto("/compare");
  await expect.poll(() => styled(page), { timeout: 10_000 }).toBe(true);
  expect([...asked.values()][0]).toBeGreaterThanOrEqual(2);
  await expect(banner(page)).toBeHidden();
});

test("a page without its style sheet stays readable, says so, and can be loaded again", async ({ page, browser }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "شقة بلا تنسيق");
  await save(page);
  await page.waitForURL((url) => /^\/my\/listings\/[0-9a-f-]{36}$/.test(url.pathname));
  await page.locator("input[type=file]").setInputFiles({ name: "a.png", mimeType: "image/png", buffer: await page.screenshot() });
  await expect(page.locator(".photo-grid img")).toBeVisible();
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  // Somebody who was here before may still have the file: Safari does not ask for it again.
  const visitor = await (await browser.newContext()).newPage();
  await loseTimes(visitor, /\.css$/, 99);
  await visitor.goto("/search");
  await expect(banner(visitor)).toBeVisible({ timeout: 10_000 });
  expect(await visitor.locator(".card-media img").first().evaluate((photo) => getComputedStyle(photo).position)).toBe("static");
  await visitor.unrouteAll();
  await banner(visitor).getByRole("link").click();
  await expect.poll(() => styled(visitor)).toBe(true);
  await expect(banner(visitor)).toBeHidden();
  await visitor.context().close();
});

test("a link leads on although the file of its page got lost twice", async ({ page }) => {
  await page.goto("/");
  await ready(page.locator(".mobile-nav-toggle"));
  const asked = await loseTimes(page, /app\/compare\/page/, 2);
  await page.locator('footer a[href="/compare"]').click();
  await expect(page.getByRole("heading", { name: "مقارنة الإعلانات" })).toBeVisible();
  expect([...asked.values()][0]).toBeGreaterThanOrEqual(3);
  await expect(page.getByRole("heading", { name: "لم يكتمل تحميل الصفحة" })).toHaveCount(0);
});

test("a file that the server no longer has is not asked for again and again", async ({ page }) => {
  await page.goto("/");
  await ready(page.locator(".mobile-nav-toggle"));
  let asked = 0;
  await page.route((url) => url.pathname.startsWith("/_next/static/") && url.pathname.includes("app/compare/page"), (route) => {
    asked++;
    return route.fulfill({ status: 404, contentType: "text/plain", body: "" });
  });
  await page.locator('footer a[href="/compare"]').click();
  await expect(page.getByRole("heading", { name: "لم يكتمل تحميل الصفحة" })).toBeVisible();
  // Once as a script, perhaps once ahead of the press, and once to learn why.
  expect(asked).toBeLessThanOrEqual(3);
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
