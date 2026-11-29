"use client";

import { useEffect, useState } from "react";
import Link from "next/link";

const STORAGE_KEY = "diyarak_recent";
const MAX_ITEMS = 10;

interface RecentItem {
  id: string;
  headline: string;
  price: string;
  viewedAt: number;
}

export function recordView(id: string, headline: string, price: string) {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    const items: RecentItem[] = raw ? JSON.parse(raw) : [];
    const filtered = items.filter((item) => item.id !== id);
    filtered.unshift({ id, headline, price, viewedAt: Date.now() });
    localStorage.setItem(STORAGE_KEY, JSON.stringify(filtered.slice(0, MAX_ITEMS)));
  } catch {
    // Storage unavailable
  }
}

export function RecentlyViewedRecorder({ id, headline, price }: { id: string; headline: string; price: string }) {
  useEffect(() => {
    recordView(id, headline, price);
  }, [id, headline, price]);
  return null;
}

export function RecentlyViewedList({ excludeId }: { excludeId?: string }) {
  const [items, setItems] = useState<RecentItem[]>([]);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw) {
        const parsed: RecentItem[] = JSON.parse(raw);
        setItems(parsed.filter((item) => item.id !== excludeId).slice(0, 5));
      }
    } catch {
      // Storage unavailable
    }
  }, [excludeId]);

  if (items.length === 0) return null;

  return (
    <section className="panel recently-viewed">
      <h2>شاهدت مؤخراً</h2>
      <ul className="recently-viewed-list" role="list">
        {items.map((item) => (
          <li key={item.id}>
            <Link href={`/listings/${item.id}`} className="recently-viewed-item">
              <span className="recently-viewed-title">{item.headline}</span>
              <span className="recently-viewed-price">{item.price}</span>
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
