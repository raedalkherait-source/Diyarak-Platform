import type { Metadata, Viewport } from "next";
import Link from "next/link";
import { AddListingLink } from "@/components/AddListing";
import { SignInLink } from "@/components/SignInLink";
import { NavLink } from "@/components/NavLink";
import { ServiceWorkerRegistration } from "@/components/ServiceWorkerRegistration";
import { ThemeToggle } from "@/components/ThemeToggle";
import { dockId } from "@/lib/dock";
import { CompareBar } from "@/components/CompareListings";
import { BackToTop } from "@/components/BackToTop";
import { IncompletePage } from "@/components/IncompletePage";
import { NavigationGuard } from "@/components/NavigationGuard";
import { PostDeadline } from "@/components/PostDeadline";
import { TranslationGuard } from "@/components/TranslationGuard";
import { KeepFocus } from "@/components/KeepFocus";
import { MobileNav } from "@/components/MobileNav";
import { accountId, getSessionToken } from "@/lib/session";
import { AccountLink, WaitingWorkLink } from "@/components/AccountLink";
import "./globals.css";

export const metadata: Metadata = {
  // Absolute base for Open Graph image URLs in shared links.
  metadataBase: new URL(process.env.PORTAL_PUBLIC_URL ?? "http://localhost:3000"),
  title: { default: "ديارك — عقارات سوريا للبيع والإيجار", template: "%s | ديارك" },
  description: "ابحث عن شقق وبيوت ومحلات للبيع والإيجار في جميع المحافظات السورية.",
  manifest: "/manifest.json",
  icons: {
    icon: [
      { url: "/icon.svg", type: "image/svg+xml" },
      { url: "/icon-192.png", type: "image/png", sizes: "192x192" },
    ],
    apple: "/icon-192.png",
  },
  appleWebApp: { capable: true, statusBarStyle: "default", title: "ديارك" },
  openGraph: {
    type: "website",
    siteName: "ديارك",
    locale: "ar_SY",
  },
  twitter: {
    card: "summary_large_image",
    site: "@diyarak_app",
  },
};

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  viewportFit: "cover",
  themeColor: [
    { media: "(prefers-color-scheme: light)", color: "#0f6b5c" },
    { media: "(prefers-color-scheme: dark)", color: "#12171a" },
  ],
};

export default async function RootLayout({ children }: { children: React.ReactNode }) {
  const [token, account] = await Promise.all([getSessionToken(), accountId()]);
  const signedIn = token !== null;

  return (
    <html lang="ar" dir="rtl" suppressHydrationWarning>
      <head>
        <meta name="color-scheme" content="light dark" />
        <meta name="format-detection" content="telephone=no" />
        <link rel="dns-prefetch" href="https://tile.openstreetmap.org" />
        <link rel="preconnect" href="https://tile.openstreetmap.org" crossOrigin="anonymous" />
      </head>
      <body>
        <IncompletePage />
        <noscript><div className="noscript-banner">يُرجى تفعيل JavaScript لاستخدام جميع ميزات ديارك.</div></noscript>
        <a href="#main-content" className="skip-link">تخطي إلى المحتوى</a>
        <header className="site-header">
          <div className="container">
            <Link href="/" className="logo">ديارك</Link>
            <nav className="nav" aria-label="التنقل الرئيسي">
              <Link href="/search?transactionIntent=Sell">شراء</Link>
              <Link href="/search?transactionIntent=Rent">إيجار</Link>
              <Link href="/search?propertyCategory=CommercialProperty">تجاري</Link>
              <NavLink href="/projects">مشاريع</NavLink>
              <NavLink href="/prices">أسعار</NavLink>
              <NavLink href="/agencies">مكاتب</NavLink>
              <NavLink href="/contractors">مقاولون</NavLink>
            </nav>
            <ThemeToggle />
            {signedIn ? (
              <div className="header-account desktop-only">
                <WaitingWorkLink account={account} />
                <AccountLink className="button header-cta" account={account} />
              </div>
            ) : (
              <div className="header-account desktop-only">
                <SignInLink />
                <AddListingLink className="button header-cta" />
              </div>
            )}
            <MobileNav signedIn={signedIn} account={account} />
          </div>
        </header>
        <NavigationGuard />
        <PostDeadline />
        <TranslationGuard />
        <ServiceWorkerRegistration />
        <KeepFocus />
        <main id="main-content" tabIndex={-1}>{children}</main>
        <footer className="site-footer">
          <div className="container footer-grid">
            <nav className="footer-col" aria-label="تصفح العقارات">
              <h2 className="footer-heading">تصفح العقارات</h2>
              <Link href="/search?transactionIntent=Sell">شراء</Link>
              <Link href="/search?transactionIntent=Rent">إيجار</Link>
              <Link href="/search?propertyCategory=CommercialProperty">عقارات تجارية</Link>
              <NavLink href="/projects">مشاريع على المخطط</NavLink>
            </nav>
            <nav className="footer-col" aria-label="خدمات">
              <h2 className="footer-heading">خدمات</h2>
              <NavLink href="/prices">أسعار العقارات</NavLink>
              <NavLink href="/agencies">دليل المكاتب</NavLink>
              <NavLink href="/contractors">دليل المقاولين</NavLink>
              <NavLink href="/tools">أدوات عقارية</NavLink>
              <NavLink href="/compare">مقارنة الإعلانات</NavLink>
            </nav>
            <nav className="footer-col" aria-label="ديارك">
              <h2 className="footer-heading">ديارك</h2>
              <NavLink href="/faq">الأسئلة الشائعة</NavLink>
              <NavLink href="/safety">نصائح الأمان</NavLink>
              <NavLink href="/contact">تواصل معنا</NavLink>
              <NavLink href="/terms">شروط الاستخدام</NavLink>
              <NavLink href="/privacy">سياسة الخصوصية</NavLink>
            </nav>
          </div>
          <div className="container footer-bottom">
            <span>© {new Date().getFullYear()} ديارك — منصة العقارات في سوريا</span>
          </div>
        </footer>
        {/* Last, because it takes its own place at the end of the page and covers nothing there (ADR-0177). */}
        <div className="dock">
          <BackToTop />
          <div id={dockId} />
          <CompareBar />
        </div>
      </body>
    </html>
  );
}
