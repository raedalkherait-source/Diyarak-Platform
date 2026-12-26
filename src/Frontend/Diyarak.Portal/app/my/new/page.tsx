import type { Metadata } from "next";
import { ListingForm } from "@/components/ListingForm";
import { getSessionToken } from "@/lib/session";
import { tokenSubject } from "@/lib/sessionCookies";
import { mapConfig } from "@/lib/map";

export const metadata: Metadata = { title: "إعلان جديد", robots: { index: false } };

export default async function NewListingPage() {
  const token = await getSessionToken();
  return (
    <div className="container section narrow">
      <h1>إعلان جديد</h1>
      <p className="notice">املأ البيانات، ثم أضف الصور وانشر الإعلان في الخطوة التالية. الحقول المعلّمة بـ * إلزامية.</p>
      <ListingForm mapConfig={mapConfig()} owner={(token && tokenSubject(token)) ?? ""} />
    </div>
  );
}
