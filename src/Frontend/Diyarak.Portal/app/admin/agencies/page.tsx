import type { Metadata } from "next";
import Link from "next/link";
import { verificationStatusLabels } from "@/lib/agency";
import {
  agencySearchHref,
  agencySearchText,
  freeListingQuota,
  maximumSearchLength,
  type ModerationAgenciesResponse,
  type ModerationAgency,
} from "@/lib/agencyModeration";
import { governorateLabels, label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { moderationLogPage } from "@/lib/moderation";
import { firstParams } from "@/lib/pageParams";

export const metadata: Metadata = { title: "المكاتب والباقات", robots: { index: false } };

type Props = { searchParams: Promise<{ q?: string; page?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium" });

function packageSummary(agency: ModerationAgency): string {
  const active = agency.activePackage;
  return active
    ? `باقة ${active.listingQuota} إعلان حتى ${dateFormat.format(new Date(active.expiresAt))}`
    : `الحصة المجانية (${freeListingQuota} إعلانات)`;
}

export default async function AgencyModerationPage({ searchParams }: Props) {
  const { q, page } = await firstParams(searchParams);
  const typed = (q ?? "").trim().slice(0, maximumSearchLength);
  const current = moderationLogPage(page);
  const params = new URLSearchParams({ page: String(current) });
  const search = agencySearchText(typed);
  if (search) params.set("q", search);
  const result = await managementFetch<ModerationAgenciesResponse>(`/api/moderation/agencies/search?${params.toString()}`, { allowForbidden: true });

  if (!result.ok && result.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>المكاتب والباقات</h1>
      <p className="notice">ابحث عن مكتب باسمه أو برقم هاتف مالكه، ثم افتحه لإضافة باقة أو إلغائها.</p>

      <form className="toolbar agency-search" role="search" action="/admin/agencies">
        <label className="field">
          <span className="sr-only">اسم المكتب أو رقم هاتف المالك</span>
          <input type="search" name="q" defaultValue={typed} maxLength={maximumSearchLength} placeholder="اسم المكتب أو رقم هاتف المالك" />
        </label>
        <button className="button" type="submit">بحث</button>
      </form>

      {!result.ok ? <div className="form-error" role="alert">تعذّر تحميل المكاتب. حاول مرة أخرى بعد قليل.</div> : null}
      {result.ok && result.value.items.length === 0 ? (
        <div className="empty">{typed ? "لا يوجد مكتب يطابق البحث." : "لا توجد مكاتب بعد."}</div>
      ) : null}

      {result.ok && result.value.items.length > 0 ? (
        <ul className="my-list" role="list">
          {result.value.items.map((agency) => (
            <li key={agency.agencyId} className="panel moderation-item">
              <div>
                <h2 className="agency-moderation-name"><Link href={`/admin/agencies/${agency.agencyId}`}>{agency.name}</Link></h2>
                <p className="notice">
                  {label(verificationStatusLabels, agency.verificationStatus)} ·{" "}
                  {[agency.city, label(governorateLabels, agency.governorate)].filter(Boolean).join("، ")}
                </p>
                <p className="notice">
                  المالك:{" "}
                  {agency.ownerPhoneNumber ? <bdi className="nowrap" dir="ltr" translate="no">{agency.ownerPhoneNumber}</bdi> : "حساب محذوف"} ·{" "}
                  {packageSummary(agency)}
                </p>
              </div>
            </li>
          ))}
        </ul>
      ) : null}

      {result.ok ? (
        <nav className="pagination" aria-label="الصفحات">
          {current > 1 ? <Link className="button secondary" href={agencySearchHref(typed, current - 1)}>→ السابق</Link> : null}
          {result.value.hasMore ? <Link className="button secondary" href={agencySearchHref(typed, current + 1)}>التالي ←</Link> : null}
        </nav>
      ) : null}
    </div>
  );
}
