import Link from "next/link";
import { publishingRulesHref } from "@/lib/terms";

/** Below the reason why something was taken down or refused (ADR-0205). */
export function RulesLink() {
  return <p className="notice"><Link className="text-link" href={publishingRulesHref}>ما لا يُسمح بنشره على ديارك</Link></p>;
}
