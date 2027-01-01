import Link from "next/link";
import { safetyAdvice } from "@/lib/safety";

/** Always there, so that nothing moves when the number comes (ADR-0238). */
export function SafetyAdvice({ about }: { about: keyof typeof safetyAdvice }) {
  return (
    <p className="notice">
      {safetyAdvice[about]} <Link className="text-link" href="/safety" prefetch={false}>نصائح الأمان</Link>
    </p>
  );
}
