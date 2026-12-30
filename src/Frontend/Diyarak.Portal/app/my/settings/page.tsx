import { cookies } from "next/headers";
import Link from "next/link";
import { DeleteAccountForm } from "@/components/DeleteAccountForm";
import { ContactPhoneForm } from "@/components/ContactPhoneForm";
import { DevicesSection } from "@/components/DevicesSection";
import { EmailSection } from "@/components/EmailSection";
import { ExportDataSection } from "@/components/ExportDataSection";
import { PreferencesForm } from "@/components/PreferencesForm";
import type { MySessionList } from "@/lib/devices";
import { normalizeEmail } from "@/lib/email";
import { managementFetch } from "@/lib/managementApi";
import { newEmailCookie } from "@/lib/sessionCookies";

export default async function SettingsPage() {
  const [sessions, account, contact, jar] = await Promise.all([
    managementFetch<MySessionList>("/api/auth/sessions"),
    managementFetch<{ email: string | null }>("/api/auth/email"),
    managementFetch<{ phoneNumber: string | null }>("/api/market/contact-phone"),
    cookies(),
  ]);
  const email = account.ok ? account.value.email : null;

  return (
    <div className="container section">
      <div className="section-title">
        <h1>الإعدادات</h1>
        <Link href="/my" className="button secondary">← العودة</Link>
      </div>

      <PreferencesForm />
      {contact.ok ? <ContactPhoneForm phone={contact.value.phoneNumber} /> : null}
      {email ? <EmailSection email={email} codeSentTo={normalizeEmail(jar.get(newEmailCookie)?.value ?? "")} /> : null}
      <DevicesSection sessions={sessions.ok ? sessions.value.items : null} />
      <ExportDataSection />
      <DeleteAccountForm />
    </div>
  );
}
