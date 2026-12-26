import { importColumns } from "./importFile";
import { categoryLabels, governorateLabels, publishingRoleLabels, transactionIntentLabels } from "./labels";
import { storedZip } from "./storedZip";

/** The rows to fill in: 200 listings, and the example that is deleted first. */
const lastRow = 202;
const yesOrNo = ["نعم", "لا"];

/** Positions in the cellXfs of the styles below. */
const styles = { text: 1, number: 2, required: 3, optional: 4 };

interface TemplateColumn {
  example: string | number;
  width: number;
  /** The words to choose from. */
  choices?: string[];
  /** The fewest and the most characters. */
  length?: [number, number];
}

const columns: Record<string, TemplateColumn> = {
  category: { example: "شقة", width: 16, choices: Object.values(categoryLabels) },
  transactionIntent: { example: "للبيع", width: 14, choices: Object.values(transactionIntentLabels) },
  publishingRole: { example: "مكتب عقاري", width: 14, choices: Object.values(publishingRoleLabels) },
  headline: { example: "مثال: شقة ثلاث غرف مع شرفة", width: 42, length: [5, 120] },
  governorate: { example: "دمشق", width: 14, choices: Object.values(governorateLabels) },
  city: { example: "دمشق", width: 16, length: [1, 100] },
  district: { example: "المزة", width: 16, length: [1, 100] },
  price: { example: 50000, width: 14 },
  currency: { example: "دولار", width: 12, choices: ["دولار", "ليرة سورية", "يورو"] },
  isOnRequest: { example: "لا", width: 17, choices: yesOrNo },
  allowCalls: { example: "نعم", width: 10, choices: yesOrNo },
  allowWhatsApp: { example: "نعم", width: 10, choices: yesOrNo },
};

const declaration = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n';
const main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
const relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
const packageUri = "http://schemas.openxmlformats.org/package/2006";
const sheetType = "application/vnd.openxmlformats-officedocument.spreadsheetml";

function escapeXml(text: string): string {
  return text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
}

/** Twelve columns, so one letter is enough. */
function letter(column: number): string {
  return String.fromCharCode(65 + column);
}

function cell(column: number, row: number, value: string | number, style?: number): string {
  const position = `r="${letter(column)}${row}"${style ? ` s="${style}"` : ""}`;
  return typeof value === "number"
    ? `<c ${position}><v>${value}</v></c>`
    : `<c ${position} t="inlineStr"><is><t>${escapeXml(value)}</t></is></c>`;
}

const entries = Object.entries(importColumns).map(([name, column]) => ({ ...column, ...columns[name]! }));

/** Shows what is accepted beside the chosen cell, and stops anything else. */
function validation({ label, hint, required, choices, length }: (typeof entries)[number], column: number): string {
  const [type, formulas] = choices
    ? ['type="list" ', `<formula1>Lists!$${letter(column)}$1:$${letter(column)}$${choices.length}</formula1>`]
    : length
      ? ['type="textLength" ', `<formula1>${length[0]}</formula1><formula2>${length[1]}</formula2>`]
      : ["", ""];
  const prompt = `${required ? "مطلوب. " : ""}${choices ? "اختر من القائمة." : `${hint}.`}`;
  return `<dataValidation ${type}allowBlank="1" showInputMessage="1" showErrorMessage="1" errorTitle="${escapeXml(label)}" error="${escapeXml(`المقبول: ${hint}.`)}" promptTitle="${escapeXml(label)}" prompt="${escapeXml(prompt)}" sqref="${letter(column)}2:${letter(column)}${lastRow}">${formulas}</dataValidation>`;
}

function listingsSheet(): string {
  const widths = entries.map(({ width, example }, i) => `<col min="${i + 1}" max="${i + 1}" width="${width}" style="${typeof example === "number" ? styles.number : styles.text}" customWidth="1"/>`);
  const names = entries.map(({ label, required }, i) => cell(i, 1, label, required ? styles.required : styles.optional));
  const example = entries.map(({ example }, i) => cell(i, 2, example, typeof example === "number" ? styles.number : styles.text));
  return `${declaration}<worksheet xmlns="${main}"><sheetViews><sheetView rightToLeft="1" tabSelected="1" workbookViewId="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/><selection pane="bottomLeft" activeCell="A2" sqref="A2"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight="15"/><cols>${widths.join("")}</cols><sheetData><row r="1">${names.join("")}</row><row r="2">${example.join("")}</row></sheetData><dataValidations count="${entries.length}">${entries.map(validation).join("")}</dataValidations></worksheet>`;
}

/** The words to choose from, each list under the column that it belongs to. */
function listsSheet(): string {
  const longest = Math.max(...entries.map(({ choices }) => choices?.length ?? 0));
  const rows = Array.from({ length: longest }, (_, row) =>
    `<row r="${row + 1}">${entries.map(({ choices }, column) => (choices?.[row] ? cell(column, row + 1, choices[row]) : "")).join("")}</row>`);
  return `${declaration}<worksheet xmlns="${main}"><sheetData>${rows.join("")}</sheetData></worksheet>`;
}

const stylesPart = `${declaration}<styleSheet xmlns="${main}"><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="4"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FFCFE8E1"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFEDEDE8"/></patternFill></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="5"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="49" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="3" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1"/><xf numFmtId="0" fontId="1" fillId="3" borderId="0" xfId="0" applyFont="1" applyFill="1"/></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>`;

/**
 * An Excel workbook to fill in, with one example, and with lists to choose from where only certain
 * words are accepted (ADR-0136). The lists are on a hidden sheet, because Excel limits those that
 * are written into a cell's rule to 255 characters.
 */
export function importTemplate(): Uint8Array<ArrayBuffer> {
  return storedZip({
    "[Content_Types].xml": `${declaration}<Types xmlns="${packageUri}/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="${sheetType}.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="${sheetType}.worksheet+xml"/><Override PartName="/xl/worksheets/sheet2.xml" ContentType="${sheetType}.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="${sheetType}.styles+xml"/></Types>`,
    "_rels/.rels": `${declaration}<Relationships xmlns="${packageUri}/relationships"><Relationship Id="rId1" Type="${relationships}/officeDocument" Target="xl/workbook.xml"/></Relationships>`,
    "xl/workbook.xml": `${declaration}<workbook xmlns="${main}" xmlns:r="${relationships}"><bookViews><workbookView/></bookViews><sheets><sheet name="الإعلانات" sheetId="1" r:id="rId1"/><sheet name="Lists" sheetId="2" state="hidden" r:id="rId2"/></sheets></workbook>`,
    "xl/_rels/workbook.xml.rels": `${declaration}<Relationships xmlns="${packageUri}/relationships"><Relationship Id="rId1" Type="${relationships}/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="${relationships}/worksheet" Target="worksheets/sheet2.xml"/><Relationship Id="rId3" Type="${relationships}/styles" Target="styles.xml"/></Relationships>`,
    "xl/worksheets/sheet1.xml": listingsSheet(),
    "xl/worksheets/sheet2.xml": listsSheet(),
    "xl/styles.xml": stylesPart,
  });
}
