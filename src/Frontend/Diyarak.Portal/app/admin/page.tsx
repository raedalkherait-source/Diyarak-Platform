import { ActionForm } from "@/components/ActionForm";
import { ListingChangesPanel } from "@/components/ListingChangesPanel";
import { AgencyNamesakes } from "@/components/AgencyNamesakes";
import type { Metadata } from "next";
import Link from "next/link";
import { decideAgency, decidePayment, moderate } from "./actions";
import type { PaymentOrderView } from "@/components/FeatureListingPanel";
import type { AgencyNamesake, OwnerAgency } from "@/lib/agency";
import { formatAmount, formatDays, formatPrice } from "@/lib/format";
import { label, paymentMethodLabels } from "@/lib/labels";
import { awaitingReviewCount, moderationListingHref, type ListingChanges, type ModerationListing, type ModerationReport } from "@/lib/listingModeration";
import { managementFetch } from "@/lib/managementApi";
import type { StoppedPublishers } from "@/lib/publishers";
import { reportReasonLabels } from "@/lib/moderation";
import { recentPageErrors, timesText } from "@/lib/pageErrors";
import { reportedCountText } from "@/lib/reviewReports";
import { listingStatusLabels } from "@/lib/status";
import { unusualPricesShown } from "@/lib/unusualPrices";
import { systemHealthyText, systemProblemTexts, type SystemStatus } from "@/lib/systemStatus";

export const metadata: Metadata = { title: "المراجعة", robots: { index: false } };

interface QueueItem {
  listing: ModerationListing;
  openReports: ModerationReport[];
}

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

