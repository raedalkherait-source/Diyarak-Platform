import { ForgetDevice } from "@/components/ForgetDevice";
import type { Metadata } from "next";
import { cookies } from "next/headers";
import { LoginForm } from "@/components/LoginForm";
import { firstParams } from "@/lib/pageParams";
import { normalizePhone } from "@/lib/phone";
import { safeNextPath } from "@/lib/redirects";
import { codePhoneCookie } from "@/lib/sessionCookies";

export const metadata: Metadata = { title: "تسجيل الدخول", robots: { index: false } };

type Props = { searchParams: Promise<{ next?: string; expired?: string; signedOut?: string; accountDeleted?: string }> };

export default async function LoginPage({ searchParams }: Props) {
  const params = await firstParams(searchParams);
  const codeSentTo = normalizePhone((await cookies()).get(codePhoneCookie)?.value ?? "");
  return (
    <div className="container section">
      {params.expired ? <p className="notice center" role="alert">انتهت الجلسة. سجّل الدخول مجدداً.</p> : null}
      {params.signedOut === "all" ? <p className="success center" role="status">تم تسجيل خروجك من جميع الأجهزة.</p> : null}
      {params.accountDeleted ? <><ForgetDevice /><p className="success center" role="status">حُذف حسابك وبياناتك نهائياً.</p></> : null}
      <LoginForm next={safeNextPath(params.next)} codeSentTo={codeSentTo} />
    </div>
  );
}
