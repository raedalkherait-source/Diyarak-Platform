/** What an owner changed on a published project or contractor profile, until a moderator has looked (ADR-0208). */
export interface ProfileChanges {
  what: string[];
  previousName: string | null;
  lastAt: string;
}

/** Keys are the API's ProfileChange names. */
export const profileChangeLabels: Record<string, string> = {
  Name: "الاسم",
  Description: "الوصف",
  Place: "المكان",
  Specialty: "الاختصاص",
  Photos: "صور جديدة",
};
