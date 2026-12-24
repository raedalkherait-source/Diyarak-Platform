import Link from "next/link";
import { DeleteAccountForm } from "@/components/DeleteAccountForm";
import { DevicesSection } from "@/components/DevicesSection";
import { ExportDataSection } from "@/components/ExportDataSection";
import { PreferencesForm } from "@/components/PreferencesForm";
import type { MySessionList } from "@/lib/devices";
import { managementFetch } from "@/lib/managementApi";

export default async function SettingsPage() {
  const sessions = await managementFetch<MySessionList>("/api/auth/sessions");

  return (
    <div className="container section">
      <div className="section-title">
        <h1>الإعدادات</h1>
        <Link href="/my" className="button secondary">← العودة</Link>
      </div>

      <PreferencesForm />
      <DevicesSection sessions={sessions.ok ? sessions.value.items : null} />
      <ExportDataSection />
      <DeleteAccountForm />
    </div>
  );
}
