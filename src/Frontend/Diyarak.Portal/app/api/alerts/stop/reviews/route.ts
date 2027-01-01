import { mailboxStop } from "@/lib/mailboxStop";

/** Emails about new reviews (ADR-0326). */
export const { GET, POST } = mailboxStop("/api/market/public/review-emails/stop", "/alerts/stop/reviews");
