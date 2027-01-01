import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";

type Reply = { ok: true; value: unknown } | { ok: false; status: number; code: string | null };

const calls: string[] = [];
let inFlight = 0;
let mostInFlight = 0;
const replies = new Map<string, Reply>();

vi.mock("@/lib/managementApi", () => ({
  managementFetch: async (path: string) => {
    calls.push(path);
    inFlight++;
    mostInFlight = Math.max(mostInFlight, inFlight);
    await new Promise((resolve) => setTimeout(resolve, 20));
    inFlight--;
    return replies.get(path) ?? { ok: true, value: { items: [], hasMore: false } };
  },
}));
vi.mock("@/app/admin/actions", () => ({ decideAgency: async () => {}, decidePayment: async () => {}, moderate: async () => {}, acceptChanges: async () => {} }));

const { default: AdminPage } = await import("@/app/admin/page");

const healthy = {
  problems: [] as string[],
  databaseBackupAt: "2026-12-25T01:00:00Z",
  outsideCopyAt: null as string | null,
  updatedAt: null as string | null,
  monitoredAt: null as string | null,
  failingWork: [] as { name: string; failures: number; since: string }[],
  photoBackupAt: "2026-12-25T01:00:00Z",
  freeBytes: 40 * 1024 ** 3,
  totalBytes: 80 * 1024 ** 3,
  stuckPhotoFiles: 0,
  failedCodeEmails: 0,
  unusedCodeEmails: 0,
  unusedNewAddressCodes: 0,
  sentEmails: 0,
  dailyEmailLimit: 0,
  sentEmailsLastHour: 0,
  hourlyEmailLimit: 0,
  unusedNewAddressCodesLastHour: 0,
};

async function render(): Promise<string> {
  return renderToStaticMarkup(await AdminPage());
}

beforeEach(() => {
  calls.length = 0;
  inFlight = 0;
  mostInFlight = 0;
  replies.clear();
  replies.set("/api/moderation/system", { ok: true, value: healthy });
  replies.set("/api/moderation/publishers/stopped", { ok: true, value: { items: [], reusedNumbers: [] } });
});

