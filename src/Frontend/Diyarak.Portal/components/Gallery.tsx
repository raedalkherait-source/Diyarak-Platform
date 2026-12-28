"use client";

import Image from "next/image";
import { EarlyButton } from "@/components/EarlyButton";
import { useCallback, useEffect, useRef, useState } from "react";
import { photoSrc } from "@/lib/format";
import type { PhotoOwner } from "@/lib/photoOrder";
import { fullScreenPhotoSizes, galleryPhotoSizes } from "@/lib/photoPreview";
import type { PublicListingPhoto } from "@/lib/types";
import { useBackCloses } from "@/lib/useBackCloses";
import { useSwipe } from "@/lib/useSwipe";

interface Props {
  /** The listing, project or contractor. */
  id: string;
  owner?: PhotoOwner;
  photos: PublicListingPhoto[];
  title: string;
}

export function Gallery({ id, owner = "listings", photos, title }: Props) {
  const [index, setIndex] = useState(0);
  const [lightbox, setLightbox] = useState(false);
  const current = photos[index];
  const closeRef = useRef<HTMLButtonElement>(null);
  const openRef = useRef<HTMLButtonElement>(null);
  const lightboxRef = useRef<HTMLDivElement>(null);
  const mainRef = useRef<HTMLDivElement>(null);

  const prev = useCallback(() => setIndex((i) => (i - 1 + photos.length) % photos.length), [photos.length]);
  const next = useCallback(() => setIndex((i) => (i + 1) % photos.length), [photos.length]);
  const turn = useCallback((to: "next" | "previous") => (to === "next" ? next() : prev()), [next, prev]);
  const close = useBackCloses(lightbox, useCallback(() => setLightbox(false), []));
  useSwipe(mainRef, photos.length > 1, turn);
  useSwipe(lightboxRef, lightbox && photos.length > 1, turn);

  useEffect(() => {
    if (!lightbox) return;
    closeRef.current?.focus();
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") { close(); return; }
      if (e.key === "ArrowLeft") { next(); return; }
      if (e.key === "ArrowRight") { prev(); return; }
      if (e.key !== "Tab" || !lightboxRef.current) return;
      const focusable = lightboxRef.current.querySelectorAll<HTMLElement>("button");
      if (focusable.length === 0) return;
      const first = focusable[0]!;
      const last = focusable[focusable.length - 1]!;
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    }
    document.addEventListener("keydown", onKey);
    document.body.style.overflow = "hidden";
    return () => {
      document.removeEventListener("keydown", onKey);
      document.body.style.overflow = "";
      openRef.current?.focus();
    };
  }, [lightbox, prev, next, close]);

  if (!current) {
    return <div className="gallery-main empty">لا توجد صور لهذا الإعلان</div>;
  }

  function handleKeyDown(e: React.KeyboardEvent) {
    // The large photo listens on the document.
    if (lightbox) return;
    if (e.key === "ArrowLeft") next();
    else if (e.key === "ArrowRight") prev();
  }

  return (
    <div onKeyDown={handleKeyDown} role="region" aria-roledescription="معرض صور" aria-label={title}>
      <div ref={mainRef} className="gallery-main">
        <EarlyButton
          ref={openRef}
          className="gallery-open"
          aria-label={`تكبير الصورة: ${title} — صورة ${index + 1} من ${photos.length}`}
          onClick={() => setLightbox(true)}
        >
          <Image
            src={photoSrc(id, current.photoId, owner)}
            alt=""
            fill
            priority={index === 0}
            sizes={galleryPhotoSizes}
          />
        </EarlyButton>
        {photos.length > 1 ? (
          <div className="gallery-nav">
            <EarlyButton onClick={(e) => { e.stopPropagation(); prev(); }} aria-label="الصورة السابقة">→</EarlyButton>
            {/* Whoever cannot see the photo hears that it changed; the large one says so itself. */}
            <span aria-live={lightbox ? "off" : "polite"}>{index + 1} من {photos.length}</span>
            <EarlyButton onClick={(e) => { e.stopPropagation(); next(); }} aria-label="الصورة التالية">←</EarlyButton>
          </div>
        ) : null}
      </div>
      {photos.length > 1 ? (
        <div className="gallery-thumbs" role="list">
          {photos.map((photo, photoIndex) => (
            <div key={photo.photoId} role="listitem">
              <EarlyButton
                aria-current={photoIndex === index}
                aria-label={`عرض الصورة ${photoIndex + 1}`}
                onClick={() => setIndex(photoIndex)}
              >
                <Image src={photoSrc(id, photo.photoId, owner)} alt="" width={96} height={64} sizes="96px" />
              </EarlyButton>
            </div>
          ))}
        </div>
      ) : null}

      {lightbox ? (
        <div ref={lightboxRef} className="lightbox" onClick={close} role="dialog" aria-modal="true" aria-label={`${title} — صورة ${index + 1} من ${photos.length}`}>
          <button ref={closeRef} type="button" className="lightbox-close" onClick={(e) => { e.stopPropagation(); close(); }} aria-label="إغلاق">✕</button>
          <div className="lightbox-content" onClick={(e) => e.stopPropagation()}>
            <Image
              src={photoSrc(id, current.photoId, owner)}
              alt={`${title} — صورة ${index + 1} من ${photos.length}`}
              fill
              sizes={fullScreenPhotoSizes}
              style={{ objectFit: "contain" }}
            />
          </div>
          {photos.length > 1 ? (
            <>
              <button type="button" className="lightbox-prev" onClick={(e) => { e.stopPropagation(); prev(); }} aria-label="السابقة">→</button>
              <button type="button" className="lightbox-next" onClick={(e) => { e.stopPropagation(); next(); }} aria-label="التالية">←</button>
              <div className="lightbox-counter" aria-live="polite">{index + 1} من {photos.length}</div>
            </>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}
