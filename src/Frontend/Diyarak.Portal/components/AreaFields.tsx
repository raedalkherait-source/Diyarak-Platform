import type { ReactNode } from "react";
import { dunumsText } from "@/lib/area";
import { areaUnitLabels, areaUnitNames } from "@/lib/labels";
import { useChoice } from "@/lib/useChoice";

/** The area and its unit: land is sold by the dunum (ADR-0228). */
export function AreaFields({ value, error }: { value: (name: string) => string; error: (name: string) => ReactNode }) {
  const { chosen: typed, field: areaField } = useChoice(value("livingArea"));
  const { chosen: unit, field: unitField } = useChoice(value("livingAreaUnit") || "SquareMeter");
  // Units the form does not offer come from the API only. They stay, so that saving does not turn hectares into square metres.
  const units = unit in areaUnitNames ? areaUnitNames : { ...areaUnitNames, [unit]: areaUnitLabels[unit] ?? unit };
  const converted = unit === "Dunum" ? dunumsText(typed) : "";

  return (
    <>
      <label className="field">
        المساحة
        <input name="livingArea" inputMode="decimal" maxLength={20} defaultValue={value("livingArea")} {...areaField} />
        {converted ? <span>{converted}</span> : null}
        {error("livingArea")}
      </label>
      <label className="field">
        وحدة المساحة
        <select name="livingAreaUnit" defaultValue={value("livingAreaUnit") || "SquareMeter"} {...unitField}>
          {Object.entries(units).map(([key, name]) => <option key={key} value={key}>{name}</option>)}
        </select>
        {error("livingAreaUnit")}
      </label>
    </>
  );
}