describe("the review panel", () => {
  it("makes its fifteen API calls at once", async () => {
    replies.set("/api/moderation/access", { ok: true, value: { administrator: false } });

    await render();

    expect(calls).toHaveLength(15);
    expect(mostInFlight).toBe(15);
  });

  it("does not say that nothing waits when a list could not be loaded (ADR-0201)", async () => {
    const failed: Reply = { ok: false, status: 503, code: null };
    expect(await render()).not.toContain("تعذّر تحميل:");
    replies.set("/api/moderation/payments", failed);
    replies.set("/api/moderation/queue", failed);
    replies.set("/api/moderation/projects?show=waiting&page=1", failed);

    const html = await render();
    expect(html).toContain("تعذّر تحميل: المدفوعات، البلاغات، المشاريع.");
    for (const text of ["لا توجد مدفوعات", "لا توجد بلاغات", "مدفوعات بانتظار التأكيد (0)"]) expect(html).not.toContain(text);
    expect(html).toContain("لا توجد طلبات توثيق.");
    expect(html).toContain("طلبات توثيق المكاتب (0)");
  });

  it("shows problems on the server first, and one quiet line when there are none (ADR-0119)", async () => {
    const well = await render();
    expect(well).toContain("الخادم سليم: آخر نسخة احتياطية");
    expect(well).toContain("40 غيغابايت حرة من 80");
    expect(well).not.toContain('role="alert"');
    expect(well).not.toContain("خارج الخادم");

    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, outsideCopyAt: "2026-12-24T01:00:00Z" } });
    expect(await render()).toMatch(/وآخر نسخة خارج الخادم 24/);
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, updatedAt: "2026-12-20T01:00:00Z" } });
    expect(await render()).toMatch(/وآخر تحديث 20/);
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, problems: ["UpdateLate"], updatedAt: "2026-11-10T01:00:00Z" } });
    expect(await render()).toMatch(/لم تُحدَّث المنصة منذ 10[^<]*bash deploy\/update\.sh/);
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, backupTestedAt: "2026-12-22T01:00:00Z" } });
    expect(await render()).toMatch(/وآخر تجربة ناجحة لاستعادتها 22/);
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, problems: ["BackupUntested"], backupTestedAt: "2026-12-10T01:00:00Z" } });
    expect(await render()).toMatch(/لم تنجح تجربة استعادة النسخة الاحتياطية منذ 10[^<]*القسم 6/);
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, problems: ["BackupUntested"], backupTestedAt: null } });
    expect(await render()).toContain("لم تنجح أي تجربة لاستعادة النسخة الاحتياطية بعد، فقد");
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, monitoredAt: "2026-12-25T00:52:00Z" } });
    expect(await render()).toMatch(/وآخر فحص من خارج الخادم 25[^<]*3:52/);
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, problems: ["SiteMonitorStopped"], monitoredAt: "2026-12-20T00:52:00Z" } });
    expect(await render()).toMatch(/توقف فحص الموقع من خارج الخادم، وآخر فحص كان 20[^<]*Site monitor/);
    replies.set("/api/moderation/system", {
      ok: true,
      value: {
        ...healthy,
        problems: ["BackgroundWorkFailing"],
        failingWork: [
          { name: "SignInDataCleanup", failures: 3, since: "2026-12-25T01:00:00Z" },
          { name: "SavedSearchAlerts", failures: 12, since: "2026-12-25T02:00:00Z" },
          { name: "Later", failures: 4, since: "2026-12-25T03:00:00Z" },
        ],
      },
    });
    expect(await render()).toMatch(
      /تتعطل أعمال تجري في الخلفية: حذف رموز الدخول والجلسات القديمة \(فشل التشغيل 3 مرات متتالية منذ 25[^<]*4:00[^<]*\)، وتنبيهات عمليات البحث المحفوظة \(فشل التشغيل 12 مرة متتالية[^<]*\)، وLater \(فشل التشغيل 4 مرات/,
    );
    replies.set("/api/moderation/system", {
      ok: true,
      value: { ...healthy, problems: ["BackgroundWorkFailing"], failingWork: [{ name: "PhotoFileCleanup", failures: 3, since: "2026-12-25T01:00:00Z" }] },
    });
    const one = await render();
    expect(one).toContain("يتعطل عمل يجري في الخلفية: حذف ملفات الصور المحذوفة (فشل التشغيل 3 مرات متتالية منذ");
    expect(one).toContain("بعد أول تشغيل ناجح له.");
    // An API older than ADR-0306, as for a moment in an update.
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, failingWork: undefined, problems: ["UpdateLate"] } });
    expect(await render()).toContain("لم تُحدَّث المنصة منذ");
    replies.set("/api/moderation/system", { ok: true, value: { ...healthy, problems: ["OutsideCopyLate", "OutsideCopyMissing"], outsideCopyAt: "2026-12-24T01:00:00Z" } });
    expect(await render()).toMatch(/لا تصل إلى خارج الخادم\. آخر نسخة وصلت: 24.*لم تصل أي نسخة احتياطية إلى المكان/s);

    replies.set("/api/moderation/system", {
      ok: true,
      value: { ...healthy, problems: ["DatabaseBackupLate", "PhotoBackupMissing", "DiskAlmostFull", "PhotoFilesStuck", "Later"], photoBackupAt: null, freeBytes: 1.5 * 1024 ** 3, stuckPhotoFiles: 4 },
    });
    const ill = await render();
    expect(ill).not.toContain("الخادم سليم");
    expect(ill).toContain('role="alert"');
    // 01:00 UTC is 04:00 in Damascus.
    expect(ill).toMatch(/النسخ الاحتياطي لقاعدة البيانات متوقف\. آخر نسخة سليمة: 25[^<]*4:00/);
    expect(ill).toContain("لم تُؤخذ أي نسخة احتياطية من الصور بعد.");
    expect(ill).toContain("1.5 غيغابايت حرة من 80");
    expect(ill).toContain("وعددها 4");
    expect(ill).toContain("مشكلة في الخادم: Later");
    expect(ill.indexOf('role="alert"')).toBeLessThan(ill.indexOf("/admin/log"));

    replies.set("/api/moderation/system", {
      ok: true,
      value: { ...healthy, problems: ["SignInCodesFailing", "SignInCodesUnused", "SignInCodesWasted", "MailAllowanceLow"], sentEmails: 351, dailyEmailLimit: 500, failedCodeEmails: 2, unusedCodeEmails: 11, unusedNewAddressCodes: 140 },
    });
    const codes = await render();
    expect(codes).toContain("تعذّر الإرسال إلى آخر عنوانين.");
    expect(codes).toContain("طُلبت لآخر 11 عنواناً رموز دخول ولم يُستعمل أي رمز.");
    expect(codes).toContain("وعددها 140.");
    expect(codes).toContain("حد الإرسال: 351 رسالة من 500 خلال آخر 24 ساعة.");

    replies.set("/api/moderation/system", {
      ok: true,
      value: { ...healthy, problems: ["NewAddressesPaused", "MailAllowanceLow"], unusedNewAddressCodesLastHour: 25, sentEmails: 90, dailyEmailLimit: 3000, sentEmailsLastHour: 36, hourlyEmailLimit: 50 },
    });
    const small = await render();
    expect(small).toContain("لا يستطيع الزوار الجدد التسجيل الآن");
    expect(small).toContain("وعددها 25.");
    expect(small).toContain("حد الإرسال: 36 رسالة من 50 خلال آخر ساعة، و90 رسالة من 3000 خلال آخر 24 ساعة.");

    // The panel still works when the state cannot be read.
    replies.set("/api/moderation/system", { ok: false, status: 503, code: null });
    const unknown = await render();
    expect(unknown).toContain("سجل المراجعة");
    expect(unknown).not.toContain('role="alert"');
    expect(unknown).not.toContain("الخادم سليم");
  });

  it("names every background work of the API (ADR-0306)", async () => {
    const { workNames } = await import("@/lib/systemStatus");
    const api = "../../Hosts/Diyarak.Api";
    const works = readdirSync(api, { recursive: true, encoding: "utf8" })
      .filter((path) => path.endsWith(".cs") && !/^(bin|obj)[\\/]/.test(path))
      .flatMap((path) => [...readFileSync(join(api, path), "utf8").matchAll(/internal const string Work = "(\w+)";/g)].map((match) => match[1]!));
    expect(works).toHaveLength(7);
    for (const work of works) expect(workNames).toHaveProperty(work);
  });

  it("counts an account once, however many stopped ones had its number (ADR-0311)", async () => {
    const reused = ["s1", "s2"].map((stoppedUserId) => ({ userId: "u1", email: null, stoppedUserId, stoppedEmail: null }));
    replies.set("/api/moderation/publishers/stopped", { ok: true, value: { items: [], reusedNumbers: reused } });
    expect(await render()).toContain("للنظر فيها: 1</strong>");
  });

  it("says how many unusual prices nobody has looked at (ADR-0273)", async () => {
    expect(await render()).not.toContain("للنظر فيها");
    replies.set("/api/moderation/unusual-prices", { ok: true, value: { items: [{}, {}] } });
    const two = await render();
    expect(two).toContain("للنظر فيها: 2</strong>");
    expect(two).not.toContain("ينتظر قرارك:");
    const maximum = Number(readFileSync("../../Application/Diyarak.Market.Application/PriceReports/UnusualPrices.cs", "utf8").match(/Maximum = (\d+);/)![1]);
    replies.set("/api/moderation/unusual-prices", { ok: true, value: { items: Array(maximum).fill({}) } });
    expect(await render()).toContain(`للنظر فيها: ${maximum}+</strong>`);
  });

  it("offers to confirm a payment only while its listing is shown (ADR-0115)", async () => {
    const pay = async (listingStatus?: string) => {
      const order = { orderId: "o", listingId: "6f1c0d0e-8025-4104-948b-3d89c06756ed", days: 7, amount: 50000, currency: "SYP", method: "BankTransfer", reference: "TX-1", status: "Pending", decisionNote: null, createdAt: "2026-12-25T10:00:00Z", listingStatus };
      replies.set("/api/moderation/payments", { ok: true, value: { items: [order] } });
      return render();
    };
    const confirm = "وصل المبلغ — تفعيل";
    expect(await pay("Published")).toContain(confirm);

    const paused = await pay("Paused");
    expect(paused).not.toContain(confirm);
    expect(paused).toContain("الإعلان «متوقف مؤقتاً» ولا يراه الزوار");
    expect(paused).toContain('href="/admin/listings/6f1c0d0e-8025-4104-948b-3d89c06756ed"');
    expect(paused).toContain('value="reject"');

    expect(await pay("Closed")).toContain("انتهى هذا الإعلان");
    const gone = await pay();
    expect(gone).toContain("انتهى هذا الإعلان");
    expect(gone).not.toContain("/admin/listings/6f1c0d0e");
  });

  it("lists listings waiting for review before publication only when there are some", async () => {
    replies.set("/api/moderation/access", { ok: true, value: { administrator: false } });
    expect(await render()).not.toContain("بانتظار الموافقة قبل النشر");

    replies.set("/api/moderation/pending", {
      ok: true,
      value: {
        items: [
          {
            listingId: "6f1c0d0e-8025-4104-948b-3d89c06756ed",
            status: "PendingReview",
            publisherUserId: "0b9e5a0e-7a43-4c43-9a55-5d3c1f0e8f11",
            headline: "شقة للبيع في حلب",
            transactionIntent: "Sell",
            price: { isOnRequest: true, amount: null, currency: null },
            moderationNote: null,
            closureReason: null,
            reviewRequestedAt: "2026-12-24T10:00:00Z",
          },
        ],
      },
    });
    const html = await render();

    expect(html).toContain("إعلانات بانتظار الموافقة قبل النشر (1)");
    expect(html).toContain('href="/admin/listings/6f1c0d0e-8025-4104-948b-3d89c06756ed"');
    expect(html).toContain('value="approve"');
    expect(html).toContain('value="reject"');
  });

  it("links administrators, and only them, to moderator management", async () => {
    replies.set("/api/moderation/access", { ok: true, value: { administrator: true } });
    expect(await render()).toContain('href="/admin/moderators"');

    replies.set("/api/moderation/access", { ok: true, value: { administrator: false } });
    expect(await render()).not.toContain('href="/admin/moderators"');
  });

  it("still turns away everyone who is not a moderator", async () => {
    for (const path of ["/api/moderation/queue", "/api/moderation/access"]) replies.set(path, { ok: false, status: 403, code: null });

    const html = await render();

    expect(html).toContain("مخصصة لفريق المراجعة فقط");
    expect(html).not.toContain('href="/admin/moderators"');
  });
});
