const { test, expect, signIn } = require("./helpers.cjs");

test.use({ hasTouch: true, isMobile: true });

const admin = ["/admin", "/admin/log", "/admin/reviews", "/admin/agencies", "/admin/prices"];
const pages = ["/", "/search", "/agencies", "/contractors", "/projects", "/prices", "/tools/estimator", "/tools/mortgage", "/contact", "/my", "/my/new", "/my/import", "/my/agency", "/my/contractor", "/my/projects", "/my/searches", "/my/settings"];

test("fingers hit what they press, and no field makes an iPhone enlarge the page", async ({ page }) => {
  await signIn(page, process.env.FOURTH_MODERATOR_EMAIL);
  for (const path of [...pages, ...admin]) {
    await page.goto(path);
    await expect(page.locator("h1").first(), path).toBeVisible();
    // The map comes later, and its buttons with it.
    if (path === "/my/new") await expect(page.locator(".leaflet-control-zoom")).toBeVisible();
    const { letters, small, plain } = await page.evaluate(() => {
      document.querySelectorAll("details").forEach((details) => (details.open = true));
      const name = (element) => `${element.tagName} ${element.className || element.closest("[class]")?.className} ${(element.name || element.textContent).trim().slice(0, 30)}`;
      const seen = (selector) => [...document.querySelectorAll(selector)].filter((element) => element.offsetParent && element.getBoundingClientRect().width > 1);
      // Links within a text are as high as its lines.
      const pressed = seen("button, a[href], summary, select, input:not([type=hidden]):not([type=file])").filter((element) => getComputedStyle(element).display !== "inline");
      return {
        // Without a style of ours a field has the corners and the low height of the browser.
        plain: seen("input:not([type=checkbox]):not([type=radio]):not([type=range]):not([type=file]), select, textarea").filter((element) => parseFloat(getComputedStyle(element).borderTopLeftRadius) < 4).map(name),
        letters: seen("input:not([type=checkbox]):not([type=radio]):not([type=range]):not([type=file]), select, textarea").filter((element) => parseFloat(getComputedStyle(element).fontSize) < 16).map(name),
        small: pressed.filter((element) => (element.closest("label") ?? element).getBoundingClientRect().height < 32).map(name),
      };
    });
    expect.soft(plain, `fields as the browser draws them on ${path}`).toEqual([]);
    expect.soft(letters, `fields with small letters on ${path}`).toEqual([]);
    expect.soft(small, `too low for a finger on ${path}`).toEqual([]);
  }
});
