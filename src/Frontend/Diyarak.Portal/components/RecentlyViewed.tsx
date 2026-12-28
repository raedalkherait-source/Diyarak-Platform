"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { ClearDeviceList, DeviceListCleared } from "@/components/ClearDeviceList";
import { addToDeviceList, readDeviceList } from "@/lib/deviceList";

const STORAGE_KEY = "diyarak_recent";
const MAX_ITEMS = 10;

interface RecentItem {
  id: string;
  headline: string;
  price: string;
  viewedAt: number;
}

export function recordView(id: string, headline: string, price: string) {
  addToDeviceList<RecentItem>(STORAGE_KEY, { id, headline, price, viewedAt: Date.now() }, (other) => other.id === id, MAX_ITEMS);
}

export function RecentlyViewedRecorder({ id, headline, price }: { id: string; headline: string; price: string }) {
  useEffect(() => {
    recordView(id, headline, price);
  }, [id, headline, price]);
  return null;
}

export function RecentlyViewedList({ excludeId }: { excludeId?: string }) {
  const [items, setItems] = useState<RecentItem[]>([]);
  const [cleared, setCleared] = useState(false);

  useEffect(() => {
    setItems(readDeviceList<RecentItem>(STORAGE_KEY).filter((item) => item.id !== excludeId).slice(0, 5));
  }, [excludeId]);

  if (cleared) return <DeviceListCleared>مُسحت الإعلانات التي شاهدتها من هذا المتصفح.</DeviceListCleared>;
  if (items.length === 0) return null;

  return (
    <section className="panel recently-viewed">
      <div className="recently-viewed-head">
        <h2>شاهدت مؤخراً</h2>
        <ClearDeviceList storageKey={STORAGE_KEY} label="مسح الإعلانات التي شاهدتها" onCleared={() => setCleared(true)} />
      </div>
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
