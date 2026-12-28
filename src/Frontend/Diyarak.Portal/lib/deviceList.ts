/**
 * Lists that only the visitor's browser keeps, such as the last searches (ADR-0245). Where a browser allows no storage,
 * and where something else is stored, they are empty.
 */
export function readDeviceList<T>(key: string): T[] {
  try {
    const stored: unknown = JSON.parse(localStorage.getItem(key) ?? "[]");
    return Array.isArray(stored) ? stored : [];
  } catch {
    return [];
  }
}

/** Puts an entry first, in place of the one like it, and forgets the oldest. */
export function addToDeviceList<T>(key: string, entry: T, isSame: (other: T) => boolean, maximum: number): void {
  try {
    const others = readDeviceList<T>(key).filter((other) => !isSame(other));
    localStorage.setItem(key, JSON.stringify([entry, ...others].slice(0, maximum)));
  } catch {
    // Storage unavailable
  }
}

export function clearDeviceList(key: string): void {
  try {
    localStorage.removeItem(key);
  } catch {
    // Storage unavailable
  }
}
