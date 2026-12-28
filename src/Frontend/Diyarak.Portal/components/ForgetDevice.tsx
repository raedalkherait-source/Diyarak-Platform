"use client";

import { useEffect } from "react";
import { accountDeletedCookie } from "@/lib/accountDeleted";
import { forgetDevice } from "@/lib/forgetDevice";

/** On the page after an account was deleted: the lists of this browser go too, once (ADR-0261). */
export function ForgetDevice() {
  useEffect(() => {
    if (!document.cookie.split("; ").includes(`${accountDeletedCookie}=1`)) return;
    forgetDevice();
    document.cookie = `${accountDeletedCookie}=; path=/; max-age=0`;
    window.dispatchEvent(new Event("diyarak_compare_change"));
  }, []);
  return null;
}
