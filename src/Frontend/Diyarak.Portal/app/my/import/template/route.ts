import { importTemplate } from "@/lib/importTemplate";

/** The import file to fill in (ADR-0136). It holds nothing private. */
export function GET(): Response {
  return new Response(importTemplate(), {
    headers: {
      "Content-Type": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
      "Content-Disposition": 'attachment; filename="diyarak-import.xlsx"',
    },
  });
}
