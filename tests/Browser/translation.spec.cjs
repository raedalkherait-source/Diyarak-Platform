const { test, expect, ready, newPhone, emailOf } = require("./helpers.cjs");

/**
 * What the translation of a browser does to a page, as seen with the one of Google: two nested <font>
 * elements come before each text, and the text goes. Texts that come later are translated too, but not one
 * that it has seen. "Translated" texts are in brackets here.
 */
async function translate(page) {
  // React marks its elements a moment before the guard starts.
  await expect.poll(() => page.evaluate(() => Node.prototype.insertBefore.toString().includes("[native code]"))).toBe(false);
  await page.evaluate(() => {
    const seen = new WeakSet();
    const replace = (text) => {
      const parent = text.parentElement;
      if (!parent || seen.has(text) || !text.data.trim() || parent.closest("[translate=no], script, style, font")) return;
      const outer = document.createElement("font");
      const inner = document.createElement("font");
      inner.textContent = `[${text.data.trim()}]`;
      outer.append(inner);
      seen.add(text);
      parent.insertBefore(outer, text);
      parent.removeChild(text);
    };
    const replaceAll = (root) => {
      const texts = [];
      const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
      for (let node = root instanceof Text ? root : walker.nextNode(); node; node = walker.nextNode()) texts.push(node);
      texts.forEach(replace);
    };
    replaceAll(document.body);
    new MutationObserver((records) => records.forEach((record) => record.addedNodes.forEach(replaceAll))).observe(document.body, { childList: true, subtree: true });
  });
}

test("a translated page shows what changes on it", async ({ page }) => {
  await page.goto("/login");
  await ready(page.locator("main form"));
  await translate(page);
  await expect(page.locator("label.field")).toHaveText("[البريد الإلكتروني]");
  await page.fill("[name=email]", emailOf(newPhone()));
  await page.getByRole("button", { name: "إرسال الرمز" }).click();
  await expect(page.locator("[name=code]")).toBeVisible();
  await expect(page.locator("label.field")).toHaveText("[رمز التحقق]");
});

test("a translated text can be taken away, and something put before it", async ({ page }) => {
  await page.goto("/faq");
  // React takes the page over after its header, and would throw away a line that it does not know.
  await ready(page.locator("main .breadcrumbs a"));
  await page.evaluate(() => {
    const line = document.createElement("p");
    line.id = "line";
    window.texts = ["مكاتب", " ", "عقارات"].map((text) => line.appendChild(new Text(text)));
    document.querySelector("main").append(line);
  });
  await translate(page);
  const line = page.locator("#line");
  await expect(line).toHaveText("[مكاتب] [عقارات]");
  await page.evaluate(() => {
    document.getElementById("line").insertBefore(Object.assign(document.createElement("b"), { textContent: "جديد" }), window.texts[2]);
  });
  await expect(line).toHaveText("[مكاتب] [جديد][عقارات]");
  // Changed twice: the second time a copy is in its place.
  for (const text of ["شقق", "بيوت"]) {
    await page.evaluate((data) => (window.texts[0].data = data), text);
    await expect(line).toHaveText(`[${text}] [جديد][عقارات]`);
  }
  await page.evaluate(() => document.getElementById("line").removeChild(window.texts[0]));
  await expect(line).toHaveText("[جديد][عقارات]");
});
