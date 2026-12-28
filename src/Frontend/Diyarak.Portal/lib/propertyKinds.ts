const rooms = ["totalRooms", "bedroomCount", "bathroomCount"];

/** What the forms do not ask about a kind of property, and the only features they offer for it (ADR-0231). */
const kinds: Record<string, { without: string[]; features: string[] }> = {
  Plot: {
    without: [...rooms, "floorNumber", "buildingFloorCount", "constructionYear", "parkingSpaceCount", "finishingLevel"],
    features: ["GardenOrSharedGardenUse", "WaterWell", "WaterTank", "SolarPowerSystem", "GeneratorSubscription", "SecurityGuard"],
  },
  GarageOrParkingSpace: {
    without: rooms,
    features: ["Elevator", "Basement", "StepFreeAccess", "SolarPowerSystem", "GeneratorSubscription", "SecurityGuard"],
  },
};

const kind = (category: string) => (Object.hasOwn(kinds, category) ? kinds[category] : undefined);

export const hasField = (category: string, name: string): boolean => !kind(category)?.without.includes(name);

/** The kinds that a field or a feature does not fit, for the styles that hide its filter (ADR-0233). */
export const kindsWithout = (name: string): string | undefined =>
  Object.keys(kinds).filter((category) => !hasField(category, name)).join(" ") || undefined;
export const kindsWithoutFeature = (feature: string): string | undefined =>
  Object.keys(kinds).filter((category) => !hasFeature(category, feature)).join(" ") || undefined;

export const hasFeature = (category: string, feature: string): boolean => kind(category)?.features.includes(feature) ?? true;
