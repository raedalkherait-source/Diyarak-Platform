import { ActionForm } from "@/components/ActionForm";
import { ListingChangesPanel } from "@/components/ListingChangesPanel";
import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { moderate } from "../../actions";
import { isListingId } from "@/lib/contact";
import { AcceptPrice } from "@/components/AcceptPrice";
import { PriceNearby } from "@/components/PriceNearby";
import { formatHours, formatPrice, negotiableText } from "@/lib/format";
import { featureLabels, label } from "@/lib/labels";
import { moderationFacts, moderationListingHref, moderationPhotoSrc, type ModerationListingDetail } from "@/lib/listingModeration";
import { managementFetch } from "@/lib/managementApi";
import { moderationLogActionLabels, reportReasonLabels } from "@/lib/moderation";
import { photoGridSizes, previewSources } from "@/lib/photoPreview";
import type { UnusualPrice } from "@/lib/unusualPrices";
import { closureReasonLabels, listingStatusLabels } from "@/lib/status";

export const metadata: Metadata = { title: "مراجعة إعلان", robots: { index: false } };

type Props = { params: Promise<{ id: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

/**
 * Everything a moderator needs to decide on one listing in any status (ADR-0091). A suspended
 * listing has no public page, so this is where a moderator checks the owner's fixes before
 * reinstating it.
 */
export default async function ListingReviewPage({ params }: Props) {
  const { id } = await params;
  if (!isListingId(id)) notFound();

  const [result, prices] = await Promise.all([
    managementFetch<ModerationListingDetail>(`/api/moderation/listings/${id}`, { allowForbidden: true }),
    managementFetch<{ items: UnusualPrice[] }>("/api/moderation/unusual-prices", { allowForbidden: true }),
  ]);
  if (!result.ok && result.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }
  if (!result.ok && result.status === 404) notFound();

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      {!result.ok ? (
        <div className="form-error" role="alert">تعذّر تحميل الإعلان. حاول مرة أخرى بعد قليل.</div>
      ) : (
        <ListingReview detail={result.value} unusual={prices.ok ? prices.value.items.find((item) => item.listingId === result.value.listing.listingId) : undefined} />
      )}
    </div>
  );
}

function ListingReview({ detail, unusual }: { detail: ModerationListingDetail; unusual?: UnusualPrice }) {
  const { listing, property, photos, openReports, history, changes } = detail;
  const facts = moderationFacts(listing, property);
  const canSuspend = listing.status === "Published" || listing.status === "Paused";

  return (
    <>
      <span className={`status status-${listing.status.toLowerCase()}`}>{label(listingStatusLabels, listing.status)}</span>
      <h1>{listing.headline ?? "بدون عنوان"}</h1>
      <p className="notice">
        {listing.price ? [formatPrice(listing.price), negotiableText(listing.price)].filter(Boolean).join("، ") : "بدون سعر"}
        {listing.status === "Published" ? (
          <> · <Link href={`/listings/${listing.listingId}`} target="_blank" rel="noopener noreferrer">الصفحة العامة</Link></>
        ) : null}
        {" · "}<Link href={`/admin/publishers/${listing.publisherUserId}`}>كل ما نشره المعلن</Link>
      </p>
      {detail.publisherUsesStoppedNumber ? (
        <p className="warning">رقم هذا المعلن هو رقم حساب أوقفنا نشره. قبل أن تقرر افتح <Link href={`/admin/publishers/${listing.publisherUserId}`}>صفحة حسابه</Link>.</p>
      ) : null}
      {detail.stoppedPhotos.length > 0 ? (
        <p className="warning">
          في هذا الإعلان صور كانت عند حساب أوقفنا نشره:{" "}
          {detail.stoppedPhotos.map(({ userId, email }, index) => (
            <span key={userId}>{index > 0 ? "، " : ""}<Link href={`/admin/publishers/${userId}`}>{email ? <bdi dir="ltr" translate="no">{email}</bdi> : "افتح الحساب"}</Link></span>
          ))}
          . قد يكون صاحبه عاد ببريد آخر، أو كان هو من أخذ صور غيره.
        </p>
      ) : null}
      {detail.ownCopies.some((copy) => copy.takenDown) ? (
        <p className="warning">نشر المعلن هذه الصور في إعلان أوقفته الإدارة. افتح ذلك الإعلان من قسم «الصور» واقرأ سبب إيقافه قبل أن تقرر.</p>
      ) : null}
      {listing.status === "Suspended" && listing.moderationNote ? (
        <p className="moderation-log-note">سبب الإيقاف: {listing.moderationNote}</p>
      ) : null}
      {listing.status === "Draft" && listing.moderationNote ? (
        <p className="moderation-log-note">سبب رفض النشر: {listing.moderationNote}</p>
      ) : null}
      {listing.status === "PendingReview" && listing.reviewRequestedAt ? (
        <p>
          <span className="status status-review">
            أرسله المعلن للمراجعة قبل النشر · <time dateTime={listing.reviewRequestedAt}>{dateFormat.format(new Date(listing.reviewRequestedAt))}</time>
          </span>
        </p>
      ) : null}
      {listing.status === "Closed" && listing.closureReason ? (
        <p className="notice">سبب الإغلاق: {label(closureReasonLabels, listing.closureReason)}</p>
      ) : null}
      {listing.status === "Suspended" && listing.reviewRequestedAt ? (
        <p>
          <span className="status status-review">
            طلب المعلن المراجعة · <time dateTime={listing.reviewRequestedAt}>{dateFormat.format(new Date(listing.reviewRequestedAt))}</time>
          </span>
        </p>
      ) : null}
      {listing.status === "Suspended" ? (
        <p className="notice">يستطيع المعلن تعديل إعلانه وهو موقوف؛ ما تراه هنا هو نسخته الحالية بعد أي تعديل.</p>
      ) : null}

      {changes ? (
        <section className="panel">
          <h2>تعديلات تحتاج نظرة</h2>
          <ListingChangesPanel listingId={listing.listingId} changes={changes} />
        </section>
      ) : null}

      <section className="panel">
        <h2>الصور ({photos.length})</h2>
        {photos.length === 0 ? (
          <p className="notice">لا توجد صور.</p>
        ) : (
          <ul className="photo-grid" role="list">
            {photos.map((photo, index) => (
              <li key={photo.photoId} className="photo-frame">
                {/* Opens the full photo in a new tab, to check details the thumbnail crops. */}
                <a href={moderationPhotoSrc(listing.listingId, photo.photoId)} target="_blank" rel="noopener noreferrer">
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img {...previewSources(moderationPhotoSrc(listing.listingId, photo.photoId))} sizes={photoGridSizes} alt={`الصورة ${index + 1}`} width={280} height={187} loading="lazy" decoding="async" />
                </a>
                {index === 0 ? <span className="badge">الغلاف</span> : null}
              </li>
            ))}
          </ul>
        )}
        {detail.photoCopies.length > 0 ? (
          <>
            <h3>صور مثلها في إعلانات لحسابات أخرى</h3>
            <p className="notice">قد يعرض العقار نفسه مالكه ومكتب معاً. قارن العنوان والسعر والموقع قبل أن تقرر.</p>
            <ul className="report-list" role="list">
              {detail.photoCopies.map((copy) => (
                <li key={copy.listingId}>
                  <Link href={moderationListingHref(copy.listingId)}>{copy.headline ?? "بدون عنوان"}</Link>
                  <span className="notice">
                    {" · "}{label(listingStatusLabels, copy.status)} · صور متشابهة: {copy.photos}
                    {copy.publisherStopped ? " · حساب موقوف" : ""}
                  </span>
                </li>
              ))}
            </ul>
          </>
        ) : null}
        {detail.ownCopies.length > 0 ? (
          <>
            <h3>إعلانات أخرى للمعلن نفسه بهذه الصور</h3>
            <ul className="report-list" role="list">
              {detail.ownCopies.map((copy) => (
                <li key={copy.listingId}>
                  <Link href={moderationListingHref(copy.listingId)}>{copy.headline ?? "بدون عنوان"}</Link>
                  <span className="notice">
                    {" · "}{label(listingStatusLabels, copy.status)} · صور متشابهة: {copy.photos}
                    {copy.takenDown && copy.status !== "Suspended" ? " · أوقفته الإدارة قبل أن يسحبه صاحبه" : ""}
                  </span>
                </li>
              ))}
            </ul>
          </>
        ) : null}
      </section>

      {detail.description ? (
        <section className="panel">
          <h2>الوصف</h2>
          <p className="listing-description" dir="auto">{detail.description}</p>
        </section>
      ) : null}

      <section className="panel">
        <h2>تفاصيل العقار</h2>
        {property === null ? <p className="notice">العقار المرتبط بهذا الإعلان غير موجود.</p> : null}
        {facts.length > 0 ? (
          <dl className="facts-table">
            {facts.map(([name, value]) => (
              <div key={name}>
                <dt>{name}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
        ) : null}
        {property && property.features.length > 0 ? (
          <ul className="chips spaced-top" role="list">
            {property.features.map((feature) => (
              <li key={feature}>{label(featureLabels, feature)}</li>
            ))}
          </ul>
        ) : null}
      </section>

      {property ? <PriceNearby price={listing.price} transactionIntent={listing.transactionIntent} property={property} forModerator /> : null}

      {unusual ? (
        <section className="panel">
          <h2>هذا السعر في قائمة الأسعار غير المعتادة</h2>
          <p className="notice">إن وجدته صحيحاً فاضغط الزر، فيخرج الإعلان من القائمة ما لم يتغير سعر المتر.</p>
          <AcceptPrice item={unusual} />
        </section>
      ) : null}

      <section className="panel">
        <h2>البلاغات المفتوحة ({openReports.length})</h2>
        {openReports.length === 0 ? (
          <p className="notice">لا توجد بلاغات مفتوحة.</p>
        ) : (
          <ul className="report-list" role="list">
            {openReports.map((report) => (
              <li key={report.reportId}>
                <strong>{label(reportReasonLabels, report.reason)}</strong>
                <span className="notice"> · <time dateTime={report.createdAt}>{dateFormat.format(new Date(report.createdAt))}</time></span>
                {report.comment ? <p>{report.comment}</p> : null}
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="panel moderation-actions">
        <h2>القرار</h2>
        {canSuspend ? (
          <ActionForm action={moderate.bind(null, listing.listingId)} className="suspend-form">
            <input type="hidden" name="action" value="suspend" />
            <label className="field">
              سبب الإيقاف (يظهر للمعلن)
              <input name="note" required maxLength={500} />
            </label>
            <button className="button" type="submit">إيقاف الإعلان</button>
          </ActionForm>
        ) : null}
        {listing.status === "PendingReview" ? (
          <>
            <ActionForm action={moderate.bind(null, listing.listingId)}>
              <input type="hidden" name="action" value="approve" />
              <button className="button" type="submit">موافقة ونشر</button>
            </ActionForm>
            <ActionForm action={moderate.bind(null, listing.listingId)} className="suspend-form">
              <input type="hidden" name="action" value="reject" />
              <label className="field">
                سبب الرفض وما يجب تصحيحه (يظهر للمعلن)
                <input name="note" required maxLength={500} />
              </label>
              <button className="button secondary" type="submit">رفض النشر</button>
            </ActionForm>
          </>
        ) : null}
        {listing.status === "Suspended" ? (
          <ActionForm action={moderate.bind(null, listing.listingId)}>
            <input type="hidden" name="action" value="reinstate" />
            {detail.featuredHoursPassed > 0 ? (
              <>
                <input type="hidden" name="featuredTime" value="shown" />
                <label className="checkbox-field">
                  <input type="checkbox" name="returnFeaturedTime" />
                  كان الإيقاف خطأ منّا: أعد إلى الإعلان ما ضاع من تمييزه المدفوع ({formatHours(detail.featuredHoursPassed)})
                </label>
              </>
            ) : null}
            <button className="button" type="submit">إعادة النشر</button>
          </ActionForm>
        ) : null}
        {listing.status === "Suspended" ? (
          <ActionForm action={moderate.bind(null, listing.listingId)} className="suspend-form">
            <input type="hidden" name="action" value="keep-suspended" />
            <label className="field">
              ما الذي ما زال يحتاج تصحيحاً؟ (يحلّ محل سبب الإيقاف ويظهر للمعلن)
              <input name="note" required maxLength={500} />
            </label>
            <button className="button secondary" type="submit">إبقاء الإعلان موقوفاً</button>
          </ActionForm>
        ) : null}
        {openReports.length > 0 ? (
          <ActionForm action={moderate.bind(null, listing.listingId)}>
            <input type="hidden" name="action" value="dismiss-reports" />
            <button className="button secondary" type="submit">رفض البلاغات</button>
          </ActionForm>
        ) : null}
        {!canSuspend && listing.status !== "Suspended" && listing.status !== "PendingReview" && openReports.length === 0 ? (
          <p className="notice">لا يوجد قرار متاح لإعلان بهذه الحالة.</p>
        ) : null}
      </section>

      <section className="panel">
        <h2>سجل القرارات</h2>
        {history.length === 0 ? (
          <p className="notice">لم يُتخذ أي قرار بشأن هذا الإعلان بعد.</p>
        ) : (
          <ol className="report-list" role="list">
            {history.map((item) => (
              <li key={item.id}>
                <strong>{label(moderationLogActionLabels, item.action)}</strong>
                <span className="notice">
                  {" · "}<time dateTime={item.occurredAt}>{dateFormat.format(new Date(item.occurredAt))}</time>
                  {" · "}
                  {item.moderatorEmail ? (
                    <>بواسطة <bdi className="address" dir="ltr" translate="no">{item.moderatorEmail}</bdi></>
                  ) : (
                    "بواسطة حساب محذوف"
                  )}
                </span>
                {item.note ? <p>{item.note}</p> : null}
              </li>
            ))}
          </ol>
        )}
      </section>
    </>
  );
}
