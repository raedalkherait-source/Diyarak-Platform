import type { Metadata } from "next";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";

export const metadata: Metadata = {
  title: "حاسبة الأقساط الشهرية",
  description: "احسب قسطك الشهري للتمويل العقاري — أداة مجانية من ديارك.",
  alternates: { canonical: "/tools/mortgage" },
  openGraph: {
    title: "حاسبة الأقساط الشهرية — ديارك",
    description: "احسب قسطك الشهري للتمويل العقاري.",
  },
};

export default function MortgageLayout({ children }: { children: React.ReactNode }) {
  return (
    <>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "أدوات عقارية", href: "/tools" },
        { name: "حاسبة الأقساط الشهرية" },
      ])) }} />
      {children}
    </>
  );
}
