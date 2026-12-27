import type { Metadata } from "next";
import Link from "next/link";
import { closeMessage } from "../actions";
import { ActionForm } from "@/components/ActionForm";
import { label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { moderationLogPage } from "@/lib/moderation";
import { firstParams } from "@/lib/pageParams";
import { answerLinks, supportTopicLabels } from "@/lib/supportMessages";

export const metadata: Metadata = { title: "الرسائل", robots: { index: false } };

interface Messages {
  items: { messageId: string; topic: string; name: string; contact: string; text: string; createdAt: string }[];
  hasMore: boolean;
}

type Props = { searchParams: Promise<{ page?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

/** Messages from the contact page, for moderators (ADR-0206). */
export default async function MessagesPage({ searchParams }: Props) {
  const current = moderationLogPage((await firstParams(searchParams)).page);
  const messages = await managementFetch<Messages>(`/api/moderation/messages?page=${current}`, { allowForbidden: true });

  if (!messages.ok && messages.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>الرسائل</h1>
      <p className="notice">رسائل صفحة «تواصل معنا»، الأقدم أولاً. ردّ على المرسل ثم أغلق الرسالة. إغلاقها يحذفها نهائياً. لم نتحقق من هوية المرسل، فلا ترسل إليه بيانات حساب.</p>

      {!messages.ok ? <div className="form-error" role="alert">تعذّر تحميل الرسائل. حاول مرة أخرى بعد قليل.</div> : null}
      {messages.ok && messages.value.items.length === 0 ? <div className="empty">لا رسائل مفتوحة.</div> : null}

      {messages.ok && messages.value.items.length > 0 ? (
        <ul className="my-list" role="list">
          {messages.value.items.map((message) => (
            <li key={message.messageId} className="panel">
              <h2 className="message-sender">{message.name}</h2>
              <p className="notice">
                {label(supportTopicLabels, message.topic)} · <time dateTime={message.createdAt}>{dateFormat.format(new Date(message.createdAt))}</time>
                {" · "}<bdi translate="no">{message.contact}</bdi>
              </p>
              <p className="message-text">{message.text}</p>
              <div className="toolbar">
                {answerLinks(message.contact).map(({ href, text }) => (
                  <a key={href} className="button secondary" href={href} target="_blank" rel="noopener noreferrer" referrerPolicy="no-referrer">{text}</a>
                ))}
                <ActionForm action={closeMessage.bind(null, message.messageId)}>
                  <button className="button secondary danger" type="submit">إغلاق وحذف</button>
                </ActionForm>
              </div>
            </li>
          ))}
        </ul>
      ) : null}

      {messages.ok ? (
        <nav className="pagination" aria-label="الصفحات">
          {current > 1 ? <Link className="button secondary" href={`/admin/messages?page=${current - 1}`}>→ الأقدم</Link> : null}
          {messages.value.hasMore ? <Link className="button secondary" href={`/admin/messages?page=${current + 1}`}>الأحدث ←</Link> : null}
        </nav>
      ) : null}
    </div>
  );
}
