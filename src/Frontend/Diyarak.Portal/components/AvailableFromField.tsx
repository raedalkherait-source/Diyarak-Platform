/** The day a property becomes free, in the forms for a new and for a saved listing (ADR-0222). */
export function AvailableFromField({ value, error }: { value: string; error: React.ReactNode }) {
  return (
    <label className="field">
      متاح من تاريخ (اختياري)
      <input type="date" name="availableFromDate" defaultValue={value} />
      <span className="notice">مفيد إذا كان العقار مسكوناً أو قيد البناء.</span>
      {error}
    </label>
  );
}
