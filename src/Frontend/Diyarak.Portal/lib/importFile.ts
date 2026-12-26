import { categoryLabels, governorateLabels, publishingRoleLabels, transactionIntentLabels } from "./labels";

/** A mistake in an import file, as the API reports it (ADR-0128). */
export interface ImportProblem {
  /** The row's number in the spreadsheet. */
  row: number;
  column: string;
  value: string | null;
}

/** The columns of an import file, by their names in the API, with the names shown to people. */
export const importColumns: Record<string, { label: string; required?: boolean; hint: string }> = {
  category: { label: "نوع العقار", required: true, hint: Object.values(categoryLabels).join("، ") },
  transactionIntent: { label: "نوع العرض", required: true, hint: Object.values(transactionIntentLabels).join("، ") },
  publishingRole: { label: "صفة المعلن", required: true, hint: Object.values(publishingRoleLabels).join("، ") },
  headline: { label: "عنوان الإعلان", required: true, hint: "بين 5 و 120 حرفاً" },
  governorate: { label: "المحافظة", hint: Object.values(governorateLabels).join("، ") },
  city: { label: "المدينة", required: true, hint: "حتى 100 حرف" },
  district: { label: "الحي", hint: "حتى 100 حرف" },
  price: { label: "السعر", hint: "رقم، مثل 50,000" },
  currency: { label: "العملة", hint: "دولار، ليرة سورية، يورو" },
  isOnRequest: { label: "السعر عند الطلب", hint: "نعم أو لا. إن كتبت نعم، فاترك السعر والعملة فارغين" },
  allowCalls: { label: "اتصال", hint: "نعم أو لا" },
  allowWhatsApp: { label: "واتساب", hint: "نعم أو لا" },
};

/** What is wrong and where, for the owner to correct in the spreadsheet. */
export function importProblemText({ row, column, value }: ImportProblem): string {
  if (column === "columns") return `الصف ${row}: فيه خانات أكثر من الأعمدة. ضع النص الذي يحوي فاصلة بين علامتي اقتباس.`;
  const known = importColumns[column];
  const label = known?.label ?? column;
  const hint = known ? ` المقبول: ${known.hint}.` : "";
  const shown = value && value.length > 40 ? `${value.slice(0, 40)}…` : value;
  return shown ? `الصف ${row}: «${shown}» غير مقبول في عمود «${label}».${hint}` : `الصف ${row}: عمود «${label}» فارغ أو غير صالح.${hint}`;
}

/** Which rows were left out because the agency already has these listings (ADR-0132). */
export function importRepeatedText(rows: number[]): string {
  const shown = rows.slice(0, 10).join("، ");
  return `إعلانات موجودة لديك أصلاً ولم نكررها: ${rows.length} (${rows.length === 1 ? "الصف" : "الصفوف"} ${shown}${rows.length > 10 ? "، وغيرها" : ""}).`;
}
