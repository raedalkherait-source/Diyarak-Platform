const { test, expect } = require("./helpers.cjs");

test.use({ viewport: { width: 390, height: 664 } });

const listing = (n) => ({
  listingId: `00000000-0000-4000-8000-00000000000${n}`,
  headline: `شقة واسعة مع شرفة ${n}`,
  price: { isOnRequest: false, amount: 65000 * n, currency: "USD" },
  context: { transactionIntent: "Sell" },
  property: {
    category: "Apartment", location: { city: "دمشق", governorate: "Damascus", district: "المزة" }, livingArea: n === 2 ? { value: 2, unit: "Dunum" } : { value: 120, unit: "SquareMeter" },
    totalRooms: 4, bedroomCount: 2, bathroomCount: 1, floorNumber: -1, buildingFloorCount: 5, legalTitleType: "GreenTitleDeed",
    finishingLevel: "SuperDeluxe", features: ["Elevator", "BalconyOrTerrace"], constructionYear: 2010, parkingSpaceCount: null,
  },
  availableFromDate: "2026-01-01",
  photos: [],
});

test("a phone shows two listings beside each other, and keeps the names of the rows with more", async ({ page }) => {
  await page.route("**/api/listings/*", (route) => route.fulfill({ json: listing(Number(new URL(route.request().url()).pathname.slice(-1))) }));
  const wrapper = page.locator(".compare-table-wrapper");
  const compare = async (count) => {
    const items = Array.from({ length: count }, (_, i) => ({ id: listing(i + 1).listingId, headline: listing(i + 1).headline, price: "" }));
    await page.goto("/compare");
    await page.evaluate((stored) => localStorage.setItem("diyarak_compare", JSON.stringify(stored)), items);
    await page.reload();
    await expect(wrapper.locator("thead a")).toHaveCount(count);
  };

  await compare(2);
  await page.getByRole("button", { name: "تحويل العملة" }).click();
  await page.getByLabel("كم ليرة جديدة سعر الدولار؟").fill("118");
  await page.keyboard.press("Enter");
  await expect(wrapper.locator(".price-converted")).toHaveText(["≈ 7,670,000 ل.س جديدة", "≈ 15,340,000 ل.س جديدة"]);
  expect(await wrapper.evaluate((element) => element.scrollWidth - element.clientWidth)).toBe(0);

  // The features were shown in English until ADR-0222.
  await expect(wrapper.getByRole("row", { name: "المزايا" }).getByRole("cell").first()).toHaveText("مصعد، شرفة / تراس");
  // The second one's area is in dunums, which was shown as square metres until ADR-0227.
  await expect(wrapper.getByRole("row", { name: "المساحة" }).getByRole("cell")).toHaveText(["120 م²", "2 دونم"]);
  await expect(wrapper.getByRole("row", { name: "سعر المتر" }).getByRole("cell")).toHaveText(["542 $", "65 $"]);
  await expect(wrapper.getByRole("row", { name: "متاح من" }).getByRole("cell").first()).toHaveText("الآن");

  await compare(4);
  // One line, also on the narrowest phones.
  await page.setViewportSize({ width: 320, height: 568 });
  expect((await page.locator(".compare-bar").boundingBox()).height).toBeLessThan(80);
  await page.setViewportSize({ width: 390, height: 664 });
  const name = wrapper.getByRole("rowheader", { name: "السعر" });
  const before = await name.boundingBox();
  await wrapper.evaluate((element) => (element.scrollLeft = -200));
  await expect.poll(() => wrapper.evaluate((element) => element.scrollLeft)).toBeLessThan(-100);
  expect(Math.abs((await name.boundingBox()).x - before.x)).toBeLessThan(2);
});
