import { ForgetDevice } from "@/components/ForgetDevice";
import type { Metadata } from "next";
import { cookies } from "next/headers";
import { LoginForm } from "@/components/LoginForm";
import { normalizeEmail } from "@/lib/email";
import { firstParams } from "@/lib/pageParams";
import { safeNextPath } from "@/lib/redirects";
import { codeEmailCookie } from "@/lib/sessionCookies";

export const metadata: Metadata = { title: "تسجيل الدخول", robots: { index: false } };

type Props = { searchParams: Promise<{ next?: string; expired?: string; missing?: string; signedOut?: string; accountDeleted?: string }> };

export default async function LoginPage({ searchParams }: Props) {
  const params = await firstParams(searchParams);
  const codeSentTo = normalizeEmail((await cookies()).get(codeEmailCookie)?.value ?? "");
  return (
    <div className="container section">
      {params.expired || params.missing ? <p className="notice center" role="alert">انتهت الجلسة. سجّل الدخول مجدداً.</p> : null}
      {params.signedOut === "all" ? <p className="success center" role="status">تم تسجيل خروجك من جميع الأجهزة.</p> : null}
      {params.accountDeleted ? <><ForgetDevice /><p className="success center" role="status">حُذف حسابك وبياناتك نهائياً.</p></> : null}
      <LoginForm next={safeNextPath(params.next)} codeSentTo={codeSentTo} />
    </div>
  );
}
