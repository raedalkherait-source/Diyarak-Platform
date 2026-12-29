import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { PrintButton } from "@/components/PrintButton";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { isListingId } from "@/lib/contact";
import { formatArea, formatFloor, formatLocation, formatNumber, formatPrice, negotiableText } from "@/lib/format";
import { categoryLabels, commercialSubtypeLabels, label, transactionIntentLabels } from "@/lib/labels";
import type { ManagementProperty } from "@/lib/listingForm";
import { managementFetch, type ManagementListing } from "@/lib/managementApi";
import { qrPath } from "@/lib/qrCode";
import { siteUrl } from "@/lib/site";

export const metadata: Metadata = { title: "ورقة للتعليق", robots: { index: false } };

type Props = { params: Promise<{ id: string }> };

/** A sheet of paper for the door or the window, whose code opens the listing (ADR-0281). */
export default async function ListingSignPage({ params }: Props) {
  const { id } = await params;
  if (!isListingId(id)) notFound();

  const listing = await managementFetch<ManagementListing>(`/api/market/listings/${id}`);
  if (!listing.ok) {
    if (listing.status === 404) notFound();
    return <ServiceUnavailable />;
  }

  const { status, headline, context, price, subject, contact } = listing.value;
  const back = <Link href={`/my/listings/${id}`} className="notice">→ إدارة الإعلان</Link>;
  if (status !== "Published") {
    return (
      <div className="container section narrow">
        {back}
        <div className="empty">تُطبع الورقة لإعلان منشور فقط، لأن رمزها يفتح صفحته للزوار.</div>
      </div>
    );
  }

  const found = subject.subjectType === "market.property"
    ? await managementFetch<ManagementProperty>(`/api/market/properties/${subject.subjectId}`)
    : null;
  // The sheet does without the facts when they cannot be loaded now.
  const property = found?.ok ? found.value : null;
  const facts = property ? [
    label(commercialSubtypeLabels, property.commercialSubtype) || label(categoryLabels, property.category),
    formatArea(property.livingArea),
    property.totalRooms !== null ? `عدد الغرف: ${formatNumber(property.totalRooms)}` : "",
    formatFloor(property.floorNumber, property.buildingFloorCount),
  ].filter(Boolean) : [];
  const { path, size } = qrPath(`${siteUrl()}/listings/${id}`);

  const reachable = contact?.allowCalls || contact?.allowWhatsApp;

  return (
    <div className="container section narrow">
      <div className="sign-help">
        {back}
        <h1>ورقة للتعليق</h1>
        <p>اطبعها وعلّقها على باب العقار أو نافذة المكتب. من يوجّه كاميرا هاتفه إلى الرمز يفتح إعلانك{reachable ? " بصوره ورقم التواصل" : " بصوره وتفاصيله"}. رقمك غير مكتوب على الورقة.</p>
        <p className="notice">يعمل الرمز ما دام إعلانك منشوراً. إن غيّرت السعر فاطبع الورقة من جديد، أو اطبعها بلا سعر.</p>
        <PrintButton />
      </div>
      {/* Without a script: the box says whether the price after it is there. */}
      <input type="checkbox" id="sign-price" className="sign-price-choice" defaultChecked autoComplete="off" />
      <label htmlFor="sign-price" className="sign-price-label">السعر على الورقة</label>
      <section className="sign" aria-label="الورقة">
        <p className="sign-intent">{label(transactionIntentLabels, context?.transactionIntent)}</p>
        <h2>{headline}</h2>
        {facts.length > 0 ? <p className="sign-facts">{facts.join(" · ")}</p> : null}
        {property ? <p className="sign-facts">{formatLocation(property.address)}</p> : null}
        {price ? <p className="sign-price">{[formatPrice(price), negotiableText(price)].filter(Boolean).join(" · ")}</p> : null}
        <svg className="sign-code" viewBox={`0 0 ${size} ${size}`} role="img" aria-label="رمز يفتح الإعلان" shapeRendering="crispEdges">
          <rect width={size} height={size} fill="#fff" />
          <path d={path} fill="#000" />
        </svg>
        <p className="sign-how">وجّه كاميرا هاتفك إلى الرمز لترى الصور والتفاصيل{reachable ? " ورقم التواصل" : ""}</p>
        <p className="sign-site">ديارك <bdi dir="ltr">{new URL(siteUrl()).host}</bdi></p>
      </section>
    </div>
  );
}
