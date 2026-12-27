import type { ComponentProps } from "react";
import Link from "next/link";
import { freeListingQuota } from "@/lib/agencyModeration";

/** The form for a new listing, after signing in when needed. Not fetched ahead: most visitors do not press it. */
export function AddListingLink({ className = "button", children = "أضف إعلانك", ...link }: { className?: string; children?: string } & Pick<ComponentProps<typeof Link>, "replace" | "onClick">) {
  return <Link {...link} className={className} href="/my/new" prefetch={false}>{children}</Link>;
}

/** The home page's invitation to owners. On phones the header's button is inside the menu (ADR-0155). */
export function AddListingInvitation() {
  return (
    <section className="section">
      <div className="container">
        <div className="panel invitation">
          <div>
            <h2>عندك عقار للبيع أو الإيجار؟</h2>
            <p>النشر مجاني حتى {freeListingQuota} إعلانات.</p>
          </div>
          <AddListingLink />
        </div>
      </div>
    </section>
  );
}
