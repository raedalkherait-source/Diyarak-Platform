import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { expect, it } from "vitest";

const root = join(__dirname, "..");
const files = (folder: string, ending: string) =>
  readdirSync(join(root, folder), { recursive: true, encoding: "utf8" })
    .filter((name) => name.endsWith(ending))
    .map((name) => ({ name, text: readFileSync(join(root, folder, name), "utf8") }));

/** Names without a style that say what something is, for the browser tests or for whoever reads the page. */
const withoutStyle = ["feature-panel", "save-search", "star-rating", "uploader"];

it("every class name in the pages has a style, so that no form stands without one (ADR-0184)", () => {
  const css = files("app", ".css").map(({ text }) => text.replace(/\/\*[\s\S]*?\*\//g, "")).join("\n");
  const styled = new Set([...css.matchAll(/\.([A-Za-z][\w-]*)/g)].map((match) => match[1]!));
  const missing = [...files("app", ".tsx"), ...files("components", ".tsx")].flatMap(({ name, text }) =>
    [...text.matchAll(/className="([^"]*)"/g)]
      .flatMap((match) => match[1]!.split(/\s+/))
      .filter((used) => used !== "" && !styled.has(used) && !withoutStyle.includes(used))
      .map((used) => `${name}: ${used}`));

  expect(styled.size).toBeGreaterThan(200);
  expect(missing).toEqual([]);
});
