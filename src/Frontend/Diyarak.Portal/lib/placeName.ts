const alike: Record<string, string> = {
  أ: "ا", إ: "ا", آ: "ا", ٱ: "ا", ة: "ه", ى: "ي", ئ: "ي", ی: "ي", ؤ: "و", ک: "ك", ء: "", ـ: "",
};

/** The value of an Arabic or Persian digit; every other character stays. */
function digit(letter: string): string {
  const code = letter.charCodeAt(0);
  if (code >= 0x660 && code <= 0x669) return String(code - 0x660);
  if (code >= 0x6f0 && code <= 0x6f9) return String(code - 0x6f0);
  return letter;
}

const bare = (word: string): string => (word.length >= 4 && word.startsWith("ال") ? word.slice(2) : word);

/** Equal for all spellings of a district, by the rules of PlaceName.Key in the API (ADR-0126). */
export function placeKey(name: string | null): string {
  const words = Array.from((name ?? "").normalize("NFKC"), (letter) => alike[letter] ?? digit(letter))
    .join("")
    .replace(/[\p{Mn}\p{Cf}]/gu, "")
    .replace(/[^\p{L}\p{Nd}]/gu, " ")
    .toLowerCase()
    .split(" ")
    .filter(Boolean);
  const specific = words.filter((word) => !["حي", "منطقه"].includes(bare(word)));
  return (specific.length > 0 ? specific : words).map((word, i) => (i === 0 ? bare(word) : word)).join("");
}

/** The spelling that the price report uses for this district; empty when the report does not have it. */
export function reportedDistrict(entries: readonly { area: string }[], district: string | null): string {
  const key = placeKey(district);
  return (key && entries.find((entry) => placeKey(entry.area) === key)?.area) || "";
}
