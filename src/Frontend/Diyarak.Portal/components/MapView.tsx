"use client";

import { useEffect, useState, type ComponentProps, type ComponentType } from "react";
import { fetchLostFiles } from "@/lib/lostFiles";
import type { LeafletMap } from "@/components/LeafletMap";

type Props = ComponentProps<typeof LeafletMap>;

/**
 * Loads the map after the page. When its files do not arrive, only the map is missing: with
 * next/dynamic the error replaced the whole page, and with it a form being filled in (ADR-0143).
 */
export function MapView(props: Props) {
  const [Loaded, setLoaded] = useState<ComponentType<Props> | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    if (Loaded || failed) return;
    let left = false;
    // Leaflet itself is a file of its own, which LeafletMap imports again without waiting.
    Promise.all([import("@/components/LeafletMap"), import("leaflet")]).then(
      ([module]) => left || setLoaded(() => module.LeafletMap),
      () => left || setFailed(true),
    );
    return () => {
      left = true;
    };
  }, [Loaded, failed]);

  if (Loaded) return <Loaded {...props} />;
  if (!failed) return <div className="leaflet-host map-loading" aria-hidden="true" />;
  return (
    <div className="leaflet-host map-missing" role="status">
      <p>تعذر تحميل الخريطة. بقية الصفحة تعمل بدونها.</p>
      <button type="button" className="button secondary" onClick={() => void fetchLostFiles().then(() => setFailed(false))}>إعادة تحميل الخريطة</button>
    </div>
  );
}
