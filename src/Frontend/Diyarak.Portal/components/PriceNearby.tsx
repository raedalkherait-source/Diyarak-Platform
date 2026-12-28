import { comparedNearby, loadPriceReports, type PricedListing } from "@/lib/nearbyPrices";
import { pricePerMeterText } from "@/lib/pricePerMeter";

/**
 * Tells owners, also before they publish (ADR-0246), and moderators (ADR-0247) how a price compares with the listings
 * nearby. Without a price, an area or enough listings to compare with there is nothing to say.
 */
export async function PriceNearby({ forModerator = false, ...listing }: PricedListing & { forModerator?: boolean }) {
  const places = comparedNearby(listing, await loadPriceReports([listing]), forModerator);
  const nearest = places[0]?.comparison;
  const perMeter = listing.price ? pricePerMeterText(listing.price, listing.property.livingArea) : "";
  if (!nearest || !perMeter) return null;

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
