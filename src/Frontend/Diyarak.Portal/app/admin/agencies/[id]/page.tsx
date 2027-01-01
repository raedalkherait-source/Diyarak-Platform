import { ActionForm } from "@/components/ActionForm";
import { AgencyNamesakes } from "@/components/AgencyNamesakes";
import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { assignPackage, moderateAgency, revokePackage } from "../../actions";
import { awaitsApproval, isAgencyId, verificationStatusLabels } from "@/lib/agency";
import {
  freeListingQuota,
  packageState,
  packageStateClasses,
  packageStateLabels,
  type AgencyPackageDetail,
  type ModerationAgency,
} from "@/lib/agencyModeration";
import { governorateLabels, label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";

export const metadata: Metadata = { title: "باقات المكتب", robots: { index: false } };

type Props = { params: Promise<{ id: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium" });

export default async function AgencyPackagesPage({ params }: Props) {
  const { id } = await params;
  if (!isAgencyId(id)) notFound();

  const agency = await managementFetch<ModerationAgency>(`/api/moderation/agencies/${id}`, { allowForbidden: true });
  if (!agency.ok && agency.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }
  if (!agency.ok && agency.status === 404) notFound();

  const packages = await managementFetch<{ items: AgencyPackageDetail[] }>(`/api/moderation/agencies/${id}/packages`, { allowForbidden: true });
  const now = new Date();

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin/agencies">→ كل المكاتب</Link></p>
      {!agency.ok ? (
        <div className="form-error" role="alert">تعذّر تحميل المكتب. حاول مرة أخرى بعد قليل.</div>
      ) : (
        <>
          <h1>{agency.value.name}</h1>
          <p className="notice">
            {label(verificationStatusLabels, agency.value.verificationStatus)} ·{" "}
            {[agency.value.city, label(governorateLabels, agency.value.governorate)].filter(Boolean).join("، ")}
            {agency.value.registrationNumber ? (
              <> · رقم السجل/الترخيص: <bdi className="nowrap" dir="ltr" translate="no">{agency.value.registrationNumber}</bdi></>
            ) : null}
          </p>
          <p className="notice">
            المالك: {agency.value.ownerEmail ? <bdi className="address" dir="ltr" translate="no">{agency.value.ownerEmail}</bdi> : "حساب محذوف"} ·{" "}
            <Link href={`/admin/publishers/${agency.value.ownerUserId}`}>كل ما نشره</Link> ·{" "}
            {agency.value.suspensionReason ? "المكتب موقوف" : awaitsApproval(agency.value) ? (
              <>الاسم <Link href="/admin/agencies/reports">بانتظار الموافقة</Link></>
            ) : (
              <Link href={`/agencies/${agency.value.agencyId}`} target="_blank" rel="noopener noreferrer">الصفحة العامة</Link>
            )}
          </p>
          {agency.value.suspensionReason ? (
            <p className="warning">السبب: {agency.value.suspensionReason} — القرار في <Link href="/admin/agencies/reports">مراجعة المكاتب</Link>.</p>
          ) : (
            <details>
              <summary>إيقاف المكتب…</summary>
              <p className="notice">تختفي صفحته ومشاريعه من الموقع، ويفقد شارة التوثيق. تبقى إعلانات مالكه دون اسم المكتب.</p>
              <ActionForm action={moderateAgency.bind(null, agency.value.agencyId)} className="suspend-form">
                <label className="field">
                  سبب الإيقاف (يظهر للمكتب)
                  <input name="note" required maxLength={500} />
                </label>
                <button className="button secondary danger" type="submit" name="action" value="suspend">إيقاف المكتب</button>
              </ActionForm>
            </details>
          )}

          <AgencyNamesakes agencies={agency.value.namesakes} />

          <section className="panel agency-quota">
            <h2>الحصة الحالية</h2>
            {agency.value.activePackage ? (
              <p>
                <strong>{agency.value.activePackage.listingQuota} إعلان نشط</strong> حتى{" "}
                <time dateTime={agency.value.activePackage.expiresAt}>{dateFormat.format(new Date(agency.value.activePackage.expiresAt))}</time>
              </p>
            ) : (
              <p><strong>الحصة المجانية: {freeListingQuota} إعلانات نشطة</strong></p>
            )}
            <p className="notice">إذا كانت هناك أكثر من باقة سارية، تُطبَّق صاحبة أكبر عدد من الإعلانات، ثم التي تنتهي آخراً.</p>
          </section>

          <section>
            <h2>إضافة باقة</h2>
            <ActionForm action={assignPackage.bind(null, agency.value.agencyId, crypto.randomUUID())} className="panel package-form">
              <label className="field">
                عدد الإعلانات النشطة
                <input name="listingQuota" inputMode="numeric" maxLength={9} required />
              </label>
              <label className="field">
                المدة بالأيام (حتى 365)
                <input name="durationDays" inputMode="numeric" maxLength={3} required defaultValue={30} />
              </label>
              <label className="field">
                ملاحظة (مثلاً رقم الإيصال؛ لا تظهر للمكتب)
                <input name="note" maxLength={500} />
              </label>
              <button className="button" type="submit">إضافة الباقة</button>
            </ActionForm>
          </section>
        </>
      )}

      <section>
        <h2>كل الباقات</h2>
        {!packages.ok ? <div className="form-error" role="alert">تعذّر تحميل الباقات.</div> : null}
        {packages.ok && packages.value.items.length === 0 ? <div className="empty">لم تُضف لهذا المكتب أي باقة.</div> : null}
        {packages.ok && packages.value.items.length > 0 ? (
          <ul className="my-list" role="list">
            {packages.value.items.map((item) => {
              const state = packageState(item, now);
              return (
                <li key={item.packageId} className="panel moderation-item">
                  <div>
                    <p>
                      <span className={`status ${packageStateClasses[state]}`}>{packageStateLabels[state]}</span>{" "}
                      <strong>{item.listingQuota} إعلان</strong>
                    </p>
                    <p className="notice">
                      أُضيفت <time dateTime={item.createdAt}>{dateFormat.format(new Date(item.createdAt))}</time> · تنتهي{" "}
                      <time dateTime={item.expiresAt}>{dateFormat.format(new Date(item.expiresAt))}</time>
                      {item.revokedAt ? <> · أُلغيت <time dateTime={item.revokedAt}>{dateFormat.format(new Date(item.revokedAt))}</time></> : null}
                    </p>
                    {item.note ? <p className="moderation-log-note">{item.note}</p> : null}
                  </div>
                  {state === "active" ? (
                    <ActionForm action={revokePackage.bind(null, id, item.packageId)} className="toolbar">
                      <label>
                        <input type="checkbox" name="confirm" required /> تأكيد الإلغاء
                      </label>
                      <button className="button secondary danger" type="submit">إلغاء الباقة</button>
                    </ActionForm>
                  ) : null}
                </li>
              );
            })}
          </ul>
        ) : null}
      </section>
    </div>
  );
}
