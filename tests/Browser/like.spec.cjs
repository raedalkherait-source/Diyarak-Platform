const { test, expect, signIn, ready, newListing, openNewListing, fillListing, save } = require("./helpers.cjs");

test("a new listing starts from one that the publisher has", async ({ page, browser }) => {
  test.setTimeout(80_000);
  await signIn(page);
  await openNewListing(page);
  await fillListing(page, "شقة في الطابق الأول", "45000");
  await page.fill("[name=district]", "الشهباء");
  await page.fill("[name=bedroomCount]", "3");
  await page.selectOption("[name=floorNumber]", "1");
  await page.getByLabel("مصعد").check();
  await page.locator("[name=allowWhatsApp]").uncheck();
  await save(page);
  await page.waitForURL("**/my/listings/*");
  const first = new URL(page.url()).pathname;
  await page.getByRole("button", { name: "نشر الإعلان" }).click();
  await expect(page.locator(".status-published")).toBeVisible();

  const link = page.getByRole("link", { name: "إعلان جديد بهذه البيانات" });
  await link.click();
  await page.waitForURL("**/my/new?like=*");
  await ready(newListing(page));
  await expect(page.getByRole("status")).toContainText("نسخنا بيانات إعلانك «شقة في الطابق الأول» من دون صوره");
  for (const [name, value] of [["headline", ""], ["category", "Apartment"], ["city", "حلب"], ["district", "الشهباء"], ["bedroomCount", "3"], ["floorNumber", "1"], ["priceAmount", "45000"]])
    await expect(page.locator(`[name=${name}]`)).toHaveValue(value);
  await expect(page.getByLabel("مصعد")).toBeChecked();
  await expect(page.locator("[name=allowCalls]")).toBeChecked();
  await expect(page.locator("[name=allowWhatsApp]")).not.toBeChecked();

  // A press that changes nothing is not something typed: the plain form is empty.
  await page.locator("[name=headline]").click();
  await page.waitForTimeout(200);
  await openNewListing(page);
  await expect(page.locator("[name=city]")).toHaveValue("");
  await page.goBack();
  await ready(newListing(page));

  // What was changed outlasts a reload.
  await page.selectOption("[name=floorNumber]", "2");
  await page.fill("[name=priceAmount]", "47000");
  await page.reload();
  await ready(newListing(page));
  await expect(page.getByRole("button", { name: "ابدأ من بيانات «شقة في الطابق الأول»" })).toBeVisible();
  await expect(page.locator("[name=floorNumber]")).toHaveValue("2");
  await expect(page.locator("[name=city]")).toHaveValue("حلب");

  // Without a headline of its own it is not saved.
  await save(page);
  await expect(page.locator(".field-error")).toHaveText("العنوان بين 5 و 120 حرفاً.");
  await page.fill("[name=headline]", "شقة في الطابق الثاني");
  await save(page);
  await page.waitForURL("**/my/listings/*");
  expect(new URL(page.url()).pathname).not.toBe(first);
  await expect(page.locator("h1")).toHaveText("شقة في الطابق الثاني");
  await expect(page.locator("form.listing-form [name=floorNumber]")).toHaveValue("2");
  await expect(page.locator("form.listing-form [name=district]")).toHaveValue("الشهباء");
  await page.goto(first);
  await expect(page.locator("h1")).toHaveText("شقة في الطابق الأول");
  await expect(page.locator("form.listing-form [name=floorNumber]")).toHaveValue("1");

  // Also from one that has ended.
  await page.getByText("إنهاء الإعلان نهائياً…").click();
  await page.getByRole("button", { name: "تم البيع" }).click();
  await expect(page.locator(".status-closed")).toBeVisible();
  await link.click();
  await page.waitForURL("**/my/new?like=*");
  await ready(newListing(page));
  await expect(page.locator("[name=district]")).toHaveValue("الشهباء");
  await expect(page.locator("[name=allowCalls]")).toBeChecked();

  // Nobody else can read a listing this way.
  const address = page.url();
  const other = await browser.newContext({ ignoreHTTPSErrors: true });
  const stranger = await other.newPage();
  await signIn(stranger);
  await stranger.goto(address);
  await expect(stranger.locator("form.listing-form")).toHaveCount(0);
  await expect(stranger.getByText("الشهباء")).toHaveCount(0);
  await other.close();
});
