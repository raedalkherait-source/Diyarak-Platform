import { normalizePhone } from "./phone";

/** What a message from the contact page is about; keys are the API's SupportTopic names (ADR-0206). */
export const supportTopicLabels: Record<string, string> = {
  Inquiry: "استفسار عام",
  Support: "دعم فني",
  Suggestion: "اقتراح",
  Complaint: "شكوى",
  Advertising: "إعلان أو شراكة",
};

/** Where a moderator can answer, from what the sender typed. */
export function answerLinks(contact: string): { href: string; text: string }[] {
  const phone = normalizePhone(contact);
  if (phone) {
    return [
      { href: `https://wa.me/${phone.slice(1)}`, text: "الرد عبر واتساب" },
      { href: `tel:${phone}`, text: "اتصال" },
    ];
  }
  // Nothing that could add a recipient or a text to the mail.
  return /^[^\s@?&,;:<>"]+@[^\s@?&,;:<>"]+$/.test(contact) ? [{ href: `mailto:${contact}`, text: "الرد بالبريد" }] : [];
}
