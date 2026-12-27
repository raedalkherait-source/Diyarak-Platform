"use client";

import { useState } from "react";
import { newId as createId } from "@/lib/newId";
import { keepInput } from "@/lib/keepInput";
import { createOffPlanProject, updateOffPlanProject, type OffPlanProjectFormState } from "@/app/my/actions";
import { constructionStatusLabels, governorateLabels } from "@/lib/labels";
import { useFormAction } from "@/lib/formAction";

/** An off-plan project as its agency sees it (GET /api/market/offplan). */
export interface ManagedOffPlanProject {
  photoCount?: number | null;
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

/** Creates a project, or edits one when `project` is given. */
export function OffPlanProjectForm({ project }: { project?: ManagedOffPlanProject }) {
  // The same id each time this form is sent, so that a project is added once (ADR-0147).
  const [newId] = useState(createId);
  const action = project ? updateOffPlanProject.bind(null, project.id) : createOffPlanProject.bind(null, newId);
  const [state, formAction, pending] = useFormAction<OffPlanProjectFormState>(action, (message) => ({ status: "error", message }));
  const idPrefix = project ? `project-${project.id}` : "project-new";

  return (
    <form action={formAction} onSubmit={keepInput(formAction)} className="listing-form" aria-describedby={`${idPrefix}-status`}>
      {project ? <input type="hidden" name="version" value={project.version} /> : null}
      <label className="field">
        اسم المشروع *
        <input type="text" name="name" required minLength={3} maxLength={120} defaultValue={project?.name ?? ""} />
      </label>
      <label className="field">
        الوصف
        <textarea name="description" rows={4} maxLength={4000} defaultValue={project?.description ?? ""} />
      </label>
      <label className="field">
        المحافظة *
        <select name="governorate" required defaultValue={project?.governorate ?? ""}>
          <option value="">اختر المحافظة</option>
          {Object.entries(governorateLabels).map(([key, label]) => (
            <option key={key} value={key}>{label}</option>
          ))}
        </select>
      </label>
      <label className="field">
        المنطقة / الحي *
        <input type="text" name="district" required maxLength={100} defaultValue={project?.district ?? ""} />
      </label>
      <label className="field">
        حالة البناء *
        <select name="constructionStatus" required defaultValue={project?.constructionStatus ?? "Planned"}>
          {Object.entries(constructionStatusLabels).map(([key, label]) => (
            <option key={key} value={key}>{label}</option>
          ))}
        </select>
      </label>
      <label className="field">
        عدد الوحدات *
        <input name="totalUnits" inputMode="numeric" maxLength={6} required dir="ltr" defaultValue={project?.totalUnits ?? ""} />
      </label>
      <label className="field">
        الحد الأدنى للسعر (USD)
        <input name="minPriceUsd" inputMode="decimal" maxLength={20} dir="ltr" defaultValue={project?.minPriceUsd ?? ""} />
      </label>
      <label className="field">
        الحد الأعلى للسعر (USD)
        <input name="maxPriceUsd" inputMode="decimal" maxLength={20} dir="ltr" defaultValue={project?.maxPriceUsd ?? ""} />
      </label>
      <label className="field">
        تاريخ التسليم المتوقع
        <input type="date" name="expectedCompletion" defaultValue={project?.expectedCompletion ?? ""} />
      </label>
      <p className="notice">عند نشر المشروع يظهر رقم هاتف حسابك لمن يطلبه من الزوار، للاتصال وواتساب.</p>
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
