import { getPriceReport, orNull } from "@/lib/api";
import { governorateLabels, label } from "@/lib/labels";
import type { ManagementProperty } from "@/lib/listingForm";
import type { ManagementListing } from "@/lib/managementApi";
import { reportedDistrict } from "@/lib/placeName";
import { comparedWithMedian, medianPerMeterText, pricePerMeterText } from "@/lib/pricePerMeter";

/**
 * Tells owners how their price compares with the listings nearby, also before they publish (ADR-0246). Without a price,
 * an area or enough listings to compare with there is nothing to say.
 */
export async function PriceNearby({ listing, property }: { listing: ManagementListing; property: ManagementProperty }) {
  const { governorate, district } = property.address;
  const price = listing.price;
  const perMeter = price ? pricePerMeterText(price, property.livingArea) : "";
  if (!price || !perMeter || !governorate || !listing.context) return null;

  const [all, byDistrict] = await Promise.all([
    orNull(getPriceReport()),
    district ? orNull(getPriceReport(governorate)) : null,
  ]);
  const governorateName = label(governorateLabels, governorate);
  // The district first: prices differ widely within a governorate (ADR-0235).
  const places = [
    { name: district ?? "", entries: byDistrict?.entries ?? [], place: reportedDistrict(byDistrict?.entries ?? [], district) },
    { name: governorateName, entries: all?.entries ?? [], place: governorate },
  ].map(({ name, entries, place }) => {
    const compared = { place, category: property.category, transactionIntent: listing.context!.transactionIntent };
    return {
      name,
      median: medianPerMeterText(entries, { ...compared, currency: price.currency }),
      comparison: comparedWithMedian(price, property.livingArea, entries, compared, name),
    };
  }).filter(({ comparison }) => comparison !== null);
  const nearest = places[0]?.comparison;
  if (!nearest) return null;

  return (
    <section className="panel">
      <h2>سعرك مقارنة بالإعلانات القريبة</h2>
      <p className={nearest.farOff ? "form-error" : undefined}>{nearest.text}</p>
      <dl className="facts-table">
        <div><dt>سعر المتر في إعلانك</dt><dd>{perMeter}</dd></div>
        {places.map(({ name, median }) => (
          <div key={name}><dt>الوسيط في {name}</dt><dd>{median}</dd></div>
        ))}
      </dl>
      <p className="notice">الوسيط من الإعلانات المنشورة للنوع والعرض والعملة نفسها، ولا يحسب حالة العقار.</p>
    </section>
  );
}
