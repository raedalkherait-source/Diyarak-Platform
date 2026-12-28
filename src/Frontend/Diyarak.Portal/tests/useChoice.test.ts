import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";

const root = join(__dirname, "..");
const files = ["app", "components"].flatMap((folder) =>
  readdirSync(join(root, folder), { recursive: true, encoding: "utf8" }).filter((name) => name.endsWith(".tsx")).map((name) => join(folder, name)));

describe("choices made before React has the page (ADR-0232)", () => {
  it("are not taken back by a select that React fills in", () => {
    const filledIn = files.filter((file) => /<select[^>]*\svalue=/.test(readFileSync(join(root, file), "utf8")));
    expect(files.length).toBeGreaterThan(50);
    expect(filledIn).toEqual([]);
  });
});
