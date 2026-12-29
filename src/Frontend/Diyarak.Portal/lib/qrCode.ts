import "server-only";
import qrcode from "qrcode-generator";

/** The white border that a camera needs around the code, in squares of it. */
const border = 4;

/** The code as one path in a square, so that it is sharp at any size of paper (ADR-0281). */
export function qrPath(text: string): { path: string; size: number } {
  // Medium: a code that is a bit dirty or creased can still be read.
  const code = qrcode(0, "M");
  code.addData(text);
  code.make();
  const count = code.getModuleCount();
  let path = "";
  for (let row = 0; row < count; row++) {
    for (let column = 0; column < count; column++) {
      if (!code.isDark(row, column)) continue;
      const from = column;
      while (column + 1 < count && code.isDark(row, column + 1)) column++;
      path += `M${from + border} ${row + border}h${column - from + 1}v1h-${column - from + 1}z`;
    }
  }
  return { path, size: count + 2 * border };
}
