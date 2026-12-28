"use client";

import { useEffect, useState, type ReactNode } from "react";
import Link from "next/link";
import { availableFromText } from "@/lib/availability";
import { ConvertedPrice, ExchangeRateButton } from "@/components/ExchangeRate";
import { storedForComparison } from "@/components/CompareListings";
import { loadCompared, type Compared } from "@/lib/compare";
import { formatArea, formatFloor, formatPrice, negotiableText } from "@/lib/format";
import {
  categoryLabels, featureLabels, finishingLevelLabels, governorateLabels, label, legalTitleLabels, transactionIntentLabels,
} from "@/lib/labels";
import { pricePerMeterText } from "@/lib/pricePerMeter";
import type { ListingPrice, PublicListingArea } from "@/lib/types";

interface ListingDetail {
  listingId: string;
  headline: string;
  price: ListingPrice;
  context: { transactionIntent: string };
  property: {
    category: string;
    location: { city: string; governorate: string | null; district: string | null };
    livingArea: PublicListingArea | null;
    totalRooms: number | null;
    bedroomCount: number | null;
    bathroomCount: number | null;
    floorNumber: number | null;
    buildingFloorCount: number | null;
    legalTitleType: string | null;
    finishingLevel: string | null;
    features: string[];
    constructionYear: number | null;
    parkingSpaceCount: number | null;
  };
  availableFromDate: string | null;
  photos: Array<{ photoId: string; url: string }>;
}

const labels: Record<string, string> = {
  ...transactionIntentLabels, ...categoryLabels, ...legalTitleLabels, ...finishingLevelLabels, ...governorateLabels, ...featureLabels,
};

function l(value: string | null | undefined): string {
  if (!value) return "";
  return label(labels, value);
}

export default function ComparePage() {
  const [compared, setCompared] = useState<Compared<ListingDetail> | null>(null);

  const load = () => {
    setCompared(null);
    void loadCompared<ListingDetail>(storedForComparison()).then(setCompared);
  };
  useEffect(load, []);

  if (!compared) return <div className="container"><p>جارٍ التحميل...</p></div>;
  const { listings, gone, failed } = compared;
  const missing = (
    <>
      {failed > 0 ? (
        <div className="form-error compare-failed" role="alert">
          <p>{listings.length > 0 ? `إعلانات تعذر تحميلها: ${failed}.` : "تعذر تحميل إعلانات المقارنة. ما زالت محفوظة لديك."}</p>
          <button type="button" className="button secondary" onClick={load}>إعادة المحاولة</button>
        </div>
      ) : null}
      {gone.length > 0 ? <p className="notice">لم تعد متاحة: {gone.map((headline) => `«${headline}»`).join("، ")}</p> : null}
    </>
  );
  if (listings.length === 0) {
    return (
      <div className="container">
        <h1>مقارنة الإعلانات</h1>
        {missing}
        {failed + gone.length === 0 ? <p>لم تُضف أي إعلانات للمقارنة بعد.</p> : null}
        {failed === 0 ? <Link href="/search" className="button">تصفح الإعلانات</Link> : null}
      </div>
    );
  }

  const rows: Array<{ label: string; values: (listing: ListingDetail) => ReactNode }> = [
    { label: "السعر", values: (li) => <>{formatPrice(li.price)}<ConvertedPrice price={li.price} />{negotiableText(li.price) ? <p className="price-change">{negotiableText(li.price)}</p> : null}</> },
    { label: "نوع العرض", values: (li) => l(li.context.transactionIntent) },
    { label: "نوع العقار", values: (li) => l(li.property.category) },
    { label: "الموقع", values: (li) => [li.property.location.district, l(li.property.location.governorate)].filter(Boolean).join(", ") },
    { label: "المساحة", values: (li) => formatArea(li.property.livingArea) || "—" },
    { label: "سعر المتر", values: (li) => pricePerMeterText(li.price, li.property.livingArea) || "—" },
    { label: "غرف النوم", values: (li) => li.property.bedroomCount !== null ? String(li.property.bedroomCount) : "—" },
    { label: "الحمامات", values: (li) => li.property.bathroomCount !== null ? String(li.property.bathroomCount) : "—" },
    { label: "عدد الغرف", values: (li) => li.property.totalRooms !== null ? String(li.property.totalRooms) : "—" },
    { label: "الطابق", values: (li) => formatFloor(li.property.floorNumber, null) || "—" },
    { label: "الوضع القانوني", values: (li) => l(li.property.legalTitleType) || "—" },
    { label: "الإكساء", values: (li) => l(li.property.finishingLevel) || "—" },
    { label: "سنة البناء", values: (li) => li.property.constructionYear !== null ? String(li.property.constructionYear) : "—" },
    { label: "مواقف", values: (li) => li.property.parkingSpaceCount !== null ? String(li.property.parkingSpaceCount) : "—" },
    { label: "متاح من", values: (li) => availableFromText(li.availableFromDate, new Date()) || "—" },
    { label: "المزايا", values: (li) => li.property.features.length > 0 ? li.property.features.map((f) => l(f) || f).join("، ") : "—" },
  ];

  return (
    <div className="container section">
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <span>مقارنة الإعلانات</span>
      </nav>
      <h1>مقارنة الإعلانات</h1>
      {missing}
      <ExchangeRateButton />
      <div className="compare-table-wrapper">
        <table className="compare-table">
          <caption className="sr-only">مقارنة الإعلانات</caption>
          <thead>
            <tr>
              <th scope="col"></th>
              {listings.map((li) => (
                <th scope="col" key={li.listingId}>
                  <Link href={`/listings/${li.listingId}`}>{li.headline}</Link>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.label}>
                <th scope="row" className="compare-label">{row.label}</th>
                {listings.map((li) => (
                  <td key={li.listingId}>{row.values(li)}</td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
