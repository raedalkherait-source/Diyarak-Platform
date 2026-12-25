/** Preview widths the photo grids ask for: 320 for one density, 640 for two and more (ADR-0103). */
export const previewWidths = [320, 640] as const;

/**
 * Grid tiles: one column up to about 400 px wide screens (at most 316 px wide), two or more of
 * 160 to 200 px from there.
 */
export const photoGridSizes = "(max-width: 400px) 82vw, 200px";

/**
 * Widths of public listing photos (ADR-0112). next.config.mjs repeats them for next/image, and a
 * test keeps the two lists equal.
 */
export const publicPhotoWidths = [96, 160, 256, 360, 480, 640, 828, 1080, 1280, 1600] as const;

/**
 * One quality for each width, so that a photo has the same address on a card, in the gallery and on
 * the full screen, and a phone downloads it once: 60 for thumbnails, 70 up to what phones ask for.
 */
export function publicPhotoQuality(width: number): number {
  if (width <= 256) return 60;
  return width <= 1280 ? 70 : 75;
}

/** One of {@link publicPhotoWidths}, for the previews of shared links. As a JPEG about 100 KB. */
export const linkPreviewPhotoWidth = 1080;

/**
 * How wide public photos are shown, for the `sizes` of next/image. On phones a card, the gallery and
 * the full screen say the same, so they use one copy, which the phone downloads once. The 34 px are
 * the page's margins and a card's borders.
 */
const phonePhotoWidth = "calc(100vw - 34px)";
export const cardPhotoSizes = `(max-width: 640px) ${phonePhotoWidth}, (max-width: 1100px) 50vw, 300px`;
export const galleryPhotoSizes = `(max-width: 900px) ${phonePhotoWidth}, 800px`;
export const fullScreenPhotoSizes = `(max-width: 900px) ${phonePhotoWidth}, 100vw`;
/** Related listings are two in a row from 400 px wide screens (.related-grid). */
export const relatedPhotoSizes = `(max-width: 400px) ${phonePhotoWidth}, (max-width: 640px) 43vw, 300px`;

/** The width a request asks for with `?w=`: null for the original, "invalid" for one not offered. */
export function requestedWidth<Width extends number>(searchParams: URLSearchParams, widths: readonly Width[]): Width | null | "invalid" {
  const value = searchParams.get("w");
  if (value === null) return null;
  return widths.find((width) => String(width) === value) ?? "invalid";
}

/** `src` and `srcSet` of a photo grid image, for a private photo route. */
export function previewSources(path: string): { src: string; srcSet: string } {
  return {
    src: `${path}?w=${previewWidths[0]}`,
    srcSet: previewWidths.map((width) => `${path}?w=${width} ${width}w`).join(", "),
  };
}
