const { test, expect, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

test("five photos arrive once and in order, although the connection is lost on the way", async ({ page, context }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "خمس صور");
  await save(page);
  await page.waitForURL("**/my/listings/*");

  const buffer = await page.screenshot({ type: "jpeg" });
  const files = [1, 2, 3, 4, 5].map((n) => ({ name: `${n}.jpg`, mimeType: "image/jpeg", buffer }));
  const sent = [];
  await page.route("**/photos/upload", async (route) => {
    const id = /name="photoId"\r\n\r\n([0-9a-f-]+)/.exec(route.request().postDataBuffer().toString("latin1"))[1];
    if (!sent.includes(id)) sent.push(id);
    if (sent.length !== 2) return route.fallback();
    // The second photo is saved, but its answer is lost, and the connection with it.
    await page.unroute("**/photos/upload");
    await page.route("**/photos/upload", (later) => {
      const laterId = /name="photoId"\r\n\r\n([0-9a-f-]+)/.exec(later.request().postDataBuffer().toString("latin1"))[1];
      if (!sent.includes(laterId)) sent.push(laterId);
      return later.fallback();
    });
    await route.fetch();
    await context.setOffline(true);
    return route.abort();
  });
  await page.setInputFiles("input[type=file]", files);

  await expect(page.getByText("صور لم تُرفع بعد: 4")).toBeVisible({ timeout: 20_000 });
  await context.setOffline(false);
  const photos = page.locator("#photos img");
  await expect(photos).toHaveCount(5, { timeout: 20_000 });
  const shown = await photos.evaluateAll((images) => images.map((image) => decodeURIComponent(image.src)));
  expect(shown.map((src) => sent.findIndex((id) => src.includes(id)))).toEqual([0, 1, 2, 3, 4]);
});

test("an upload goes on when its page is left, and does not bring people back", async ({ page }) => {
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "رفع في الخلفية");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const listing = page.url();

  const buffer = await page.screenshot({ type: "jpeg" });
  let answered = 0;
  await page.route("**/photos/upload", async (route) => {
    await new Promise((resolve) => setTimeout(resolve, 700));
    // Not with fetch(), which sends no files in WebKit.
    await route.continue();
  });
  page.on("response", (response) => response.url().endsWith("/photos/upload") && (answered += 1));
  await page.setInputFiles("input[type=file]", [1, 2].map((n) => ({ name: `${n}.jpg`, mimeType: "image/jpeg", buffer })));
  await page.locator(".logo").first().click();
  await page.waitForURL((url) => url.pathname === "/");
  await expect.poll(() => answered).toBe(2);
  await page.waitForTimeout(1000);
  expect(new URL(page.url()).pathname).toBe("/");

  await page.goto(listing);
  await expect(page.locator("#photos img")).toHaveCount(2);
});
