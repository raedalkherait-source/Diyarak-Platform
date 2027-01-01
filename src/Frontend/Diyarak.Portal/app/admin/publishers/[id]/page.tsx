import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { allowPublishing, clearNumber, restorePublishing, stopPublishing } from "../actions";
import { ActionForm } from "@/components/ActionForm";
import { ReviewSummary } from "@/components/ReviewSummary";
import { isListingId } from "@/lib/contact";
import { label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { firstParams } from "@/lib/pageParams";
import { listingCountsText, publisherPageState, takenDown, type Publisher } from "@/lib/publishers";
import { listingStatusLabels } from "@/lib/status";

export const metadata: Metadata = { title: "ما نشره الحساب", robots: { index: false } };

type Props = { params: Promise<{ id: string }>; searchParams: Promise<{ result?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short", timeZone: "Asia/Damascus" });

/** Everything one account has published, and the decision to stop it (ADR-0310). */
export default async function PublisherModerationPage({ params, searchParams }: Props) {
  const { id } = await params;
  if (!isListingId(id)) notFound();

  const [{ result }, publisher] = await Promise.all([
    firstParams(searchParams),
    managementFetch<Publisher>(`/api/moderation/publishers/${id}`, { allowForbidden: true }),
  ]);
  if (!publisher.ok && publisher.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }
  if (!publisher.ok && publisher.status === 404) notFound();

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>ما نشره الحساب</h1>
      {publisher.ok ? <PublisherDetails publisher={publisher.value} result={result} /> : (
        <div className="form-error" role="alert">تعذّر تحميل الحساب. حاول مرة أخرى بعد قليل.</div>
      )}
    </div>
  );
}

function PublisherDetails({ publisher, result }: { publisher: Publisher; result?: string }) {
  const { agency, contractor, listings, listingCounts, stop, restorable, sameNumber, reviews, latestReviews } = publisher;
  const total = Object.values(listingCounts).reduce((sum, count) => sum + count, 0);
  const effects = takenDown(publisher);

  return (
    <>
      <p className="notice">
        <bdi className="address" dir="ltr" translate="no">{publisher.email}</bdi> · فُتح الحساب{" "}
        <time dateTime={publisher.createdAt}>{dateFormat.format(new Date(publisher.createdAt))}</time>
      </p>

      {/* Only while it is true: the address of the page keeps the answer of an earlier press. */}
      {result === "stop" && stop ? <p className="success" role="status" data-answer>أُوقف النشر من الحساب، واختفى ما كان ظاهراً منه. ستصل صاحبه رسالة واحدة بالسبب.</p> : null}
      {result === "allow" && !stop ? <p className="success" role="status" data-answer>يستطيع الحساب النشر من جديد. ما أُوقف يبقى موقوفاً حتى تعيده واحداً واحداً.</p> : null}
      {result === "restore" && !stop ? (
        <p className="success" role="status" data-answer>
          يستطيع الحساب النشر من جديد، وعادت إعلاناته كما كانت قبل الإيقاف. ما تغيّر بعده يبقى موقوفاً حتى تنظر فيه.
          {agency?.isSuspended || contractor?.isSuspended ? " وأعد المكتب أو ملف المقاول من الروابط أدناه." : ""}
        </p>
      ) : null}

      {result === "clear-number" && sameNumber.length === 0 && !stop ? <p className="success" role="status" data-answer>سُجّل أنه شخص آخر. ينشر من الآن كغيره، وما ينتظر الموافقة يبقى منتظراً قرارك.</p> : null}

      {sameNumber.length > 0 ? (
        <section className="panel moderation-actions">
          <h2>رقمه رقم حساب موقوف</h2>
          <p>قد يكون الشخص نفسه عاد ببريد آخر، وقد يكون قريباً له أو من اشترى الرقم بعده. ما ينشره ينتظر الموافقة حتى تقرر.</p>
          <ul>
            {sameNumber.map((item) => (
              <li key={item.userId}>
                <Link href={`/admin/publishers/${item.userId}`}><bdi className="address" dir="ltr" translate="no">{item.email ?? "—"}</bdi></Link> · السبب: {item.reason}
              </li>
            ))}
          </ul>
          <p className="notice">إن كان الشخص نفسه فأوقف النشر أدناه.</p>
          <ActionForm action={clearNumber.bind(null, publisher.userId)}>
            <button className="button secondary" type="submit">هذا شخص آخر</button>
          </ActionForm>
        </section>
      ) : null}

      <section className="panel moderation-actions">
        <h2>النشر من الحساب</h2>
        {stop ? (
          <>
            <p><strong>موقوف</strong> منذ <time dateTime={stop.stoppedAt}>{dateFormat.format(new Date(stop.stoppedAt))}</time></p>
            <p>السبب: {stop.reason}</p>
            {reviews > 0 ? <p className="notice">كتب تقييمات عددها {reviews}. لا تظهر الآن، وتعود إذا سمحت له بالنشر.</p> : null}
            <ActionForm action={allowPublishing.bind(null, publisher.userId)}>
              <button className="button" type="submit">السماح بالنشر من جديد</button>
            </ActionForm>
            {restorable > 0 ? (
              <>
                <p>
                  إن كان الإيقاف خطأً، فأعد معه الإعلانات التي أخفاها، وعددها {restorable}: يعود المنشور منشوراً والمتوقف مؤقتاً متوقفاً، ويعود
                  ما فات من وقت التمييز المدفوع. لا يشمل ذلك ما عُدّل بعد الإيقاف ولا ما أُوقف قبله.
                </p>
                <ActionForm action={restorePublishing.bind(null, publisher.userId)}>
                  <button className="button secondary" type="submit">كان الإيقاف خطأً: السماح وإعادة الإعلانات</button>
                </ActionForm>
              </>
            ) : null}
          </>
        ) : publisher.isModerator ? (
          <p className="notice">هذا حساب مشرف، فلا يمكن إيقافه.</p>
        ) : (
          <>
            <p>للاحتيال أو المخالفة المتكررة. لا يستطيع صاحب الحساب بعدها نشر أي شيء، ويبقى دخوله إلى حسابه ممكناً.</p>
            {effects.length > 0 ? <ul>{effects.map((effect) => <li key={effect}>{effect}</li>)}</ul> : <p className="notice">لا يظهر منه للزوار شيء الآن.</p>}
            <ActionForm action={stopPublishing.bind(null, publisher.userId)} className="suspend-form">
              <label className="field">
                السبب (يظهر لصاحب الحساب)
                <input name="note" required maxLength={500} />
              </label>
              <button className="button secondary danger" type="submit">إيقاف النشر وإخفاء كل ما سبق</button>
            </ActionForm>
          </>
        )}
      </section>

      {agency || contractor ? (
        <section className="panel">
          <h2>المكتب وملف المقاول</h2>
          <ul>
            {agency ? <li>المكتب: <Link href={`/admin/agencies/${agency.id}`}>{agency.name}</Link> · {publisherPageState(agency)}</li> : null}
            {contractor ? (
              <li>
                المقاول: {contractor.isVisible ? <Link href={`/contractors/${contractor.id}`} target="_blank" rel="noopener noreferrer">{contractor.name}</Link> : contractor.name} · {publisherPageState(contractor)}
              </li>
            ) : null}
          </ul>
        </section>
      ) : null}

      <section className="panel">
        <h2>الإعلانات ({total})</h2>
        {total > 0 ? <p className="notice">{listingCountsText(listingCounts)}</p> : <p className="notice">لا توجد إعلانات.</p>}
        {listings.length < total ? <p className="notice">هذه أحدث {listings.length}.</p> : null}
        {listings.length > 0 ? (
          <ul className="report-list" role="list">
            {listings.map((listing) => (
              <li key={listing.listingId}>
                <Link href={`/admin/listings/${listing.listingId}`}>{listing.headline ?? "بدون عنوان"}</Link>
                <span className="notice"> · {label(listingStatusLabels, listing.status)}</span>
              </li>
            ))}
          </ul>
        ) : null}
      </section>

      {reviews > 0 ? (
        <section className="panel">
          <h2>التقييمات التي كتبها ({reviews})</h2>
          <p className="notice">
            {latestReviews.length < reviews ? `هذه أحدث ${latestReviews.length}. ` : ""}تُحذف واحداً واحداً في <Link href="/admin/reviews">مراجعة التقييمات</Link>.
          </p>
          <ul className="report-list" role="list">
            {latestReviews.map((review) => <li key={review.reviewId}><ReviewSummary review={review} /></li>)}
          </ul>
        </section>
      ) : null}
    </>
  );
}
