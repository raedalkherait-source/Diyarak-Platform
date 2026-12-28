import { getPriceReport, orNull } from "@/lib/api";
import { governorateLabels, label } from "@/lib/labels";
import type { ManagementProperty } from "@/lib/listingForm";
import type { ListingPrice } from "@/lib/types";
import { reportedDistrict } from "@/lib/placeName";
import { comparedWithMedian, medianPerMeterText, pricePerMeterText } from "@/lib/pricePerMeter";

interface Props {
  price: ListingPrice | null;
  transactionIntent: string | null | undefined;
  property: ManagementProperty;
  forModerator?: boolean;
}

/**
 * Tells owners, also before they publish (ADR-0246), and moderators (ADR-0247) how a price compares with the listings
 * nearby. Without a price, an area or enough listings to compare with there is nothing to say.
 */
export async function PriceNearby({ price, transactionIntent, property, forModerator = false }: Props) {
  const { governorate, district } = property.address;
  const perMeter = price ? pricePerMeterText(price, property.livingArea) : "";
  if (!price || !perMeter || !governorate || !transactionIntent) return null;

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
    const compared = { place, category: property.category, transactionIntent };
    return {
      name,
      median: medianPerMeterText(entries, { ...compared, currency: price.currency }),
      comparison: comparedWithMedian(price, property.livingArea, entries, compared, name, forModerator),
    };
  }).filter(({ comparison }) => comparison !== null);
  const nearest = places[0]?.comparison;
  if (!nearest) return null;

  return (
    <section className="panel">
      <h2>{forModerator ? "السعر مقارنة بالإعلانات القريبة" : "سعرك مقارنة بالإعلانات القريبة"}</h2>
      <p className={nearest.farOff ? "form-error" : undefined}>{nearest.text}</p>
      <dl className="facts-table">
        <div><dt>{forModerator ? "سعر المتر في الإعلان" : "سعر المتر في إعلانك"}</dt><dd>{perMeter}</dd></div>
        {places.map(({ name, median }) => (
          <div key={name}><dt>الوسيط في {name}</dt><dd>{median}</dd></div>
        ))}
      </dl>
      <p className="notice">الوسيط من الإعلانات المنشورة للنوع والعرض والعملة نفسها، ولا يحسب حالة العقار.</p>
    </section>
  );
}
