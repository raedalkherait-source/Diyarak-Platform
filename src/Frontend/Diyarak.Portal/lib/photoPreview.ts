/** Preview widths the photo grids ask for: 320 for one density, 640 for two and more (ADR-0103). */
export const previewWidths = [320, 640] as const;

export type PreviewWidth = (typeof previewWidths)[number];

/**
 * Grid tiles: one column up to about 400 px wide screens (at most 316 px wide), two or more of
 * 160 to 200 px from there.
 */
export const photoGridSizes = "(max-width: 400px) 82vw, 200px";

/** The preview width a request asks for: null for the original, "invalid" for any other value. */
export function previewWidth(searchParams: URLSearchParams): PreviewWidth | null | "invalid" {
  const value = searchParams.get("w");
  if (value === null) return null;
  return previewWidths.find((width) => String(width) === value) ?? "invalid";
}

/** `src` and `srcSet` of a photo grid image, for a private photo route. */
export function previewSources(path: string): { src: string; srcSet: string } {
  return {
    src: `${path}?w=${previewWidths[0]}`,
    srcSet: previewWidths.map((width) => `${path}?w=${width} ${width}w`).join(", "),
  };
}
