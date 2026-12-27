"use client";

import { useEffect, useRef, useState } from "react";
import { Options } from "@/components/Options";
import { categoryLabels, commercialSubtypeLabels } from "@/lib/labels";

/** The kind of property to search for, and for commercial ones also which: a shop is no warehouse (ADR-0223). */
export function CategoryFilter({ category, subtype }: { category: string; subtype: string }) {
  const [chosen, setChosen] = useState(category);
  const select = useRef<HTMLSelectElement>(null);

  // Something may have been chosen before this page could react to it.
  useEffect(() => {
    if (select.current) setChosen(select.current.value);
  }, []);

  return (
    <>
      <label className="field">
        نوع العقار
        <select ref={select} name="propertyCategory" defaultValue={category} onChange={(event) => setChosen(event.target.value)}>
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
