"use client";

import { useState } from "react";
import Link from "next/link";
import { newId as createId } from "@/lib/newId";
import { keepInput } from "@/lib/keepInput";
import { createOffPlanProject, updateOffPlanProject, type OffPlanProjectFormState } from "@/app/my/actions";
import { constructionStatusLabels, governorateLabels } from "@/lib/labels";
import { useFormAction } from "@/lib/formAction";
import { readFields } from "@/lib/unsavedEdits";
import { KeepEdits, type EditsHelp } from "@/components/KeepEdits";

/** An off-plan project as its agency sees it (GET /api/market/offplan). */
export interface ManagedOffPlanProject {
  photoCount?: number | null;
  /** How often visitors asked for the number in the last 30 days (ADR-0330). */
  numberRequests: number | null;
  id: string;
  version: number;
  name: string;
  description: string | null;
  governorate: string;
  district: string;
  constructionStatus: string;
  totalUnits: number;
  minPriceUsd: number | null;
  maxPriceUsd: number | null;
  expectedCompletion: string | null;
  isPublished: boolean;
  /** Why moderators took it down, or null (ADR-0191). */
  suspensionReason: string | null;
  /** When the agency asked for another look, or null (ADR-0192). */
  reviewRequestedAt: string | null;
  /** A draft that waits for moderators before its first publication (ADR-0193). */
  isAwaitingApproval: boolean;
  rejectionReason: string | null;
  /** Whether publishing sends it to moderators first. */
  needsReview: boolean;
  createdAt: string;
}

const fields = ["name", "description", "governorate", "district", "totalUnits", "minPriceUsd", "maxPriceUsd", "expectedCompletion"] as const;

/** Creates a project, or edits one when `project` is given. */
export function OffPlanProjectForm({ account, project, projectIds = [] }: { account: string; project?: ManagedOffPlanProject; projectIds?: string[] }) {
  const saved = {
    ...Object.fromEntries(fields.map((name) => [name, String(project?.[name] ?? "")])),
    constructionStatus: project?.constructionStatus ?? "Planned",
  };
  return (
    <KeepEdits
      listingId={`${account}.${project?.id ?? "new"}`}
      form="project"
      saved={saved}
      read={readFields}
      isSaved={(values) => !project && projectIds.includes(String(values.projectId))}
    >
      {({ values, onSaved }) => <ProjectFields project={project} values={values} onSaved={onSaved} />}
    </KeepEdits>
  );
}

function ProjectFields({ project, values, onSaved }: { project?: ManagedOffPlanProject } & Pick<EditsHelp, "values" | "onSaved">) {
  const value = (name: string) => String(values[name] ?? "");
  // The same id each time this form is sent, so that a project is added once (ADR-0147), also when it was typed before the page was loaded again.
  const [newId] = useState(() => value("projectId") || createId());
  const action = async (previous: OffPlanProjectFormState, form: FormData) => {
    const answer = await (project ? updateOffPlanProject(project.id, previous, form) : createOffPlanProject(newId, previous, form));
    if (answer?.status === "saved") onSaved();
    return answer;
  };
  const [state, formAction, pending] = useFormAction<OffPlanProjectFormState>(action, (message) => ({ status: "error", message }));
  const idPrefix = project ? `project-${project.id}` : "project-new";

  return (
    <form action={formAction} onSubmit={keepInput(formAction)} className="listing-form" aria-describedby={`${idPrefix}-status`}>
      {project ? <input type="hidden" name="version" value={project.version} /> : <input type="hidden" name="projectId" value={newId} suppressHydrationWarning />}
      <label className="field">
        اسم المشروع *
        <input type="text" name="name" required minLength={3} maxLength={120} defaultValue={value("name")} />
      </label>
      <label className="field">
        الوصف
        <textarea name="description" rows={4} maxLength={4000} defaultValue={value("description")} />
      </label>
      <label className="field">
        المحافظة *
        <select name="governorate" required defaultValue={value("governorate")}>
          <option value="">اختر المحافظة</option>
          {Object.entries(governorateLabels).map(([key, label]) => (
            <option key={key} value={key}>{label}</option>
          ))}
        </select>
      </label>
      <label className="field">
        المنطقة / الحي *
        <input type="text" name="district" required maxLength={100} defaultValue={value("district")} />
      </label>
      <label className="field">
        حالة البناء *
        <select name="constructionStatus" required defaultValue={value("constructionStatus")}>
          {Object.entries(constructionStatusLabels).map(([key, label]) => (
            <option key={key} value={key}>{label}</option>
          ))}
        </select>
      </label>
      <label className="field">
        عدد الوحدات *
        <input name="totalUnits" inputMode="numeric" maxLength={6} required dir="ltr" defaultValue={value("totalUnits")} />
      </label>
      <label className="field">
        الحد الأدنى للسعر (USD)
        <input name="minPriceUsd" inputMode="decimal" maxLength={20} dir="ltr" defaultValue={value("minPriceUsd")} />
      </label>
      <label className="field">
        الحد الأعلى للسعر (USD)
        <input name="maxPriceUsd" inputMode="decimal" maxLength={20} dir="ltr" defaultValue={value("maxPriceUsd")} />
      </label>
      <label className="field">
        تاريخ التسليم المتوقع
        <input type="date" name="expectedCompletion" defaultValue={value("expectedCompletion")} />
      </label>
      <p className="notice">عند نشر المشروع يظهر رقم التواصل المكتوب في <Link className="text-link" href="/my/settings#contact-phone">إعداداتك</Link> لمن يطلبه من الزوار، للاتصال وواتساب.</p>
      <button className="button" type="submit" disabled={pending}>
        {pending ? "جارٍ الحفظ…" : project ? "حفظ التعديلات" : "إنشاء المشروع"}
      </button>
      <div id={`${idPrefix}-status`}>
        {state.status === "error" ? <p className="form-error" role="alert">{state.message}</p> : null}
        {state.status === "saved" ? <p className="success" role="status">{state.message}</p> : null}
      </div>
    </form>
  );
}