export default async function AdminPage() {
  // Independent calls, made at once (ADR-0105). Everyone but moderators gets 403 from each.
  const [queue, suspended, agencies, payments, reportedReviews, waitingProjects, waitingContractors, waitingAgencies, access, pending, changed, messages, system, prices, stopped] = await Promise.all([
    managementFetch<{ items: QueueItem[] }>("/api/moderation/queue", { allowForbidden: true }),
    managementFetch<{ items: ModerationListing[] }>("/api/moderation/suspended", { allowForbidden: true }),
    managementFetch<{ items: OwnerAgency[]; namesakes: Record<string, AgencyNamesake[]> }>("/api/moderation/agencies", { allowForbidden: true }),
    managementFetch<{ items: PaymentOrderView[] }>("/api/moderation/payments", { allowForbidden: true }),
    managementFetch<{ items: unknown[]; hasMore: boolean }>("/api/moderation/reviews/reported", { allowForbidden: true }),
    managementFetch<{ items: unknown[]; hasMore: boolean }>("/api/moderation/projects?show=waiting&page=1", { allowForbidden: true }),
    managementFetch<{ items: unknown[]; hasMore: boolean }>("/api/moderation/contractors?show=waiting&page=1", { allowForbidden: true }),
    managementFetch<{ items: unknown[]; hasMore: boolean }>("/api/moderation/agency-reports?show=waiting&page=1", { allowForbidden: true }),
    managementFetch<{ administrator: boolean }>("/api/moderation/access", { allowForbidden: true }),
    managementFetch<{ items: ModerationListing[]; withStoppedPhotos: string[]; withPhotosTakenDown: string[] }>("/api/moderation/pending", { allowForbidden: true }),
    managementFetch<{ items: { listing: ModerationListing; changes: ListingChanges }[]; withStoppedPhotos: string[]; withPhotosTakenDown: string[] }>("/api/moderation/changed", { allowForbidden: true }),
    managementFetch<{ items: unknown[]; hasMore: boolean }>("/api/moderation/messages", { allowForbidden: true }),
    managementFetch<SystemStatus>("/api/moderation/system", { allowForbidden: true }),
    managementFetch<{ items: unknown[] }>("/api/moderation/unusual-prices", { allowForbidden: true }),
    managementFetch<StoppedPublishers>("/api/moderation/publishers/stopped", { allowForbidden: true }),
  ]);

  if (!queue.ok && queue.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  const reusedNumbers = stopped.ok ? new Set(stopped.value.reusedNumbers.map((item) => item.userId)).size : 0;
  const pendingAgencies = agencies.ok ? agencies.value.items : [];
  const pendingListings = pending.ok ? pending.value.items : [];
  const withStoppedPhotos = new Set(pending.ok ? pending.value.withStoppedPhotos : []);
  const withPhotosTakenDown = new Set(pending.ok ? pending.value.withPhotosTakenDown : []);
  const changedWithStoppedPhotos = new Set(changed.ok ? changed.value.withStoppedPhotos : []);
  const changedWithPhotosTakenDown = new Set(changed.ok ? changed.value.withPhotosTakenDown : []);
  const changedListings = changed.ok ? changed.value.items : [];
  const pendingPayments = payments.ok ? payments.value.items : [];
  const items = queue.ok ? queue.value.items : [];
  const suspendedItems = suspended.ok ? suspended.value.items : [];
  const pageErrors = queue.ok ? recentPageErrors() : [];
  const awaitingReview = awaitingReviewCount(suspendedItems);
  // An empty section would say that nobody waits (ADR-0201).
  const notLoaded = [
    { name: "إعلانات قبل النشر", answer: pending },
    { name: "إعلانات تغيّرت بعد النشر", answer: changed },
    { name: "المدفوعات", answer: payments },
    { name: "الرسائل", answer: messages },
    { name: "توثيق المكاتب", answer: agencies },
    { name: "البلاغات", answer: queue },
    { name: "الإعلانات الموقوفة", answer: suspended },
    { name: "بلاغات التقييمات", answer: reportedReviews },
    { name: "المشاريع", answer: waitingProjects },
    { name: "المقاولون", answer: waitingContractors },
    { name: "مراجعة المكاتب", answer: waitingAgencies },
    { name: "الحسابات الموقوفة", answer: stopped },
  ].filter(({ answer }) => !answer.ok);
  const waiting = [
    { id: "pending", name: "إعلانات قبل النشر", count: pendingListings.length },
    { id: "payments", name: "مدفوعات", count: pendingPayments.length },
    { id: "agencies", name: "توثيق مكاتب", count: pendingAgencies.length },
    { id: "reports", name: "بلاغات", count: items.length },
    { id: "suspended", name: "طلبات مراجعة", count: awaitingReview },
    { id: "changed", name: "تعديلات بعد النشر", count: changedListings.length },
  ].filter(({ count }) => count > 0);

  return (
    <div className="container section narrow">
      <h1>مراجعة الإعلانات</h1>
      {system.ok && system.value.problems.length > 0 ? (
        <div className="form-error system-problems" role="alert">
          <strong>مشكلة تحتاج إلى حل. أبلغ من يدير الموقع:</strong>
          <ul>{systemProblemTexts(system.value).map((text) => <li key={text}>{text}</li>)}</ul>
        </div>
      ) : null}
      {notLoaded.length > 0 ? (
        <p className="form-error" role="alert">تعذّر تحميل: {notLoaded.map(({ name }) => name).join("، ")}. قد يكون فيها ما ينتظر قرارك. حدّث الصفحة بعد قليل.</p>
      ) : null}
      {pageErrors.length > 0 ? (
        <details className="warning system-problems">
          <summary>صفحات تعطلت عند زوار خلال آخر 24 ساعة ({pageErrors.length})</summary>
          <p>إن تكرر العطل فأرسل هذه الأسطر إلى مطوّر الموقع. لا نحفظ شيئاً عن الزائر.</p>
          <ul>
            {pageErrors.slice(0, 20).map(({ page, browser, count }) => (
              <li key={`${page} ${browser}`}>
                <bdi dir="ltr" translate="no">{page}</bdi> — <bdi translate="no">{browser}</bdi> — {timesText(count)}
              </li>
            ))}
          </ul>
        </details>
      ) : null}
      <nav className="toolbar admin-nav" aria-label="صفحات المراجعة">
        <Link className="chip" href="/admin/log">سجل المراجعة</Link>
        <Link className="chip" href="/admin/reviews">
          التقييمات
          {reportedReviews.ok && reportedReviews.value.items.length > 0 ? (
            <strong> · {reportedCountText(reportedReviews.value.items.length, reportedReviews.value.hasMore)}</strong>
          ) : null}
        </Link>
        <Link className="chip" href="/admin/projects">
          المشاريع
          {waitingProjects.ok && waitingProjects.value.items.length > 0 ? (
            <strong> · تنتظر قرارك: {waitingProjects.value.items.length}{waitingProjects.value.hasMore ? "+" : ""}</strong>
          ) : null}
        </Link>
        <Link className="chip" href="/admin/contractors">
          المقاولون
          {waitingContractors.ok && waitingContractors.value.items.length > 0 ? (
            <strong> · تنتظر قرارك: {waitingContractors.value.items.length}{waitingContractors.value.hasMore ? "+" : ""}</strong>
          ) : null}
        </Link>
        <Link className="chip" href="/admin/agencies/reports">
          مراجعة المكاتب
          {waitingAgencies.ok && waitingAgencies.value.items.length > 0 ? (
            <strong> · تنتظر قرارك: {waitingAgencies.value.items.length}{waitingAgencies.value.hasMore ? "+" : ""}</strong>
          ) : null}
        </Link>
        <Link className="chip" href="/admin/messages">
          الرسائل
          {messages.ok && messages.value.items.length > 0 ? (
            <strong> · تنتظر الرد: {messages.value.items.length}{messages.value.hasMore ? "+" : ""}</strong>
          ) : null}
        </Link>
        <Link className="chip" href="/admin/prices">
          أسعار غير معتادة
          {/* Nobody asked for these, so they are not among what waits for a decision (ADR-0273). */}
          {prices.ok && prices.value.items.length > 0 ? <strong> · للنظر فيها: {prices.value.items.length}{prices.value.items.length >= unusualPricesShown ? "+" : ""}</strong> : null}
        </Link>
        <Link className="chip" href="/admin/agencies">المكاتب والباقات</Link>
        <Link className="chip" href="/admin/publishers">
          حسابات أوقف نشرها
          {/* Whoever was stopped may be back with another address (ADR-0311). */}
          {reusedNumbers > 0 ? <strong> · للنظر فيها: {reusedNumbers}</strong> : null}
        </Link>
        {access.ok && access.value.administrator ? <><Link className="chip" href="/admin/moderators">المشرفون</Link><Link className="chip" href="/admin/transfers">نقل الحسابات</Link></> : null}
      </nav>
      {/* The queues follow each other, so the last ones are far down (ADR-0185). */}
      {waiting.length > 0 ? (
        <nav className="toolbar admin-nav" aria-label="ما ينتظر قرارك">
          <strong>ينتظر قرارك:</strong>
          {waiting.map(({ id, name, count }) => <a key={id} className="chip" href={`#${id}`}>{name} ({count})</a>)}
        </nav>
      ) : null}
      {system.ok && system.value.problems.length === 0 ? <p className="notice">{systemHealthyText(system.value)}</p> : null}

      {pendingListings.length > 0 ? (
        <section>
          <h2 id="pending">إعلانات بانتظار الموافقة قبل النشر ({pendingListings.length})</h2>
          <p className="notice">الأقدم أولاً. افتح الإعلان لترى صوره وتفاصيل العقار قبل القرار.</p>
          <ul className="my-list" role="list">
            {pendingListings.map((listing) => (
              <li key={listing.listingId} className="panel moderation-item">
                <div>
                  <h3><Link href={moderationListingHref(listing.listingId)}>{listing.headline ?? "بدون عنوان"}</Link></h3>
                  <p className="notice">
                    {listing.price ? `${formatPrice(listing.price)} · ` : ""}
                    {listing.reviewRequestedAt ? (
                      <>أُرسل <time dateTime={listing.reviewRequestedAt}>{dateFormat.format(new Date(listing.reviewRequestedAt))}</time></>
                    ) : null}
                  </p>
                  {withPhotosTakenDown.has(listing.listingId) ? <p className="warning">فيه صور إعلان أوقفته الإدارة للمعلن نفسه. افتحه قبل أن تقرر.</p> : null}
                  {withStoppedPhotos.has(listing.listingId) ? <p className="warning">فيه صور كانت عند حساب موقوف. افتحه قبل أن تقرر.</p> : null}
                </div>
                <div className="moderation-actions">
                  <ActionForm action={moderate.bind(null, listing.listingId)}>
                    <input type="hidden" name="action" value="approve" />
                    <button className="button" type="submit">موافقة ونشر</button>
                  </ActionForm>
                  <ActionForm action={moderate.bind(null, listing.listingId)} className="suspend-form">
                    <input type="hidden" name="action" value="reject" />
                    <label className="field">
                      سبب الرفض (يظهر للمعلن)
                      <input name="note" required maxLength={500} />
                    </label>
                    <button className="button secondary" type="submit">رفض النشر</button>
                  </ActionForm>
                </div>
              </li>
            ))}
          </ul>
        </section>
      ) : null}

      <section>
        <h2 id="payments">مدفوعات بانتظار التأكيد{payments.ok ? ` (${pendingPayments.length})` : null}</h2>
        {payments.ok && pendingPayments.length === 0 ? <div className="empty">لا توجد مدفوعات بانتظار التأكيد.</div> : null}
        {pendingPayments.length > 0 ? (
          <ul className="my-list" role="list">
            {pendingPayments.map((order) => (
              <li key={order.orderId} className="panel moderation-item">
                <div>
                  <h3>{order.listingStatus ? <Link href={moderationListingHref(order.listingId)}>تمييز {formatDays(order.days)}</Link> : <>تمييز {formatDays(order.days)}</>}</h3>
                  <p className="notice">
                    {formatAmount(order.amount, order.currency)} · {label(paymentMethodLabels, order.method)} · رقم العملية <strong dir="ltr" translate="no">{order.reference}</strong> ·{" "}
                    <time dateTime={order.createdAt}>{dateFormat.format(new Date(order.createdAt))}</time>
                  </p>
                  {/* Paid days would pass unseen, so the API refuses to start them (ADR-0115). */}
                  {order.listingStatus === "Published" ? null : (
                    <p className="notice">
                      {order.listingStatus && order.listingStatus !== "Closed"
                        ? `الإعلان «${label(listingStatusLabels, order.listingStatus)}» ولا يراه الزوار. يمكنك تأكيد الدفعة بعد عودته، حتى لا تضيع أيام التمييز.`
                        : "انتهى هذا الإعلان، فلن يبدأ التمييز. ارفض الطلب واكتب للمعلن ما سيحدث للمبلغ."}
                    </p>
                  )}
                </div>
                {/* Two forms, so that Enter in the reason cannot press the other button (ADR-0141). */}
                <div className="moderation-actions">
                  {order.listingStatus === "Published" ? (
                    <ActionForm action={decidePayment.bind(null, order.orderId)}>
                      <input type="hidden" name="decision" value="confirm" />
                      <button className="button" type="submit">وصل المبلغ — تفعيل</button>
                    </ActionForm>
                  ) : null}
                  <ActionForm action={decidePayment.bind(null, order.orderId)} className="suspend-form">
                    <input type="hidden" name="decision" value="reject" />
                    <label className="field">
                      سبب الرفض (يظهر للمعلن)
                      <input name="note" required maxLength={300} />
                    </label>
                    <button className="button secondary" type="submit">رفض</button>
                  </ActionForm>
                </div>
              </li>
            ))}
          </ul>
        ) : null}
      </section>

      <section>
        <h2 id="agencies">طلبات توثيق المكاتب{agencies.ok ? ` (${pendingAgencies.length})` : null}</h2>
        {agencies.ok && pendingAgencies.length === 0 ? <div className="empty">لا توجد طلبات توثيق.</div> : null}
        {pendingAgencies.length > 0 ? (
          <ul className="my-list" role="list">
            {pendingAgencies.map((agency) => (
              <li key={agency.agencyId} className="panel moderation-item">
                <div>
                  <h3><Link href={`/agencies/${agency.agencyId}`} target="_blank" rel="noopener noreferrer">{agency.name}</Link></h3>
                  <p className="notice">{agency.city} · رقم السجل/الترخيص: <strong dir="ltr" translate="no">{agency.registrationNumber}</strong> · <Link href={`/admin/agencies/${agency.agencyId}`}>الباقات</Link></p>
                  <AgencyNamesakes agencies={agencies.ok ? agencies.value.namesakes[agency.agencyId] : null} />
                </div>
                <div className="moderation-actions">
                  <ActionForm action={decideAgency.bind(null, agency.agencyId)}>
                    <input type="hidden" name="decision" value="verify" />
                    <button className="button" type="submit">توثيق</button>
                  </ActionForm>
                  <ActionForm action={decideAgency.bind(null, agency.agencyId)} className="suspend-form">
                    <input type="hidden" name="decision" value="reject" />
                    <label className="field">
                      سبب الرفض (يظهر للمكتب)
                      <input name="note" required maxLength={500} />
                    </label>
                    <button className="button secondary" type="submit">رفض</button>
                  </ActionForm>
                </div>
              </li>
            ))}
          </ul>
        ) : null}
      </section>

      <section>
        <h2 id="reports">البلاغات المفتوحة{queue.ok ? ` (${items.length})` : null}</h2>
        {queue.ok && items.length === 0 ? <div className="empty">لا توجد بلاغات بانتظار المراجعة.</div> : null}
        {items.length > 0 ? (
          <ul className="my-list" role="list">
            {items.map(({ listing, openReports }) => (
              <li key={listing.listingId} className="panel moderation-item">
                <div>
                  <span className={`status status-${listing.status.toLowerCase()}`}>{label(listingStatusLabels, listing.status)}</span>
                  <h3><Link href={moderationListingHref(listing.listingId)}>{listing.headline ?? "بدون عنوان"}</Link></h3>
                  <p className="notice">{listing.price ? formatPrice(listing.price) : ""}</p>
                  <ul className="report-list" role="list">
                    {openReports.map((report) => (
                      <li key={report.reportId}>
                        <strong>{label(reportReasonLabels, report.reason)}</strong>
                        <span className="notice"> · <time dateTime={report.createdAt}>{dateFormat.format(new Date(report.createdAt))}</time></span>
                        {report.comment ? <p>{report.comment}</p> : null}
                      </li>
                    ))}
                  </ul>
                </div>
                <div className="moderation-actions">
                  {listing.status === "Published" || listing.status === "Paused" ? (
                    <ActionForm action={moderate.bind(null, listing.listingId)} className="suspend-form">
                      <input type="hidden" name="action" value="suspend" />
                      <label className="field">
                        سبب الإيقاف (يظهر للمعلن)
                        <input name="note" required maxLength={500} />
                      </label>
                      <button className="button" type="submit">إيقاف الإعلان</button>
                    </ActionForm>
                  ) : null}
                  <ActionForm action={moderate.bind(null, listing.listingId)}>
                    <input type="hidden" name="action" value="dismiss-reports" />
                    <button className="button secondary" type="submit">رفض البلاغات</button>
                  </ActionForm>
                </div>
              </li>
            ))}
          </ul>
        ) : null}
      </section>

      <section className="section">
        <h2 id="suspended">الإعلانات الموقوفة{suspended.ok ? ` (${suspendedItems.length})` : null}</h2>
        {awaitingReview > 0 ? (
          <p className="notice">{awaitingReview} منها بانتظار المراجعة بطلب من المعلن، وتظهر أولاً بترتيب الطلب.</p>
        ) : null}
        {suspended.ok && suspendedItems.length === 0 ? <div className="empty">لا توجد إعلانات موقوفة.</div> : null}
        {suspendedItems.length > 0 ? (
          <ul className="my-list" role="list">
            {suspendedItems.map((listing) => (
              <li key={listing.listingId} className="panel my-item">
                <div>
                  {listing.reviewRequestedAt ? (
                    <span className="status status-review">
                      طلب المعلن المراجعة · <time dateTime={listing.reviewRequestedAt}>{dateFormat.format(new Date(listing.reviewRequestedAt))}</time>
                    </span>
                  ) : null}
                  <h3><Link href={moderationListingHref(listing.listingId)}>{listing.headline ?? "بدون عنوان"}</Link></h3>
                  <p className="notice">السبب: {listing.moderationNote}</p>
                  <p className="notice">
                    {listing.reviewRequestedAt
                      ? "يقول المعلن إنه صحّح المشكلة. افتح الإعلان وتحقق، ثم أعد نشره أو أبقِه موقوفاً بملاحظة جديدة."
                      : "راجع الإعلان بعد تعديل المعلن قبل إعادة نشره."}
                  </p>
                </div>
                <ActionForm action={moderate.bind(null, listing.listingId)}>
                  <input type="hidden" name="action" value="reinstate" />
                  <button className="button secondary" type="submit">إعادة النشر</button>
                </ActionForm>
              </li>
            ))}
          </ul>
        ) : null}
      </section>

      {changedListings.length > 0 ? (
        <section>
          <h2 id="changed">إعلانات تغيّرت بعد النشر ({changedListings.length})</h2>
          <p className="notice">الأقدم أولاً. تبقى منشورة ما لم توقفها. افتح الإعلان لترى صوره وتفاصيله أو لتوقفه.</p>
          <ul className="my-list" role="list">
            {changedListings.map(({ listing, changes }) => (
              <li key={listing.listingId} className="panel">
                <h3><Link href={moderationListingHref(listing.listingId)}>{listing.headline ?? "بدون عنوان"}</Link></h3>
                {changedWithPhotosTakenDown.has(listing.listingId) ? <p className="warning">فيه صور إعلان أوقفته الإدارة للمعلن نفسه. افتحه قبل أن تقرر.</p> : null}
                {changedWithStoppedPhotos.has(listing.listingId) ? <p className="warning">فيه صور كانت عند حساب موقوف. افتحه قبل أن تقرر.</p> : null}
                <ListingChangesPanel listingId={listing.listingId} changes={changes} />
              </li>
            ))}
          </ul>
        </section>
      ) : null}
    </div>
  );
}
