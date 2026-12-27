import { RulesLink } from "@/components/RulesLink";
import { ForgetUnsentListing } from "@/components/ForgetUnsentListing";
import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { deleteDraft } from "@/app/my/actions";
import { EditListingForm } from "@/components/EditListingForm";
import { EditPropertyForm } from "@/components/EditPropertyForm";
import { ListingStatsPanel } from "@/components/ListingStatsPanel";
import { FeaturedPaymentStatus, FeatureListingPanel, type PaymentCatalog, type PaymentOrderView } from "@/components/FeatureListingPanel";
import { firstParams, textFor } from "@/lib/pageParams";
import type { ListingStatistics } from "@/lib/statistics";
import { PhotoUploader } from "@/components/PhotoUploader";
import { PublishButton } from "@/components/PublishButton";
import { ScrollToHash } from "@/components/ScrollToHash";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { ShareButtons } from "@/components/ShareButtons";
import { isListingId } from "@/lib/contact";
import { formatPrice } from "@/lib/format";
import { mapConfig } from "@/lib/map";
import { propertyFormValues, type ManagementProperty } from "@/lib/listingForm";
import { label, publishingRoleLabels, transactionIntentLabels } from "@/lib/labels";
import { isExpired } from "@/lib/listingExpiry";
import { managementFetch, type ManagementListing, type ManagementPhoto } from "@/lib/managementApi";
import { closureShownUntil } from "@/lib/endedListing";
import { ownerStatusFormAction } from "@/lib/ownerListingStatus";
import { photoFormAction } from "@/lib/photoOrder";
import { photoGridSizes, previewSources } from "@/lib/photoPreview";
import { siteUrl } from "@/lib/site";
import { ownerListingStatusLabel } from "@/lib/status";

export const metadata: Metadata = { title: "إدارة الإعلان", robots: { index: false } };

type Props = { params: Promise<{ id: string }>; searchParams: Promise<{ notice?: string }> };

const notices: Record<string, [string, "success" | "form-error"]> = {
  created: ["تم حفظ الإعلان كمسودة. أضف الصور ثم انشره.", "success"],
  "contact-unverified": ["تم حفظ الإعلان، لكن لم نتمكن من تفعيل التواصل لأن حسابك بلا رقم موثّق.", "form-error"],
  updated: ["تم حفظ التعديلات.", "success"],
  "property-updated": ["تم حفظ تفاصيل العقار.", "success"],
  published: ["تم نشر الإعلان. يظهر الآن للزوار في نتائج البحث. شارك رابطه مع من تعرف.", "success"],
  submitted: ["أُرسل الإعلان إلى فريق ديارك ليراجعه قبل نشره. ستصلك رسالة بالقرار، وتجده هنا أيضاً.", "success"],
  "form-failed": ["تعذّر الحفظ لأن الصفحة لم تكتمل بعد. حاول مجدداً.", "form-error"],
  "status-pause": ["تم إيقاف الإعلان مؤقتاً. لن يظهر للزوار حتى تعيد تفعيله.", "success"],
  "status-resume": ["عاد الإعلان للظهور للزوار.", "success"],
  "status-close": ["تم إنهاء الإعلان. شكراً لاستخدامك ديارك.", "success"],
  "delete-failed": ["تعذر حذف المسودة. ربما تغيّرت أو نُشرت؛ حدّث الصفحة وحاول مجدداً.", "form-error"],
  "payment-submitted": ["تم إرسال طلب التمييز. سنفعّله بعد تأكيد وصول المبلغ.", "success"],
  "status-failed": ["تعذر تغيير حالة الإعلان. حدّث الصفحة وحاول مجدداً.", "form-error"],
  "review-requested": ["تم إرسال طلب المراجعة. سيراجع فريق ديارك الإعلان، وستجد القرار هنا.", "success"],
  "review-request-failed": ["تعذر إرسال طلب المراجعة. حدّث الصفحة وحاول مجدداً.", "form-error"],
  withdrawn: ["سحبت الإعلان من المراجعة وعاد مسودة. يمكنك تعديله ثم إرساله مجدداً، أو حذفه.", "success"],
  "withdraw-failed": ["تعذر سحب الإعلان من المراجعة. ربما راجعه فريق ديارك للتو، وحالته الحالية ظاهرة في هذه الصفحة.", "form-error"],
  confirmed: ["شكراً لتأكيدك. يبقى الإعلان ظاهراً للزوار، والموعد الجديد للتأكيد في قسم «حالة الإعلان».", "success"],
  "confirm-failed": ["تعذر تأكيد الإعلان. ربما تغيّرت حالته للتو، وحالته الحالية ظاهرة في هذه الصفحة.", "form-error"],
};

