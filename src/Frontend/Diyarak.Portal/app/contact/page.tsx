import type { Metadata } from "next";
import Link from "next/link";
import { ContactForm } from "@/components/ContactForm";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript, supportWhatsAppDisplay, supportWhatsAppHref } from "@/lib/site";

export const metadata: Metadata = {
  title: "تواصل معنا",
  description: "تواصل مع فريق ديارك للاستفسارات والملاحظات.",
  alternates: { canonical: "/contact" },
  openGraph: {
    title: "تواصل معنا — ديارك",
    description: "تواصل مع فريق ديارك للاستفسارات والملاحظات.",
  },
};

export default function ContactPage() {
  return (
    <div className="container section">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "تواصل معنا" },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <span>تواصل معنا</span>
      </nav>
      <h1>تواصل معنا</h1>
      <p>يسعدنا تلقي ملاحظاتكم واستفساراتكم. يمكنكم التواصل معنا عبر الطرق التالية:</p>

      <div className="contact-grid">
        <section className="panel contact-card">
          <h2>البريد الإلكتروني</h2>
          <p>للاستفسارات العامة والدعم الفني:</p>
          <address><a href="mailto:support@diyarak.app" className="contact-link">support@diyarak.app</a></address>
        </section>

        <section className="panel contact-card">
          <h2>واتساب</h2>
          <p>للتواصل السريع:</p>
          <address>
            <p><bdi className="nowrap" dir="ltr" translate="no">{supportWhatsAppDisplay}</bdi></p>
            <a href={supportWhatsAppHref()} target="_blank" rel="noopener noreferrer nofollow" referrerPolicy="no-referrer" className="contact-link button whatsapp">مراسلة عبر واتساب</a>
          </address>
        </section>

        <section className="panel contact-card">
          <h2>الملاحظات والاقتراحات</h2>
          <p>نرحب بأي ملاحظة أو اقتراح لتحسين المنصة. أرسل لنا رسالة وسنرد في أقرب وقت.</p>
        </section>
      </div>

      <section className="panel contact-form-section">
        <h2>نموذج التواصل</h2>
        <ContactForm />
      </section>
    </div>
  );
}
