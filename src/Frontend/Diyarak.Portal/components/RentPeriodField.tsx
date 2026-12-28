import { Options } from "@/components/Options";
import { rentPeriodLabels } from "@/lib/labels";

/** What a rent is paid for, in the forms for a new and for a saved listing. Nothing is preset: a wrong guess would mislead (ADR-0224). */
export function RentPeriodField({ value, error }: { value: string; error: React.ReactNode }) {
  return (
    <label className="field">
      الإيجار عن كل *
      <select name="rentPeriod" defaultValue={value} required>
        <Options labels={rentPeriodLabels} placeholder="اختر" />
      </select>
      {error}
    </label>
  );
}