/** Shown in the photos section, where the photo buttons return to (ADR-0099). */
const photoNotices: Record<string, string> = {
  "photo-outdated": "تغيّرت الصور في مكان آخر، فعرضنا ترتيبها الحالي. حاول مجدداً.",
  "photo-failed": "تعذّر تعديل الصور. حاول مرة أخرى بعد قليل.",
};

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });
const dayFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeZone: "Asia/Damascus" });

export default async function ManageListingPage({ params, searchParams }: Props) {
  const { id } = await params;
  const { notice } = await firstParams(searchParams);
  if (!isListingId(id)) notFound();

  const listing = await managementFetch<ManagementListing>(`/api/market/listings/${id}`);
  // Only the API can say that there is no such listing; any other failure is about to pass (ADR-0201).
  if (!listing.ok) {
    if (listing.status === 404) notFound();
    return <ServiceUnavailable />;
  }

  const value = listing.value;
  // A draft's publish button says beforehand whether it publishes or sends for review (ADR-0109).
  const [photos, review] = await Promise.all([
    managementFetch<{ items: ManagementPhoto[] }>(`/api/market/listings/${id}/photos`),
    value.status === "Draft" ? managementFetch<{ required: boolean }>("/api/market/listings/review-before-publication") : null,
  ]);
  const items = photos.ok ? photos.value.items : [];
  const reviewBeforePublication = review?.ok === true && review.value.required === true;
  const editable = value.status !== "Closed";
  const shownUntil = closureShownUntil(value, new Date());

  // A payment stays visible after the listing leaves the search results (ADR-0115).
  const isPublished = value.status === "Published";
  const [stats, catalog, promotion, orders] =
    value.status !== "Draft" && value.status !== "PendingReview"
      ? await Promise.all([
          managementFetch<ListingStatistics>(`/api/market/listings/${id}/statistics?days=30`),
          isPublished ? managementFetch<PaymentCatalog>("/api/market/payments/catalog") : null,
          managementFetch<{ featuredUntil: string | null }>(`/api/market/listings/${id}/promotion`),
          managementFetch<{ items: PaymentOrderView[] }>("/api/market/payments/orders"),
        ])
      : [null, null, null, null];
  const featuredUntil = promotion?.ok ? promotion.value.featuredUntil : null;
  // The API lists the newest first.
  const latestOrder = orders?.ok ? orders.value.items.find((order) => order.listingId === id) : undefined;
  const offered = catalog?.ok && catalog.value.products.length > 0 && catalog.value.methods.length > 0;

  // Without them nobody knows whether a payment waits already, and the owner might send the money twice.
  const paymentUnknown = isPublished
    ? catalog?.ok === false || (offered && (orders?.ok === false || promotion?.ok === false))
    : orders?.ok === false || promotion?.ok === false;

  const property =
    editable && value.subject.subjectType === "market.property"
      ? await managementFetch<ManagementProperty>(`/api/market/properties/${value.subject.subjectId}`)
      : null;
  // Plain form posts, not server actions: see app/my/listings/[id]/status/route.ts and photos/route.ts.
  const statusAction = ownerStatusFormAction(id);
  const photosAction = photoFormAction(id);
  const shownNotice = textFor(notices, notice);
  const photoNotice = textFor(photoNotices, notice);

  return (
    <div className="container section narrow">
      <ForgetUnsentListing listingId={id} />
      <Link href="/my" className="notice">→ إعلاناتي</Link>
      {shownNotice ? <p className={shownNotice[1]} role="status" data-answer>{shownNotice[0]}</p> : null}

      <div className="panel">
        <span className={`status status-${value.status.toLowerCase()}`}>
          {ownerListingStatusLabel(value)}
        </span>
        <h1>{value.headline ?? "إعلان بدون عنوان"}</h1>
        <p className="notice">
          {[
            label(transactionIntentLabels, value.context?.transactionIntent),
            value.price ? formatPrice(value.price) : "",
            value.context ? `المعلن: ${label(publishingRoleLabels, value.context.publishingRole)}` : "",
          ]
            .filter(Boolean)
            .join(" · ")}
        </p>
        {isPublished ? (
          <>
            <Link className="button secondary" href={`/listings/${id}`}>عرض الصفحة العامة</Link>
            <ShareButtons url={`${siteUrl()}/listings/${id}`} title={value.headline ?? ""} />
          </>
        ) : null}
      </div>

      {value.status === "Closed" ? (
        <section className="panel">
          <h2>ما يراه الزوار الآن</h2>
          {shownUntil ? (
            <>
              <p className="notice">
                من يفتح رابط الإعلان يعرف أن العقار {value.closureReason === "Sold" ? "بيع" : "أُجّر"}، ويرى نوعه ومحافظته وإعلانات
                مشابهة، حتى <time dateTime={shownUntil}>{dayFormat.format(new Date(shownUntil))}</time>. لا يظهر السعر ولا الصور ولا رقمك.
              </p>
              <Link className="button secondary" href={`/listings/${id}`}>عرض الصفحة العامة</Link>
            </>
          ) : (
            <p className="notice">لم يعد يظهر شيء من هذا الإعلان للزوار.</p>
          )}
        </section>
      ) : null}

      {value.status === "Suspended" ? (
        <section className="panel">
          <h2>أوقفت الإدارة هذا الإعلان</h2>
          <p className="form-error" role="alert">{value.moderationNote}</p>
          <RulesLink />
          {value.reviewRequestedAt ? (
            <p className="notice">
              أرسلت طلب المراجعة في <time dateTime={value.reviewRequestedAt}>{dateFormat.format(new Date(value.reviewRequestedAt))}</time>.
              {" "}سيراجع فريق ديارك الإعلان بنسخته الحالية، وستجد القرار هنا. يمكنك متابعة التعديل حتى ذلك الحين.
            </p>
          ) : (
            <p className="notice">صحّح المشكلة بتعديل الإعلان أو صوره، ثم اطلب المراجعة ليعيد فريق ديارك النظر فيه. ويمكنك سحب الإعلان بدلاً من ذلك.</p>
          )}
          <div className="toolbar">
            {value.reviewRequestedAt ? null : (
              <form method="post" action={statusAction}>
                <input type="hidden" name="action" value="review-request" />
                <button className="button" type="submit">اطلب المراجعة</button>
              </form>
            )}
            <form method="post" action={statusAction}>
              <input type="hidden" name="action" value="close" />
              <button className="button secondary" type="submit" name="reason" value="Withdrawn">سحب الإعلان</button>
            </form>
          </div>
        </section>
      ) : null}

      {value.status === "Draft" && value.moderationNote ? (
        <section className="panel">
          <h2>لم توافق الإدارة على نشر هذا الإعلان</h2>
          <p className="form-error" role="alert">{value.moderationNote}</p>
          <RulesLink />
          <p className="notice">
            {reviewBeforePublication
              ? "صحّح ذلك بتعديل الإعلان أو صوره، ثم أرسله مرة أخرى من قسم «النشر» في هذه الصفحة ليراجعه فريق ديارك."
              : "صحّح ذلك بتعديل الإعلان أو صوره، ثم انشره من قسم «النشر» في هذه الصفحة."}
          </p>
        </section>
      ) : null}

      {value.status === "PendingReview" ? (
        <section className="panel">
          <h2>بانتظار موافقة الإدارة</h2>
          <p className="notice">
            {value.reviewRequestedAt ? (
              <>أرسلته للمراجعة في <time dateTime={value.reviewRequestedAt}>{dateFormat.format(new Date(value.reviewRequestedAt))}</time>. </>
            ) : null}
            يراجع فريق ديارك الإعلانات قبل نشرها، وسيظهر للزوار فور الموافقة عليه. ستصلك رسالة بالقرار، ويمكنك متابعة التعديل
            حتى ذلك الحين؛ سيراجع الفريق نسخته الحالية.
          </p>
          <p className="notice">إذا لم تعد تريد نشره الآن، اسحبه من المراجعة ليعود مسودة، ثم احذفه أو أرسله لاحقاً.</p>
          <form method="post" action={statusAction}>
            <input type="hidden" name="action" value="withdraw" />
            <button className="button secondary" type="submit">سحب من المراجعة</button>
          </form>
        </section>
      ) : null}

      {value.status === "Published" || value.status === "Paused" ? (
        <section className="panel">
          <h2>حالة الإعلان</h2>
          {isExpired(value) && value.expiredAt ? (
            <p className="form-error" role="alert">
              أوقفنا عرض هذا الإعلان مؤقتاً في <time dateTime={value.expiredAt}>{dayFormat.format(new Date(value.expiredAt))}</time> لأنك لم
              تؤكد منذ مدة أنه ما زال متاحاً. إن كان العقار ما زال متاحاً فأعد تفعيله ليظهر للزوار من جديد، وإلا فأنهِ الإعلان.
            </p>
          ) : null}
          {value.status === "Published" && value.confirmBy ? (
            <p className="notice">
              يتوقف عرض الإعلان مؤقتاً إذا لم تؤكد قبل <time dateTime={value.confirmBy}>{dayFormat.format(new Date(value.confirmBy))}</time> أنه
              ما زال متاحاً، حتى تعيد تفعيله. نذكّرك برسالة قبل أسبوع من الموعد، وتعديل الإعلان يؤكده أيضاً.
            </p>
          ) : null}
          <div className="toolbar">
            {value.status === "Published" && value.confirmBy ? (
              <form method="post" action={statusAction}>
                <input type="hidden" name="action" value="confirm" />
                <button className="button" type="submit">ما زال متاحاً</button>
              </form>
            ) : null}
            {value.status === "Published" ? (
              <form method="post" action={statusAction}>
                <input type="hidden" name="action" value="pause" />
                <button className="button secondary" type="submit">إيقاف مؤقت</button>
              </form>
            ) : (
              <form method="post" action={statusAction}>
                <input type="hidden" name="action" value="resume" />
                <button className="button" type="submit">إعادة التفعيل</button>
              </form>
            )}
          </div>
          <details className="close-listing">
            <summary>إنهاء الإعلان نهائياً…</summary>
            <p className="notice">
              لن تتمكن من تعديل الإعلان أو إعادة نشره بعد الإنهاء، وتختفي تفاصيله وصوره ورقمك عن الزوار. إن اخترت
              «{value.context?.transactionIntent === "Sell" ? "تم البيع" : "تم التأجير"}» يخبر رابطه من يفتحه خلال 90 يوماً أن العقار{" "}
              {value.context?.transactionIntent === "Sell" ? "بيع" : "أُجّر"}، ويذكر نوعه ومحافظته فقط.
            </p>
            <form method="post" action={statusAction} className="toolbar">
              <input type="hidden" name="action" value="close" />
              <button className="button" type="submit" name="reason" value={value.context?.transactionIntent === "Sell" ? "Sold" : "Rented"}>
                {value.context?.transactionIntent === "Sell" ? "تم البيع" : "تم التأجير"}
              </button>
              <button className="button secondary" type="submit" name="reason" value="Withdrawn">سحب الإعلان</button>
            </form>
          </details>
        </section>
      ) : null}

      {/* Above all other forms: what a listing needs most, and what is left to do with a draft (ADR-0156). */}
      <section className="panel" id="photos" tabIndex={-1}>
        <ScrollToHash id="photos" />
        <h2>الصور{photos.ok ? ` (${items.length})` : null}</h2>
        {photoNotice ? <p className="form-error" role="alert">{photoNotice}</p> : null}
        {items.length > 1 && editable ? (
          <p className="notice">الصورة الأولى هي الغلاف الذي يظهر في نتائج البحث. غيّر الترتيب بالأزرار تحت كل صورة.</p>
        ) : null}
        {items.length > 0 ? (
          <ul className="photo-grid" role="list">
            {items.map((photo, index) => (
              <li key={photo.photoId}>
                <div className="photo-frame">
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img {...previewSources(`/my/photo/${id}/${photo.photoId}`)} sizes={photoGridSizes} alt={`صورة ${index + 1}`} width={280} height={187} loading="lazy" decoding="async" />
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
        ) : photos.ok ? (
          <p className="notice">لا توجد صور بعد.</p>
        ) : (
          <p className="form-error" role="alert">تعذر تحميل صور الإعلان الآن. حدّث الصفحة بعد قليل.</p>
        )}
        {editable && photos.ok ? <PhotoUploader listingId={id} remaining={30 - items.length} /> : null}
      </section>

      {value.status === "Draft" ? (
        <section className="panel">
          <h2>النشر</h2>
          <PublishButton listingId={id} version={value.version} photoCount={photos.ok ? items.length : null} reviewBeforePublication={reviewBeforePublication} />
          <p className="notice">يمكنك إكمال تفاصيل العقار أدناه قبل النشر أو بعده. ما كتبته فيها ولم تحفظه نحفظه عند النشر.</p>
          <details className="close-listing">
            <summary>حذف المسودة…</summary>
            <p className="notice">ستُحذف المسودة وصورها وتفاصيل العقار نهائياً، ولا يمكن التراجع عن ذلك.</p>
            <ActionForm action={deleteDraft.bind(null, id, value.version)}>
              <button className="button secondary danger" type="submit">حذف المسودة نهائياً</button>
            </ActionForm>
          </details>
        </section>
      ) : null}

      {/* To read and to buy, after what the listing itself needs (ADR-0183). */}
      {stats?.ok ? <ListingStatsPanel stats={stats.value} /> : null}

      {paymentUnknown ? (
        <section className="panel feature-panel">
          <h2>تمييز الإعلان</h2>
          <p className="form-error" role="alert">تعذر تحميل حالة التمييز وطلبات الدفع الآن. حدّث الصفحة قبل أن ترسل أي مبلغ.</p>
        </section>
      ) : offered && catalog?.ok ? (
        <FeatureListingPanel
          listingId={id}
          catalog={catalog.value}
          featuredUntil={featuredUntil}
          order={latestOrder}
        />
      ) : null}
      {isPublished || paymentUnknown ? null : <FeaturedPaymentStatus closed={value.status === "Closed"} featuredUntil={featuredUntil} order={latestOrder} />}

      {editable && value.status !== "Draft" ? (
        <section className="panel">
          <h2>تعديل الإعلان</h2>
          <EditListingForm listing={value} />
        </section>
      ) : null}

      {property?.ok ? (
        <section className="panel">
          <h2>تفاصيل العقار</h2>
          <EditPropertyForm
            listingId={id}
            propertyId={property.value.propertyId}
            version={property.value.version}
            category={property.value.category}
            initialValues={propertyFormValues(property.value)}
            mapConfig={mapConfig()}
          />
        </section>
      ) : property && property.status !== 404 ? (
        <section className="panel">
          <h2>تفاصيل العقار</h2>
          <p className="form-error" role="alert">تعذر تحميل تفاصيل العقار الآن. حدّث الصفحة بعد قليل.</p>
        </section>
      ) : null}
    </div>
  );
}
