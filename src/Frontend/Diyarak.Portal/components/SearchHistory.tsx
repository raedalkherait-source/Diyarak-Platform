"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { ClearDeviceList, DeviceListCleared } from "@/components/ClearDeviceList";
import { addToDeviceList, readDeviceList } from "@/lib/deviceList";

const STORAGE_KEY = "diyarak_search_history";
const MAX_ITEMS = 8;

interface SearchEntry {
  query: string;
  label: string;
  ts: number;
}

export function recordSearch(query: string, label: string) {
  addToDeviceList<SearchEntry>(STORAGE_KEY, { query, label, ts: Date.now() }, (other) => other.query === query, MAX_ITEMS);
}

export function SearchRecorder({ query, label }: { query: string; label: string }) {
  useEffect(() => {
    if (query) recordSearch(query, label);
  }, [query, label]);
  return null;
}

export function SearchHistory() {
  const [items, setItems] = useState<SearchEntry[]>([]);
  const [cleared, setCleared] = useState(false);

  useEffect(() => setItems(readDeviceList<SearchEntry>(STORAGE_KEY)), []);

  if (cleared) return <DeviceListCleared>مُسحت عمليات بحثك الأخيرة من هذا المتصفح.</DeviceListCleared>;
  if (items.length === 0) return null;

  return (
    <nav className="search-history" aria-label="عمليات البحث الأخيرة">
      <span className="search-history-label">بحثت مؤخراً:</span>
      <ul role="list">
        {items.map((item) => (
          <li key={item.query}>
            <Link href={`/search?${item.query}`} className="search-history-chip">
              {item.label}
            </Link>
          </li>
        ))}
      </ul>
      <ClearDeviceList storageKey={STORAGE_KEY} label="مسح عمليات البحث الأخيرة" onCleared={() => setCleared(true)} />
    </nav>
  );
}
