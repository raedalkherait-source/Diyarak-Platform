"use server";

import { errorMessage } from "@/lib/errors";
import { publicPost } from "@/lib/managementApi";
import { answerLinks } from "@/lib/supportMessages";

export interface MessageState {
  sent?: boolean;
  error?: string;
}

/** Leaves a message for the moderators (ADR-0206). */
export async function sendMessage(_state: MessageState, form: FormData): Promise<MessageState> {
  const [topic, name, contact, text] = ["topic", "name", "contact", "message"].map((field) => String(form.get(field) ?? "").trim());
  if (!name || !contact || !text) return { error: "اكتب اسمك ورسالتك وطريقة للتواصل معك." };

  // Nobody could answer it, and the sender would wait.
  if (answerLinks(contact).length === 0) return { error: "لا يمكننا الرد على هذا العنوان. اكتب بريداً صحيحاً أو رقم جوال مثل 0912345678، ومع رمز الدولة إن كان خارج سوريا." };

  // Browsers count a new line as one character, and send two.
  const result = await publicPost("/api/market/public/messages", { topic, name, contact, text: text.replace(/\r\n/g, "\n") });
  return result.ok ? { sent: true } : { error: errorMessage(result.code, result.status) };
}
