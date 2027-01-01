import type { MetadataRoute } from "next";
import { getPriceReport, listAgencies, listContractors, listOffPlanProjects, orNull, searchListings } from "@/lib/api";
import { contractorDirectoryHref } from "@/lib/contractorDirectory";
import { searchLandingHref } from "@/lib/seo";
import { siteUrl } from "@/lib/site";

export const revalidate = 3600;

/** Upper bound on listing URLs per sitemap; the public API caps offset pagination at 10,000. */
const maximumListings = 10000;

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  const base = siteUrl();
  const entries: MetadataRoute.Sitemap = [
    { url: `${base}/`, changeFrequency: "daily", priority: 1 },
    { url: `${base}/search`, changeFrequency: "hourly", priority: 0.8 },
    { url: `${base}/agencies`, changeFrequency: "daily", priority: 0.7 },
    { url: `${base}/contractors`, changeFrequency: "daily", priority: 0.7 },
    { url: `${base}/projects`, changeFrequency: "daily", priority: 0.7 },
    { url: `${base}/prices`, changeFrequency: "weekly", priority: 0.6 },
    { url: `${base}/tools`, changeFrequency: "monthly", priority: 0.5 },
    { url: `${base}/tools/mortgage`, changeFrequency: "monthly", priority: 0.5 },
    { url: `${base}/tools/estimator`, changeFrequency: "monthly", priority: 0.5 },
    { url: `${base}/compare`, changeFrequency: "monthly", priority: 0.4 },
    { url: `${base}/faq`, changeFrequency: "monthly", priority: 0.4 },
    { url: `${base}/safety`, changeFrequency: "monthly", priority: 0.4 },
    { url: `${base}/contact`, changeFrequency: "monthly", priority: 0.4 },
    { url: `${base}/terms`, changeFrequency: "yearly", priority: 0.3 },
    { url: `${base}/privacy`, changeFrequency: "yearly", priority: 0.3 },
  ];

  const searches = new Set<string>();
  const lists = new Set<string>();

  try {
    for (let page = 1; (page - 1) * 100 < maximumListings; page++) {
      const result = await searchListings(new URLSearchParams({ page: String(page), pageSize: "100" }));
      if (!result) break;
      for (const listing of result.items) {
        // The pages of its kind, offer and governorate, so that no page is named that lists nothing (ADR-0217).
        const { governorate } = listing.property.location;
        for (const transactionIntent of [undefined, listing.context.transactionIntent])
          for (const propertyCategory of [undefined, listing.property.category])
            for (const place of [undefined, governorate]) searches.add(searchLandingHref({ transactionIntent, propertyCategory, governorate: place }));
        entries.push({ url: `${base}/listings/${listing.listingId}`, changeFrequency: "weekly", priority: 0.7 });
      }
      if (!result.hasMore) break;
    }
  } catch {
    // A sitemap without listings is better than a failing one; the next revalidation retries.
  }

  try {
    for (let page = 1; page <= 500; page++) {
      const result = await listAgencies(page);
      if (!result) break;
      // Only verified agencies are indexed, and they come first.
      const verified = result.items.filter((agency) => agency.verified);
      for (const agency of verified)
        entries.push({ url: `${base}/agencies/${agency.agencyId}`, changeFrequency: "weekly", priority: 0.6 });
      if (!result.hasMore || verified.length < result.items.length) break;
    }
  } catch {
    // Best-effort; the next revalidation retries.
  }

  try {
    for (let page = 1; page <= 50; page++) {
      const result = await listOffPlanProjects(page);
      if (!result) break;
      for (const project of result.items) {
        lists.add(`/projects?governorate=${project.governorate}`);
        entries.push({ url: `${base}/projects/${project.id}`, changeFrequency: "weekly", priority: 0.6 });
      }
      if (!result.hasMore) break;
    }
  } catch {
    // Best-effort; the next revalidation retries.
  }

  try {
    for (let page = 1; page <= 50; page++) {
      const result = await listContractors(page);
      if (!result) break;
      for (const { id, specialty, governorate } of result.items) {
        for (const filters of [{ specialty }, { governorate }, { specialty, governorate }]) lists.add(contractorDirectoryHref({ page: 1, ...filters }));
        entries.push({ url: `${base}/contractors/${id}`, changeFrequency: "weekly", priority: 0.5 });
      }
      if (!result.hasMore) break;
    }
  } catch {
    // Best-effort; the next revalidation retries.
  }

  const prices = await orNull(getPriceReport());
  // A governorate can have enough listings for a price while none of its districts has, and then its page is empty.
  for (const area of new Set(prices?.entries.map((entry) => entry.area)))
    if ((await orNull(getPriceReport(area)))?.entries.length) lists.add(`/prices?governorate=${area}`);

  searches.delete("/search");
  for (const path of searches) entries.push({ url: `${base}${path}`, changeFrequency: "daily", priority: 0.6 });
  for (const path of lists) entries.push({ url: `${base}${path}`, changeFrequency: "daily", priority: 0.5 });

  // Next.js writes addresses into the XML as they are, and one bare "&" makes the whole file unreadable.
  return entries.map((entry) => ({ ...entry, url: entry.url.replaceAll("&", "&amp;") }));
}
