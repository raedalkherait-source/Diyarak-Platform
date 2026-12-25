"use client";

import { useEffect, useState } from "react";
import { loadPage, postForm } from "@/lib/formClient";
import { isLocation } from "@/lib/formReply";
import { listingFormUrl, photoUploadFailed, type PhotoUploadState } from "@/lib/listingFormStates";
import { photosPage } from "@/lib/photoOrder";
import { shrinkPhoto } from "@/lib/shrinkPhoto";

/** Where the refusals of the last uploads wait while the page loads afresh to show the new photos. */
const failuresKey = (listingId: string) => `diyarak.photo-upload-failures.${listingId}`;

/**
 * Shrinks and uploads the chosen photos one by one, then loads the page afresh at the photos (ADR-0100): as a
 * server action and a refresh in place, the new photos often never appeared on published listings.
 */
export function PhotoUploader({ listingId, remaining }: { listingId: string; remaining: number }) {
  const [progress, setProgress] = useState<string | null>(null);
  const [errors, setErrors] = useState<string[]>([]);

  useEffect(() => {
    try {
      const saved = window.sessionStorage.getItem(failuresKey(listingId));
      if (saved === null) return;
      window.sessionStorage.removeItem(failuresKey(listingId));
      const parsed: unknown = JSON.parse(saved);
      if (Array.isArray(parsed)) setErrors(parsed.filter((item): item is string => typeof item === "string"));
    } catch {
      // No storage (private mode, ...): the refusals are not shown again.
    }
  }, [listingId]);

  async function onChange(event: React.ChangeEvent<HTMLInputElement>) {
    const files = Array.from(event.target.files ?? []).slice(0, remaining);
    event.target.value = "";
    if (files.length === 0) return;

    const failures: string[] = [];
    let uploaded = 0;
    for (const [index, file] of files.entries()) {
      setProgress(`جارٍ رفع الصورة ${index + 1} من ${files.length}…`);
      const form = new FormData();
      form.set("photo", await shrinkPhoto(file));
      const reply = (await postForm<PhotoUploadState>(listingFormUrl(listingId, "photos/upload"), form)) ?? photoUploadFailed;
      if (isLocation(reply)) {
        // Signed out meanwhile.
        loadPage(reply.location);
        return;
      }
      if (reply.ok) uploaded += 1;
      else failures.push(`${file.name}: ${reply.error ?? photoUploadFailed.error}`);
    }

    if (uploaded === 0) {
      setProgress(null);
      setErrors(failures);
      return;
    }

    try {
      if (failures.length > 0) window.sessionStorage.setItem(failuresKey(listingId), JSON.stringify(failures));
    } catch {
      // No storage: the page still shows the new photos.
    }
    loadPage(photosPage(listingId));
  }

  if (remaining <= 0) return <p className="notice">وصلت إلى الحد الأقصى من الصور.</p>;

  return (
    <div className="uploader">
      <label className="button secondary upload-label">
        + إضافة صور
        <input type="file" accept="image/jpeg,image/png,image/webp" multiple onChange={onChange} disabled={progress !== null} />
      </label>
      <p className="notice">JPEG أو PNG أو WebP. نصغّر الصور الكبيرة على جهازك قبل رفعها لتوفير الإنترنت، ونحذف بيانات الموقع (GPS) من كل الصور.</p>
      {progress ? <p className="notice" aria-live="polite">{progress}</p> : null}
      {errors.map((message) => (
        <p key={message} className="form-error" role="alert">{message}</p>
      ))}
    </div>
  );
}
