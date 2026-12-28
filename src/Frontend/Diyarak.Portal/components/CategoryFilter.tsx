"use client";

import { Options } from "@/components/Options";
import { categoryLabels, commercialSubtypeLabels } from "@/lib/labels";
import { useChoice } from "@/lib/useChoice";

/** The kind of property to search for, and for commercial ones also which: a shop is no warehouse (ADR-0223). */
export function CategoryFilter({ category, subtype }: { category: string; subtype: string }) {
  const { chosen, field } = useChoice(category);

  return (
    <>
      <label className="field">
        نوع العقار
        <select name="propertyCategory" defaultValue={category} {...field}>
          <Options labels={categoryLabels} placeholder="الكل" />
        </select>
      </label>
      {chosen === "CommercialProperty" ? (
        <label className="field">
          النوع التجاري
          <select name="commercialSubtype" defaultValue={subtype}>
            <Options labels={commercialSubtypeLabels} placeholder="الكل" />
          </select>
        </label>
      ) : null}
    </>
  );
}
