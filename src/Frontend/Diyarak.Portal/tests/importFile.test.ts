import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { importColumns, importProblemText, importRepeatedText } from "@/lib/importFile";
import {
  categoryLabels, commercialSubtypeLabels, featureLabels, finishingLevelLabels, governorateLabels, legalTitleLabels, publishingRoleLabels,
  rentPeriodLabels, transactionIntentLabels,
} from "@/lib/labels";
import { importTemplate } from "@/lib/importTemplate";

const api = join(__dirname, "../../../Application/Diyarak.Market.Application/BulkImport");
const words = readFileSync(join(api, "ImportWords.cs"), "utf8");

/** One file of the ready workbook, which holds them uncompressed. */
function part(name: string): string {
  const text = new TextDecoder().decode(importTemplate());
  const start = text.indexOf(`${name}<?xml`);
  expect(start).toBeGreaterThan(0);
  return text.slice(start + name.length, text.indexOf("PK", start));
}

const allLabels = [
  categoryLabels, commercialSubtypeLabels, finishingLevelLabels, governorateLabels, legalTitleLabels, publishingRoleLabels,
  rentPeriodLabels, transactionIntentLabels,
];

describe("import files", () => {
  it("the API reads every name that the page and the ready file use", () => {
    for (const [name, { label }] of Object.entries(importColumns)) expect(words).toContain(`("${name}", ["${name}", "${label}"`);
    for (const labels of allLabels)
      for (const [name, label] of Object.entries(labels)) expect(words).toContain(`.${name}, ["${label}"`);
    for (const [name, label] of Object.entries(featureLabels)) expect(words).toContain(`.${name}, ["${label}"`);
    for (const word of ["دولار", "ليرة سورية جديدة", "يورو", "نعم", "لا"]) expect(words).toContain(`"${word}"`);
  });

  it("the ready file has one example with a cell for each column but those of commercial properties and rents", () => {
    const sheet = part("xl/worksheets/sheet1.xml");
    const rows = [...sheet.matchAll(/<row [^>]*>(.*?)<\/row>/g)].map(([, row]) => [...row!.matchAll(/<c r="([A-Z]+\d)".*?<(?:t|v)>(.+?)</g)].map(([, at, text]) => [at, text]));
    expect(rows).toHaveLength(2);
    expect(rows[0]!.map(([, text]) => text)).toEqual(Object.values(importColumns).map(({ label }) => label));
    expect(rows[1]!.map(([at]) => at)).toEqual([..."ABCDEFGHIJKLMNOPQSTUWXYZ", "AA"].map((column) => `${column}2`));
  });

  it("the ready file offers the words that the API reads, and room for 200 listings", () => {
    const lists = part("xl/worksheets/sheet2.xml");
    const rules = [...part("xl/worksheets/sheet1.xml").matchAll(/<dataValidation .*?<\/dataValidation>/g)].map(([rule]) => rule);
    expect(rules).toHaveLength(27);
    expect(rules.at(-2)).toContain('sqref="Z2:');
    expect(rules.at(-1)).toContain('sqref="AA2:AA');
    const chosen = rules.flatMap((rule) => {
      const [, column, last] = /<formula1>Lists!\$([A-Z]+)\$1:\$\1\$(\d+)</.exec(rule) ?? [];
      if (!column) return [];
      const all = [...lists.matchAll(new RegExp(`<c r="${column}(\\d+)".*?<t>(.+?)</t>`, "g"))];
      expect(all.map(([, row]) => row)).toEqual(Array.from({ length: Number(last) }, (_, i) => String(i + 1)));
      return [column, ...all.map(([, , word]) => word!)];
    });
    expect(chosen.filter((word) => /^[A-Z]$/.test(word)).join("")).toBe("ABCEPQRUVWXYZ");
    expect(chosen).toEqual(expect.arrayContaining(allLabels.flatMap(Object.values)));
    for (const word of chosen.filter((word) => word.length > 1)) expect(words).toContain(`"${word}"`);
    for (const rule of rules) {
      expect(rule).toMatch(/sqref="([A-Z]+)2:(?:\1)202"/);
      // Excel calls the whole file damaged when a text is longer.
      expect(/ prompt="([^"]+)"/.exec(rule)![1]!.length).toBeLessThanOrEqual(255);
      expect(/ error="([^"]+)"/.exec(rule)![1]!.length).toBeLessThanOrEqual(225);
      expect(/ promptTitle="([^"]+)"/.exec(rule)![1]!.length).toBeLessThanOrEqual(32);
    }
  });

  it("rows left out are counted, and the first ten named", () => {
    expect(importRepeatedText([4])).toBe("إعلانات موجودة لديك أصلاً ولم نكررها: 1 (الصف 4).");
    const many = importRepeatedText(Array.from({ length: 12 }, (_, i) => i + 2));
    expect(many).toContain(": 12 (الصفوف 2، 3،");
    expect(many).toContain("11، وغيرها).");
  });

  it("mistakes name the row, the column and what is accepted", () => {
    expect(importProblemText({ row: 4, column: "category", value: "قلعة" })).toMatch(/^الصف 4: «قلعة» غير مقبول في عمود «نوع العقار»\. المقبول: شقة، /);
    expect(importProblemText({ row: 5, column: "city", value: null })).toContain("عمود «المدينة» فارغ");
    expect(importProblemText({ row: 6, column: "columns", value: null })).toContain("خانات أكثر من الأعمدة");
    expect(importProblemText({ row: 7, column: "headline", value: "ش".repeat(200) }).length).toBeLessThan(130);
  });
});
