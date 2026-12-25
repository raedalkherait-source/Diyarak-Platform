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
vi.mock("@/app/admin/actions", () => ({ decideAgency: async () => {}, decidePayment: async () => {}, moderate: async () => {} }));

const { default: AdminPage } = await import("@/app/admin/page");

async function render(): Promise<string> {
  return renderToStaticMarkup(await AdminPage());
}

beforeEach(() => {
  calls.length = 0;
  inFlight = 0;
  mostInFlight = 0;
  replies.clear();
});

describe("the review panel", () => {
  it("makes its seven API calls at once", async () => {
    replies.set("/api/moderation/access", { ok: true, value: { administrator: false } });

    await render();

    expect(calls).toHaveLength(7);
    expect(mostInFlight).toBe(7);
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
