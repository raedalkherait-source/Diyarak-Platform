import { readFileSync } from "node:fs";
import { expect, it } from "vitest";
import { profileChangeLabels } from "../lib/profileChanges";

it("names every change that the API can tell", () => {
  const source = readFileSync("../../Modules/Diyarak.Market.Company/ProfileChanges.cs", "utf8");
  const names = [...(/enum ProfileChange\s*\{([^}]*)\}/.exec(source)?.[1] ?? "").matchAll(/(\w+) = [1-9]/g)].map((match) => match[1]);
  expect(names.length).toBeGreaterThan(0);
  expect(Object.keys(profileChangeLabels)).toEqual(names);
});
