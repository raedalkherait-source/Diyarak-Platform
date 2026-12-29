"use client";

import { useState, useEffect, useCallback, useRef } from "react";
import Link from "next/link";
import { AccountLink } from "@/components/AccountLink";
import { useUnreadNotifications } from "@/lib/unreadNotifications";
import { AddListingLink } from "@/components/AddListing";
import { SignInLink } from "@/components/SignInLink";
import { EarlyButton } from "@/components/EarlyButton";
import { usePathname } from "next/navigation";
import { useBackCloses } from "@/lib/useBackCloses";

const links = [
  { href: "/search?transactionIntent=Sell", label: "شراء" },
  { href: "/search?transactionIntent=Rent", label: "إيجار" },
  { href: "/search?propertyCategory=CommercialProperty", label: "تجاري" },
  { href: "/projects", label: "مشاريع" },
  { href: "/prices", label: "أسعار" },
  { href: "/agencies", label: "مكاتب" },
  { href: "/contractors", label: "مقاولون" },
];

export function MobileNav({ signedIn, account }: { signedIn: boolean; account: string }) {
  const [open, setOpen] = useState(false);
  const unread = useUnreadNotifications(account);
  const pathname = usePathname();
  const panelRef = useRef<HTMLElement>(null);
  const toggleRef = useRef<HTMLButtonElement>(null);

  const closed = useCallback(() => {
    setOpen(false);
    toggleRef.current?.focus();
  }, []);
  const close = useBackCloses(open, closed);
  // The next page may differ in its filter alone, and takes the menu's step in the history.
  const link = { replace: true, onClick: () => setOpen(false) };

  useEffect(() => { setOpen(false); }, [pathname]);

  useEffect(() => {
    if (open) document.body.style.overflow = "hidden";
    else document.body.style.overflow = "";
    return () => { document.body.style.overflow = ""; };
  }, [open]);

  useEffect(() => {
    if (!open) return;
    function onKeyDown(e: KeyboardEvent) {
      if (e.key === "Escape") { close(); return; }
      if (e.key !== "Tab" || !panelRef.current) return;
      const focusable = panelRef.current.querySelectorAll<HTMLElement>("a, button");
      if (focusable.length === 0) return;
      const first = focusable[0]!;
      const last = focusable[focusable.length - 1]!;
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    }
    document.addEventListener("keydown", onKeyDown);
    panelRef.current?.querySelector<HTMLElement>("a")?.focus();
    return () => document.removeEventListener("keydown", onKeyDown);
  }, [open, close]);

  return (
    <>
      <EarlyButton
        ref={toggleRef}
        className="mobile-nav-toggle"
        onClick={() => (open ? close() : setOpen(true))}
        aria-expanded={open}
        aria-label={open ? "إغلاق القائمة" : unread > 0 ? `فتح القائمة (إشعارات جديدة: ${unread})` : "فتح القائمة"}
      >
        <span className="hamburger-line" />
        <span className="hamburger-line" />
        <span className="hamburger-line" />
        {unread > 0 && !open ? <span className="menu-news" /> : null}
      </EarlyButton>
      {open && (
        <div className="mobile-nav-overlay" onClick={close}>
          <nav
            ref={panelRef}
            className="mobile-nav-panel"
            aria-label="القائمة الرئيسية"
            onClick={(e) => e.stopPropagation()}
          >
            {links.map(({ href, label }) => {
              const target = href.split("?")[0]!;
              const isCurrent = pathname === target || pathname.startsWith(`${target}/`);
              return (
                <Link key={href} href={href} {...link} className="mobile-nav-link" aria-current={isCurrent ? "page" : undefined}>
                  {label}
                </Link>
              );
            })}
            <hr className="mobile-nav-divider" />
            {signedIn ? (
              <AccountLink account={account} {...link} className="mobile-nav-link mobile-nav-cta" />
            ) : (
              <>
                <AddListingLink {...link} className="mobile-nav-link mobile-nav-cta" />
                <SignInLink {...link} className="mobile-nav-link" />
              </>
            )}
          </nav>
        </div>
      )}
    </>
  );
}
