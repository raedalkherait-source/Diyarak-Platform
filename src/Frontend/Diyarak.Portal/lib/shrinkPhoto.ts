/**
 * Makes a photo smaller in the browser before it is uploaded (ADR-0125). Phones save photos of
 * several megabytes, and no page shows one wider than 1600 pixels.
 */

/** The longer side of an uploaded photo. The shorter one of a 4:3 photo is then 1536 pixels. */
export const longestSide = 2048;

/** A file up to this size goes as it is when its sides fit, too: another JPEG round would only cost quality. */
export const smallEnoughBytes = 600 * 1024;

const jpegQuality = 0.85;

export function fittedSize(width: number, height: number): { width: number; height: number } {
  const scale = Math.min(1, longestSide / Math.max(width, height));
  return { width: Math.max(1, Math.round(width * scale)), height: Math.max(1, Math.round(height * scale)) };
}

/**
 * The photo to upload: a smaller JPEG, or the file itself when the browser cannot read or shrink it.
 * The server checks whatever arrives, so nothing is refused here.
 */
export async function shrinkPhoto(file: File): Promise<File> {
  try {
    return (await smallerCopy(file)) ?? file;
  } catch {
    // Not a photo, too large for this phone's memory, or an old browser.
    return file;
  }
}

async function smallerCopy(file: File): Promise<File | null> {
  // Turned upright here, because the copy has no EXIF to say how to turn it.
  const photo = await createImageBitmap(file, { imageOrientation: "from-image" });
  try {
    const { width, height } = fittedSize(photo.width, photo.height);
    if (file.size <= smallEnoughBytes && width === photo.width) return null;
    if (!canvasIsExact()) return null;

    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext("2d");
    if (!context) return null;
    // JPEG has no transparency, which would turn black.
    context.fillStyle = "#fff";
    context.fillRect(0, 0, width, height);
    context.imageSmoothingQuality = "high";
    context.drawImage(photo, 0, 0, width, height);

    const copy = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, "image/jpeg", jpegQuality));
    // Phones have little memory for canvases, and free it late.
    canvas.width = canvas.height = 0;
    if (!copy || copy.type !== "image/jpeg" || copy.size >= file.size) return null;
    return new File([copy], file.name, { type: copy.type });
  } finally {
    photo.close();
  }
}

/**
 * Some browsers answer with noise when a page reads a canvas, so that it cannot recognize the
 * device. Such a copy would be a photo of noise.
 */
function canvasIsExact(): boolean {
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = 8;
  const context = canvas.getContext("2d");
  if (!context) return false;
  const color = [200, 100, 50];
  context.fillStyle = `rgb(${color.join(",")})`;
  context.fillRect(0, 0, 8, 8);
  return context.getImageData(0, 0, 8, 8).data.every((value, i) => i % 4 === 3 || Math.abs(value - color[i % 4]!) <= 4);
}
