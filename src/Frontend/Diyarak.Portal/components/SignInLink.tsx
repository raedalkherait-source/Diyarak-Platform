"use client";

import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import type { ComponentProps } from "react";
import { signInHref } from "@/lib/redirects";

/** Leads to the sign-in page, and from there back to this page (ADR-0252), or to the section of it with this id. */
export function SignInLink({ section, children = "تسجيل الدخول", ...props }: Omit<ComponentProps<typeof Link>, "href"> & { section?: string }) {
  return <Link {...props} href={signInHref(usePathname(), useSearchParams().toString(), section)}>{children}</Link>;
}
