import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { importColumns, importProblemText, importRepeatedText, importTemplate } from "@/lib/importFile";
import { categoryLabels, governorateLabels, publishingRoleLabels, transactionIntentLabels } from "@/lib/labels";

const api = join(__dirname, "../../../Application/Diyarak.Market.Application/BulkImport");
const words = readFileSync(join(api, "ImportWords.cs"), "utf8");

describe("import files", () => {
  it("the API reads every name that the page and the ready file use", () => {
    for (const [name, { label }] of Object.entries(importColumns)) expect(words).toContain(`("${name}", ["${name}", "${label}"`);
    for (const labels of [categoryLabels, governorateLabels, publishingRoleLabels, transactionIntentLabels])
      for (const [name, label] of Object.entries(labels)) expect(words).toContain(`.${name}, ["${label}"`);
    for (const word of ["دولار", "ليرة سورية", "يورو", "نعم", "لا"]) expect(words).toContain(`"${word}"`);
  });

  it("the ready file has one example with a cell for each column", () => {
    const text = new TextDecoder("utf-16le").decode(importTemplate());
    const rows = text.trimEnd().split("\r\n").map((row) => row.split("\t"));
    expect([...importTemplate().slice(0, 2)]).toEqual([0xff, 0xfe]);
    expect(rows.map((row) => row.length)).toEqual([12, 12]);
    expect(rows[1]!.every((cell) => cell !== "")).toBe(true);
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
