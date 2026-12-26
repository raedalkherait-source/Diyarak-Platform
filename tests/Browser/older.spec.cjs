const { test, expect, signIn, openNewListing, fillListing, save } = require("./helpers.cjs");

/** Takes away what phones without updates lack (ADR-0167). The layout can only be seen in a real old browser. */
test("somebody with an old phone signs in and saves a listing", async ({ page }) => {
  await page.addInitScript(() => {
    delete SubmitEvent.prototype.submitter;
    delete Crypto.prototype.randomUUID;
    delete Object.hasOwn;
    delete Array.prototype.at;
    const NewFormData = FormData;
    window.FormData = function (form) {
      return form ? new NewFormData(form) : new NewFormData();
    };
    FormData.prototype = NewFormData.prototype;
    const observe = PerformanceObserver.prototype.observe;
    PerformanceObserver.prototype.observe = function (options) {
      if (!options.entryTypes) throw new TypeError("required member entryTypes is undefined");
      observe.call(this, options);
    };
  });
  await signIn(page);
  // Our pages use these only when they have something to show.
  expect(await page.evaluate(() => [Object.hasOwn({ a: 1 }, "a"), Object.hasOwn({}, "toString"), [1, 2].at(-1), [1, 2].at(0), [].at(-1)])).toEqual([true, false, 2, 1, undefined]);
  await openNewListing(page);
  await fillListing(page, "من هاتف قديم");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  await expect(page.getByRole("button", { name: "نشر الإعلان" })).toBeVisible();
});
