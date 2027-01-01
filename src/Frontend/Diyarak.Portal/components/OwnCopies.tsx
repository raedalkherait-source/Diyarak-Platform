import Link from "next/link";
import { label } from "@/lib/labels";
import type { OwnPhotoCopy } from "@/lib/listingModeration";
import { listingStatusLabels } from "@/lib/status";

/** Says before a draft is published that its owner shows the same photos elsewhere already (ADR-0319). */
export function OwnCopies({ copies }: { copies: OwnPhotoCopy[] }) {
  const takenDown = copies.filter((copy) => copy.takenDown);
  const shown = copies.filter((copy) => !copy.takenDown);
  return (
    <>
      {takenDown.length > 0 ? (
        <div className="warning">
          <p>
            في هذا الإعلان صور من إعلان لك أوقفته الإدارة، لذلك يراجعه فريق ديارك قبل نشره. إن كنت صحّحت المشكلة، فالأسرع أن تعدّل الإعلان
            الموقوف نفسه وتطلب مراجعته:
          </p>
          <Listings copies={takenDown} />
        </div>
      ) : null}
      {shown.length > 0 ? (
        <div className="warning">
          <p>
            صور هذا الإعلان موجودة في إعلان آخر لك. إن كان العقار نفسه، فعدّل ذلك الإعلان بدلاً من نشر إعلان ثانٍ: التكرار يُتعب من يبحث،
            ويوزّع الاتصالات بين إعلانين. وإن كان عقاراً آخر مثله، فانشره.
          </p>
          <Listings copies={shown} />
        </div>
      ) : null}
    </>
  );
}

function Listings({ copies }: { copies: OwnPhotoCopy[] }) {
  return (
    <ul>
      {copies.map((copy) => (
        <li key={copy.listingId}>
          <Link href={`/my/listings/${copy.listingId}`}>{copy.headline ?? "إعلان بدون عنوان"}</Link> · {label(listingStatusLabels, copy.status)}
        </li>
      ))}
    </ul>
  );
}
