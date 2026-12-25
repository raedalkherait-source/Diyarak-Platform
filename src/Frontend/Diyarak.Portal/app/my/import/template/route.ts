import { importTemplate } from "@/lib/importFile";

/** The import file to fill in (ADR-0128). It holds nothing private. */
export function GET(): Response {
  return new Response(importTemplate(), {
    headers: {
      "Content-Type": "text/csv; charset=utf-16le",
      "Content-Disposition": 'attachment; filename="diyarak-import.csv"',
    },
  });
}
