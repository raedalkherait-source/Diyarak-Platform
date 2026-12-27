import { PhotoUploader } from "@/components/PhotoUploader";
import { ScrollToHash } from "@/components/ScrollToHash";
import type { ManagementPhoto } from "@/lib/managementApi";
import { textFor } from "@/lib/pageParams";
import { photoFormAction, type PhotoOwner } from "@/lib/photoOrder";
import { photoGridSizes, previewSources } from "@/lib/photoPreview";

/** Shown in the photos section, where the photo buttons return to (ADR-0099). */
const photoNotices: Record<string, string> = {
  "photo-outdated": "تغيّرت الصور في مكان آخر، فعرضنا ترتيبها الحالي. حاول مجدداً.",
  "photo-failed": "تعذّر تعديل الصور. حاول مرة أخرى بعد قليل.",
};

const privatePath = { listings: "/my/photo", projects: "/my/project-photo" };

interface Props {
  id: string;
  /** Null when they could not be loaded. */
  items: ManagementPhoto[] | null;
  editable: boolean;
  notice: string | undefined;
  owner?: PhotoOwner;
}

/** The photos of an owner's listing or project: add, delete and order them (ADR-0099, ADR-0209). */
export function OwnerPhotos({ id, items, editable, notice, owner = "listings" }: Props) {
  const photosAction = photoFormAction(id, owner);
  const photoNotice = textFor(photoNotices, notice);
  return (
    <section className="panel" id="photos" tabIndex={-1}>
      <ScrollToHash id="photos" />
      <h2>الصور{items ? ` (${items.length})` : null}</h2>
      {photoNotice ? <p className="form-error" role="alert">{photoNotice}</p> : null}
      {items && items.length > 1 && editable ? (
        <p className="notice">الصورة الأولى هي الغلاف الذي يظهر في {owner === "projects" ? "قائمة المشاريع" : "نتائج البحث"}. غيّر الترتيب بالأزرار تحت كل صورة.</p>
      ) : null}
      {items && items.length > 0 ? (
        <ul className="photo-grid" role="list">
          {items.map((photo, index) => (
            <li key={photo.photoId}>
              <div className="photo-frame">
                {/* eslint-disable-next-line @next/next/no-img-element */}
                <img {...previewSources(`${privatePath[owner]}/${id}/${photo.photoId}`)} sizes={photoGridSizes} alt={`صورة ${index + 1}`} width={280} height={187} loading="lazy" decoding="async" />
                {index === 0 ? <span className="badge">الغلاف</span> : null}
                {editable ? (
                  <form method="post" action={photosAction}>
                    <input type="hidden" name="photo" value={photo.photoId} />
                    <button className="photo-delete" type="submit" name="action" value="delete" aria-label={`حذف الصورة ${index + 1}`}>×</button>
                  </form>
                ) : null}
              </div>
              {editable && items.length > 1 ? (
                <form className="photo-order" method="post" action={photosAction}>
                  <input type="hidden" name="photo" value={photo.photoId} />
                  {index > 0 ? (
                    <button type="submit" name="action" value="earlier" aria-label={`تقديم الصورة ${index + 1}`} title="تقديم">→</button>
                  ) : <span />}
                  {index > 0 ? (
                    <button type="submit" name="action" value="cover" aria-label={`اجعل الصورة ${index + 1} الغلاف`}>اجعلها الغلاف</button>
                  ) : null}
                  {index < items.length - 1 ? (
                    <button type="submit" name="action" value="later" aria-label={`تأخير الصورة ${index + 1}`} title="تأخير">←</button>
                  ) : <span />}
                </form>
              ) : null}
            </li>
          ))}
        </ul>
      ) : items ? (
        <p className="notice">لا توجد صور بعد.</p>
      ) : (
        <p className="form-error" role="alert">تعذر تحميل الصور الآن. حدّث الصفحة بعد قليل.</p>
      )}
      {editable && items ? <PhotoUploader listingId={id} owner={owner} remaining={30 - items.length} /> : null}
    </section>
  );
}
