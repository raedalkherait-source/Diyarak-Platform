"use client";

import { useState, useEffect, useRef, useCallback } from "react";
import Link from "next/link";
import type { Notification } from "@/lib/notifications";
import { getReadIds, markAllRead, rememberNotifications } from "@/lib/unreadNotifications";

export function NotificationBell({ notifications, account, waiting }: { notifications: Notification[]; account: string; waiting: number }) {
  const [open, setOpen] = useState(false);
  const [readIds, setReadIds] = useState<Set<string>>(new Set());
  const ref = useRef<HTMLDivElement>(null);
  const bellRef = useRef<HTMLButtonElement>(null);

  // Also when the list closes: what is new stays marked while somebody reads it.
  useEffect(() => {
    if (!open) setReadIds(getReadIds());
  }, [open]);

  // For the mark in the header, which then need not ask.
  useEffect(() => rememberNotifications(account, notifications.map((n) => n.id), waiting), [account, notifications, waiting]);

  const close = useCallback(() => {
    setOpen(false);
    bellRef.current?.focus();
  }, []);

  useEffect(() => {
    if (!open) return;
    function handleClick(e: MouseEvent) {
      if (ref.current && !ref.current.contains(e.target as Node)) setOpen(false);
    }
    function handleKey(e: KeyboardEvent) {
      if (e.key === "Escape") close();
    }
    document.addEventListener("click", handleClick);
    document.addEventListener("keydown", handleKey);
    return () => {
      document.removeEventListener("click", handleClick);
      document.removeEventListener("keydown", handleKey);
    };
  }, [open, close]);

  const unread = notifications.filter((n) => !readIds.has(n.id)).length;

  function handleOpen() {
    setOpen(!open);
    if (!open && unread > 0) {
      markAllRead(notifications.map((n) => n.id));
    }
  }

  return (
    <div className="notification-center" ref={ref}>
      <button ref={bellRef} type="button" onClick={handleOpen} className="notification-bell" aria-expanded={open} aria-haspopup="true">
        <span className="sr-only">{unread > 0 ? `الإشعارات (${unread} جديدة)` : "الإشعارات"}</span>
        <span aria-hidden="true">🔔</span>
        {unread > 0 ? <span className="notification-badge" aria-hidden="true">{unread}</span> : null}
      </button>
      {open ? (
        <div className="notification-dropdown" role="region" aria-label="الإشعارات">
          <h2>الإشعارات</h2>
          {notifications.length === 0 ? (
            <p className="notification-empty">لا توجد إشعارات جديدة</p>
          ) : (
            <ul className="notification-list" role="list">
              {notifications.map((n) => (
                <li key={n.id} className={readIds.has(n.id) ? "notification-item read" : "notification-item"}>
                  <Link href={n.href} onClick={() => setOpen(false)}>
                    <strong>{n.title}</strong>
                    <span>{n.message}</span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </div>
      ) : null}
    </div>
  );
}
