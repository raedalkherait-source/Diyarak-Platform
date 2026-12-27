"use client";

import { sendMessage, type MessageState } from "@/app/contact/actions";
import { useFormAction } from "@/lib/formAction";
import { keepInput } from "@/lib/keepInput";
import { supportTopicLabels } from "@/lib/supportMessages";

export function ContactForm() {
  const [state, send, pending] = useFormAction<MessageState>(sendMessage, (error) => ({ error }));

  if (state.sent) return <p className="success" role="status">وصلت رسالتك إلى فريق ديارك. سنرد عليك على العنوان الذي كتبته.</p>;

  return (
    <form className="contact-form" action={send} onSubmit={(event) => (pending ? event.preventDefault() : keepInput(send)(event))} aria-busy={pending}>
      <label className="field">
        الاسم
        <input type="text" name="name" autoComplete="name" enterKeyHint="next" required maxLength={100} />
      </label>
      <label className="field">
        البريد الإلكتروني أو رقم الهاتف
        <input type="text" name="contact" autoComplete="email" enterKeyHint="next" autoCapitalize="off" spellCheck={false} required maxLength={100} />
      </label>
      <label className="field">
        الموضوع
        <select name="topic">
          {Object.entries(supportTopicLabels).map(([value, text]) => <option key={value} value={value}>{text}</option>)}
        </select>
      </label>
      <label className="field">
        الرسالة
        <textarea name="message" rows={5} enterKeyHint="send" required maxLength={2000} />
      </label>
      {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
      <button type="submit" className="button">{pending ? "جارٍ الإرسال…" : "إرسال"}</button>
    </form>
  );
}
