"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { EarlyButton } from "@/components/EarlyButton";
import { copyText } from "@/lib/copyText";

interface ShareButtonsProps {
  url: string;
  title: string;
}

export function ShareButtons({ url, title }: ShareButtonsProps) {
  const encoded = encodeURIComponent(url);
  const encodedTitle = encodeURIComponent(title);
  const [copied, setCopied] = useState(false);
  const [failed, setFailed] = useState(false);
  const [canShare, setCanShare] = useState(false);
  const timerRef = useRef<ReturnType<typeof setTimeout>>(undefined);

  useEffect(() => {
    setCanShare(typeof navigator.share === "function");
    return () => clearTimeout(timerRef.current);
  }, []);

  async function handleNativeShare() {
    try {
      await navigator.share({ title, url });
    } catch {
      // User cancelled or not supported
    }
  }

  const handleCopyLink = useCallback(async () => {
    // Browsers inside other apps, such as Facebook's, may refuse or lack it.
    const done = await copyText(url);
    clearTimeout(timerRef.current);
    setCopied(done);
    setFailed(!done);
    if (done) timerRef.current = setTimeout(() => setCopied(false), 2000);
  }, [url]);

  return (
    <div className="share-buttons">
      <span className="share-label">مشاركة:</span>
      <a
        href={`https://wa.me/?text=${encodedTitle}%20${encoded}`}
        target="_blank"
        rel="noopener noreferrer nofollow"
        referrerPolicy="no-referrer"
        className="button secondary share-btn"
        title="مشاركة عبر واتساب"
      >
        واتساب
      </a>
      <a
        href={`https://t.me/share/url?url=${encoded}&text=${encodedTitle}`}
        target="_blank"
        rel="noopener noreferrer nofollow"
        referrerPolicy="no-referrer"
        className="button secondary share-btn"
        title="مشاركة عبر تلغرام"
      >
        تلغرام
      </a>
      <EarlyButton className="button secondary share-btn" onClick={handleCopyLink} title="نسخ الرابط">
        {copied ? "تم النسخ ✓" : "نسخ الرابط"}
      </EarlyButton>
      <span role="status" aria-live="polite" className="sr-only">{copied ? "تم نسخ الرابط" : ""}</span>
      {canShare && (
        <button type="button" className="button secondary share-btn" onClick={handleNativeShare} title="مشاركة">
          مشاركة
        </button>
      )}
      {failed ? <p className="notice" role="alert">لم يسمح المتصفح بالنسخ. انسخ الرابط بيدك: <span dir="ltr" translate="no" className="share-url">{url}</span></p> : null}
    </div>
  );
}
