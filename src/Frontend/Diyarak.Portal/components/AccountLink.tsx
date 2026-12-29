"use client";

import Link from "next/link";
import type { ComponentProps } from "react";
import { useUnreadNotifications } from "@/lib/unreadNotifications";

/** Leads to the account page, and says how many notifications wait in the bell there (ADR-0277). */
export function AccountLink({ account, ...props }: Omit<ComponentProps<typeof Link>, "href" | "children"> & { account: string }) {
  const unread = useUnreadNotifications(account);
  return (
    <Link {...props} href="/my">
      إعلاناتي
      {unread > 0 ? (
        <>
          <span className="account-news" aria-hidden="true">{unread}</span>
          <span className="sr-only"> (إشعارات جديدة: {unread})</span>
        </>
      ) : null}
    </Link>
  );
}
