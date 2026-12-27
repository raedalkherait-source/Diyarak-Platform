import { acceptProfileChanges } from "@/app/admin/actions";
import { ActionForm } from "@/components/ActionForm";
import { label } from "@/lib/labels";
import { profileChangeLabels, type ProfileChanges } from "@/lib/profileChanges";

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

/** For moderators: what an owner changed on a published project or contractor profile, and that it may stay (ADR-0208). */
export function ProfileChangesPanel({ kind, id, changes }: { kind: "projects" | "contractors"; id: string; changes: ProfileChanges }) {
  return (
    <>
      <p>
        <strong>تغيّر بعد النشر:</strong> {changes.what.map((what) => label(profileChangeLabels, what)).join("، ")}
        {" · "}<time dateTime={changes.lastAt}>{dateFormat.format(new Date(changes.lastAt))}</time>
      </p>
      {changes.previousName ? <p className="notice">الاسم السابق: {changes.previousName}</p> : null}
      <ActionForm action={acceptProfileChanges.bind(null, kind, id, changes.lastAt)}>
        <button className="button secondary" type="submit">قبول التعديلات</button>
      </ActionForm>
    </>
  );
}
