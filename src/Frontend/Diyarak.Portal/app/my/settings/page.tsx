import { cookies } from "next/headers";
import Link from "next/link";
import { DeleteAccountForm } from "@/components/DeleteAccountForm";
import { DevicesSection } from "@/components/DevicesSection";
import { ExportDataSection } from "@/components/ExportDataSection";
import { PhoneSection } from "@/components/PhoneSection";
import { PreferencesForm } from "@/components/PreferencesForm";
import type { MySessionList } from "@/lib/devices";
import { managementFetch } from "@/lib/managementApi";
import { normalizePhone } from "@/lib/phone";
import { newPhoneCookie } from "@/lib/sessionCookies";

export default async function SettingsPage() {
  const [sessions, account, jar] = await Promise.all([
    managementFetch<MySessionList>("/api/auth/sessions"),
    managementFetch<{ phoneNumber: string | null }>("/api/auth/phone"),
    cookies(),
  ]);
  const phone = account.ok ? account.value.phoneNumber : null;

  return (
    <div className="container section">
      <div className="section-title">
        <h1>الإعدادات</h1>
        <Link href="/my" className="button secondary">← العودة</Link>
      </div>

      <PreferencesForm />
      {phone ? <PhoneSection phone={phone} codeSentTo={normalizePhone(jar.get(newPhoneCookie)?.value ?? "")} /> : null}
      <DevicesSection sessions={sessions.ok ? sessions.value.items : null} />
      <ExportDataSection />
      <DeleteAccountForm />
    </div>
  );
}
