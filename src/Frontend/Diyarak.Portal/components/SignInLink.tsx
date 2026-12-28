"use client";

import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import type { ComponentProps } from "react";
import { signInHref } from "@/lib/redirects";

/** Leads to the sign-in page, and from there back to this page (ADR-0252). */
export function SignInLink(props: Omit<ComponentProps<typeof Link>, "href">) {
  return <Link {...props} href={signInHref(usePathname(), useSearchParams().toString())}>تسجيل الدخول</Link>;
}
