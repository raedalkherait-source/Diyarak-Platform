"use client";

import { useEffect, useRef, useState } from "react";
import { newId } from "@/lib/newId";
import { loadPage, postForm } from "@/lib/formClient";
import { isLocation } from "@/lib/formReply";
import { photoUploadFailed, type PhotoUploadState } from "@/lib/listingFormStates";
import { photoFormAction, photosPage, type PhotoOwner } from "@/lib/photoOrder";
import { sendWithRetries } from "@/lib/photoSending";
import { leadsToAnotherPage } from "@/lib/stuckNavigation";
import { shrinkPhoto } from "@/lib/shrinkPhoto";

/** Where the refusals of the last uploads wait while the page loads afresh to show the new photos. */
const failuresKey = (listingId: string) => `diyarak.photo-upload-failures.${listingId}`;

interface ChosenPhoto {
  /** The same each time the photo is sent, so that it is added once. */
  id: string;
  file: File;
  small?: File;
}

/**
 * Shrinks and uploads the chosen photos one by one, then loads the page afresh at the photos (ADR-0100): as a
 * server action and a refresh in place, the new photos often never appeared on published listings. When the
 * connection is lost it stops, keeps the rest in their order, and goes on when it is back (ADR-0146).
 */
export function PhotoUploader({ listingId, remaining, owner = "listings" }: { listingId: string; remaining: number; owner?: PhotoOwner }) {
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

  const waiting = useRef<ChosenPhoto[]>([]);
  const done = useRef({ uploaded: 0, failures: [] as string[] });
  const [stopped, setStopped] = useState(0);
  const offline = useRef(false);
  const leaving = useRef(false);

  // On another page of the site the upload goes on, but must not bring people back here at its end.
  const elsewhere = useRef(false);
  useEffect(() => {
    elsewhere.current = false;
    return () => {
      elsewhere.current = true;
    };
  }, []);

  // A link pressed while photos are sent, whose page is still on its way.
  const pressed = useRef<string | null>(null);

  /** Loads a page of this listing, or the one that somebody has asked for meanwhile (ADR-0198). */
  function leaveFor(target: string) {
    leaving.current = true;
    if (pressed.current) window.location.assign(pressed.current);
    else loadPage(target);
  }

  async function upload() {
    setStopped(0);
    setErrors([]);
    while (waiting.current.length > 0) {
      const photo = waiting.current[0]!;
      const { uploaded, failures } = done.current;
      const number = uploaded + failures.length + 1;
      const total = uploaded + failures.length + waiting.current.length;
      photo.small ??= await shrinkPhoto(photo.file);
      const form = new FormData();
      form.set("photo", photo.small);
      form.set("photoId", photo.id);
      const reply = await sendWithRetries(
        async () => (await postForm<PhotoUploadState>(`${photoFormAction(listingId, owner)}/upload`, form)) ?? photoUploadFailed,
        (again) => setProgress(`جارٍ رفع الصورة ${number} من ${total}…${again ? " لم تصل، نعيد المحاولة." : ""}`),
      );
      if (isLocation(reply)) {
        // Signed out meanwhile.
        if (elsewhere.current) return;
        leaveFor(reply.location);
        return;
      }
      if (!reply.ok && reply.retry) {
        offline.current = !navigator.onLine;
        setProgress(null);
        setStopped(waiting.current.length);
        return;
      }
      waiting.current.shift();
      if (reply.ok) done.current.uploaded += 1;
      else failures.push(`${photo.file.name}: ${reply.error ?? photoUploadFailed.error}`);
    }
    finish();
  }

  function finish() {
    if (elsewhere.current) return;
    const { uploaded, failures } = done.current;
    done.current = { uploaded: 0, failures: [] };
    waiting.current = [];
    setStopped(0);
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
    leaveFor(photosPage(listingId, null, owner));
  }

  function take(input: HTMLInputElement) {
    const files = Array.from(input.files ?? []).slice(0, remaining);
    input.value = "";
    if (files.length === 0) return;
    waiting.current = files.map((file) => ({ id: newId(), file }));
    void upload();
  }

  // Photos chosen before React took the page over: nobody was told of them (ADR-0316).
  const field = useRef<HTMLInputElement>(null);
  const takeEarly = useRef(() => {
    if (field.current?.files?.length) take(field.current);
  });
  useEffect(() => takeEarly.current(), []);

  const goOn = useRef(upload);
  goOn.current = upload;
  useEffect(() => {
    if (stopped === 0) return;
    const online = () => void goOn.current();
    // It came back before this could listen for it.
    if (offline.current && navigator.onLine) {
      online();
      return;
    }
    window.addEventListener("online", online, { once: true });
    return () => window.removeEventListener("online", online);
  }, [stopped]);

  // The chosen photos are only in this page.
  const unsent = progress !== null || stopped > 0;
  useEffect(() => {
    if (!unsent) return;
    const ask = (event: BeforeUnloadEvent) => {
      if (!leaving.current) event.preventDefault();
    };
    window.addEventListener("beforeunload", ask);
    return () => window.removeEventListener("beforeunload", ask);
  }, [unsent]);

  useEffect(() => {
    if (!unsent) return;
    pressed.current = null;
    // On the window, so after Next.js: a link that the browser follows by itself needs nothing.
    const onClick = (event: MouseEvent) => {
      const link = event.target instanceof Element ? event.target.closest("a") : null;
      if (link?.href && event.defaultPrevented && leadsToAnotherPage(window.location.href, link.href)) pressed.current = link.href;
    };
    window.addEventListener("click", onClick);
    return () => window.removeEventListener("click", onClick);
  }, [unsent]);

  if (remaining <= 0) return <p className="notice">وصلت إلى الحد الأقصى من الصور.</p>;

  return (
    <div className="uploader">
      <label className="button secondary upload-label">
        + إضافة صور
        <input type="file" accept="image/jpeg,image/png,image/webp" multiple ref={field} onChange={(event) => take(event.target)} disabled={unsent} />
      </label>
      <p className="notice">JPEG أو PNG أو WebP. نصغّر الصور الكبيرة على جهازك قبل رفعها لتوفير الإنترنت، ونحذف بيانات الموقع (GPS) من كل الصور.</p>
      {progress ? <p className="notice" aria-live="polite">{progress}</p> : null}
      {stopped > 0 ? (
        <div className="form-error upload-stopped" role="alert">
          <p>
            توقف الرفع. صور لم تُرفع بعد: {stopped}. نتابع رفعها وحدنا عند عودة الاتصال، فاترك هذه الصفحة مفتوحة.
          </p>
          <div className="toolbar">
            <button type="button" className="button" onClick={() => void upload()}>متابعة الرفع</button>
            <button type="button" className="button secondary" onClick={finish}>إلغاء الباقي</button>
          </div>
        </div>
      ) : null}
      {errors.map((message) => (
        <p key={message} className="form-error" role="alert">{message}</p>
      ))}
    </div>
  );
}
