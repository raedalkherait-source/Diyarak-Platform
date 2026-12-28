"use client";

import { useState, type ReactNode } from "react";
import { AreaFields } from "@/components/AreaFields";
import { LocationPicker } from "@/components/LocationPicker";
import { formatFloor } from "@/lib/format";
import { highestFloor, lowestFloor } from "@/lib/listingForm";
import type { MapConfig } from "@/lib/map";
import { hasFeature, hasField } from "@/lib/propertyKinds";
import { typedNumber } from "@/lib/typedNumber";
import { Options } from "@/components/Options";
import {
  categoryLabels,
  commercialSubtypeLabels,
  featureLabels,
  finishingLevelLabels,
  governorateLabels,
  label,
  legalTitleLabels,
} from "@/lib/labels";

/** Chosen and not typed: the digits of an iPhone's keyboard come without a minus for the basement (ADR-0174). */
const floors = Array.from({ length: highestFloor - lowestFloor + 1 }, (_, index) => lowestFloor + index);

interface Props {
  value: (name: string) => string;
  error: (name: string) => ReactNode;
  selectedFeatures: string[];
  category: string;
  /** When provided the category is selectable (new listing); otherwise it is shown read-only. */
  onCategoryChange?: (category: string) => void;
  mapConfig: MapConfig;
}

/** Location and property fieldsets shared by the new-listing and property-edit forms. */
export function PropertyFields({ value, error, selectedFeatures, category, onCategoryChange, mapConfig }: Props) {
  const [governorate, setGovernorate] = useState(value("governorate"));
  // Hidden and not removed: whoever chose the wrong kind finds what they typed. What is stored for a property stays visible.
  const isNew = onCategoryChange !== undefined;
  const asks = (name: string) => hasField(category, name) || (!isNew && value(name) !== "");
  const latitude = value("latitude");
  const longitude = value("longitude");
  const initialPin = latitude && longitude ? { latitude: Number(latitude), longitude: Number(longitude) } : null;

  return (
    <>
      <fieldset className="panel">
        <legend>الموقع</legend>
        <div className="form-grid">
          <label className="field">
            المحافظة *
            <select name="governorate" defaultValue={value("governorate")} onChange={(event) => setGovernorate(event.target.value)} required>
              <Options labels={governorateLabels} placeholder="اختر" />
            </select>
            {error("governorate")}
          </label>
          <label className="field">
            المدينة *
            <input name="city" defaultValue={value("city")} maxLength={100} required />
            {error("city")}
          </label>
          <label className="field">
            الحي / المنطقة
            <input name="district" defaultValue={value("district")} maxLength={100} />
            {error("district")}
          </label>
          <LocationPicker config={mapConfig} governorate={governorate} initial={initialPin} error={error("location")} />
        </div>
      </fieldset>

      <fieldset className="panel">
        <legend>العقار</legend>
        <div className="form-grid">
          {onCategoryChange ? (
            <label className="field">
              نوع العقار *
              <select name="category" value={category} onChange={(event) => onCategoryChange(event.target.value)} required>
                <Options labels={categoryLabels} placeholder="اختر" />
              </select>
              {error("category")}
            </label>
          ) : (
            <div className="field">
              نوع العقار
              <strong>{label(categoryLabels, category)}</strong>
            </div>
          )}
          {category === "CommercialProperty" ? (
            <label className="field">
              النوع التجاري
              <select name="commercialSubtype" defaultValue={value("commercialSubtype")}>
                <Options labels={commercialSubtypeLabels} placeholder="اختر" />
              </select>
              {error("commercialSubtype")}
            </label>
          ) : null}
          <AreaFields value={value} error={error} />
          <label className="field" hidden={!asks("totalRooms")}>
            عدد الغرف
            <input name="totalRooms" inputMode="numeric" defaultValue={value("totalRooms")} />
            {error("totalRooms")}
          </label>
          <label className="field" hidden={!asks("bedroomCount")}>
            غرف النوم
            <input name="bedroomCount" inputMode="numeric" defaultValue={value("bedroomCount")} />
            {error("bedroomCount")}
          </label>
          <label className="field" hidden={!asks("bathroomCount")}>
            الحمامات
            <input name="bathroomCount" inputMode="numeric" defaultValue={value("bathroomCount")} />
            {error("bathroomCount")}
          </label>
          <label className="field" hidden={!asks("floorNumber")}>
            الطابق
            <select name="floorNumber" defaultValue={typedNumber(value("floorNumber")) ?? ""}>
              <option value="">غير محدد</option>
              {floors.map((floor) => <option key={floor} value={floor}>{formatFloor(floor, null)}</option>)}
            </select>
            {error("floorNumber")}
          </label>
          <label className="field" hidden={!asks("buildingFloorCount")}>
            عدد طوابق البناء
            <input name="buildingFloorCount" inputMode="numeric" defaultValue={value("buildingFloorCount")} />
            {error("buildingFloorCount")}
          </label>
          <label className="field" hidden={!asks("constructionYear")}>
            سنة البناء
            <input name="constructionYear" inputMode="numeric" maxLength={10} placeholder="مثال: 2015" defaultValue={value("constructionYear")} />
            {error("constructionYear")}
          </label>
          <label className="field" hidden={!asks("parkingSpaceCount")}>
            عدد مواقف السيارات
            <input name="parkingSpaceCount" inputMode="numeric" maxLength={10} defaultValue={value("parkingSpaceCount")} />
            {error("parkingSpaceCount")}
          </label>
          <label className="field">
            الوضع القانوني
            <select name="legalTitleType" defaultValue={value("legalTitleType")}>
              <Options labels={legalTitleLabels} placeholder="غير محدد" />
            </select>
            {error("legalTitleType")}
          </label>
          <label className="field" hidden={!asks("finishingLevel")}>
            الإكساء
            <select name="finishingLevel" defaultValue={value("finishingLevel")}>
              <Options labels={finishingLevelLabels} placeholder="غير محدد" />
            </select>
            {error("finishingLevel")}
          </label>
        </div>
        <div className="checkbox-grid" role="group" aria-label="المزايا">
          {Object.entries(featureLabels).map(([feature, text]) => (
            <label key={feature} className="checkbox" hidden={!hasFeature(category, feature) && (isNew || !selectedFeatures.includes(feature))}>
              <input type="checkbox" name="features" value={feature} defaultChecked={selectedFeatures.includes(feature)} />
              {text}
            </label>
          ))}
        </div>
        {error("features")}
      </fieldset>
    </>
  );
}
