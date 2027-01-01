import { mailboxStop } from "@/lib/mailboxStop";

export const { GET, POST } = mailboxStop("/api/market/public/saved-search-alerts/stop", "/alerts/stop");
