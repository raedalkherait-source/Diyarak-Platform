import Link from "next/link";

/** A page of somebody else with the same photos. */
export interface PageCopy {
  pageId: string;
  name: string;
  isPublished: boolean;
  photos: number;
}

export type StoppedPhotos = { userId: string; email: string | null }[];

const texts = {
  contractors: { stopped: "في هذا الملف صور كانت عند حساب أوقفنا نشره:", copies: "مقاولون آخرون لديهم الصور نفسها:" },
  projects: { stopped: "في هذا المشروع صور كانت عند حساب أوقفنا نشره:", copies: "مشاريع لمكاتب أخرى فيها الصور نفسها:" },
};

/** What moderators read about the photos of a contractor or a project (ADR-0327, ADR-0328). */
export function CopiedPhotos({ kind, copies, stopped }: { kind: keyof typeof texts; copies: PageCopy[]; stopped: StoppedPhotos }) {
  return (
    <>
      {stopped.length > 0 ? (
        <p className="warning">
          {texts[kind].stopped}{" "}
          {stopped.map(({ userId, email }, index) => (
            <span key={userId}>{index > 0 ? "، " : null}<Link href={`/admin/publishers/${userId}`}>{email ? <bdi dir="ltr" translate="no">{email}</bdi> : "افتح الحساب"}</Link></span>
          ))}
          . قد يكون صاحبه عاد ببريد آخر، أو كان هو من أخذ صور غيره.
        </p>
      ) : null}
      {copies.length > 0 ? (
        <>
          <p className="warning">{texts[kind].copies}</p>
          <ul className="report-list" role="list">
            {copies.map((copy) => (
              <li key={copy.pageId}>
                {copy.isPublished ? <Link href={`/${kind}/${copy.pageId}`} target="_blank" rel="noopener noreferrer">{copy.name}</Link> : copy.name}
                {" · "}{copy.isPublished ? "منشور" : "غير منشور"}{" · "}الصور المتشابهة: {copy.photos}
              </li>
            ))}
          </ul>
        </>
      ) : null}
    </>
  );
}
