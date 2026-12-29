"use client";

import Link from "next/link";
import type { ComponentProps } from "react";
import { useNews } from "@/lib/unreadNotifications";

/** Leads to the account page, and says how many notifications wait in the bell there (ADR-0277). */
export function AccountLink({ account, ...props }: Omit<ComponentProps<typeof Link>, "href" | "children"> & { account: string }) {
  const { unread } = useNews(account);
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

/** Leads moderators to what waits for their decision, while something does (ADR-0279). */
export function WaitingWorkLink({ account, ...props }: Omit<ComponentProps<typeof Link>, "href" | "children"> & { account: string }) {
  const { waiting } = useNews(account);
  return waiting > 0 ? <Link {...props} href="/admin">للمراجعة: {waiting}</Link> : null;
}
