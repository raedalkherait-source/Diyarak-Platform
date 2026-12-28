const dayFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "long", timeZone: "Asia/Damascus" });

const day = (time: string | undefined): string => {
  const date = new Date(time ?? "");
  return Number.isNaN(date.getTime()) ? "" : dayFormat.format(date);
};

/** When a listing was published and last updated, as days in Damascus; empty when nobody knows (ADR-0225). */
export function listingAge({ publishedAt, updatedAt }: { publishedAt?: string; updatedAt?: string }): string {
  const published = day(publishedAt);
  const updated = day(updatedAt);
  return [published && `نُشر في ${published}`, updated && updated !== published && `آخر تحديث في ${updated}`].filter(Boolean).join(" · ");
}
