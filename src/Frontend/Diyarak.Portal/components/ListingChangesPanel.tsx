import { acceptChanges } from "@/app/admin/actions";
import { ActionForm } from "@/components/ActionForm";
import { changesText, type ListingChanges } from "@/lib/listingModeration";

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

/** For moderators: what an owner changed after publication, and that it may stay (ADR-0204). */
export function ListingChangesPanel({ listingId, changes }: { listingId: string; changes: ListingChanges }) {
  return (
    <>
      <p>
        <strong>تغيّر بعد النشر:</strong> {changesText(changes)} · <time dateTime={changes.lastAt}>{dateFormat.format(new Date(changes.lastAt))}</time>
      </p>
      {changes.previousHeadline ? <p className="notice">العنوان السابق: {changes.previousHeadline}</p> : null}
      <ActionForm action={acceptChanges.bind(null, listingId, changes.lastAt)}>
        <button className="button secondary" type="submit">قبول التعديلات</button>
      </ActionForm>
    </>
  );
}
