import { ActionForm } from "@/components/ActionForm";
import { logoutEverywhere } from "@/app/my/actions";
import { currentFirst, deviceLabel, type MySession } from "@/lib/devices";
import { SignOutDeviceForm } from "./SignOutDeviceForm";

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short", timeZone: "Asia/Damascus" });

/** The devices the user is signed in on, with a sign-out for each other one (ADR-0098). */
export function DevicesSection({ sessions }: { sessions: MySession[] | null }) {
  return (
    <section className="panel settings-section" aria-labelledby="devices-title">
      <h2 id="devices-title">الأجهزة التي سجّلت الدخول منها</h2>
      {sessions === null ? (
        <p className="form-error" role="alert">تعذّر تحميل الأجهزة الآن. حدّث الصفحة بعد قليل.</p>
      ) : sessions.length === 0 ? (
        <p className="notice">لا يوجد جهاز آخر مسجّل الدخول.</p>
      ) : (
        <ul className="device-list">
          {currentFirst(sessions).map((session) => {
            const label = deviceLabel(session);
            return (
              <li key={session.id} className="device-item">
                <div>
                  <strong>{label}</strong>
                  {session.isCurrent ? <span className="device-current">هذا الجهاز</span> : null}
                  <p className="notice">
                    سجّلت الدخول {dateFormat.format(new Date(session.signedInAt))} · آخر استخدام{" "}
                    {dateFormat.format(new Date(session.lastUsedAt))}
                  </p>
                </div>
                {session.isCurrent ? null : <SignOutDeviceForm sessionId={session.id} label={label} />}
              </li>
            );
          })}
        </ul>
      )}
      <p className="notice">
        يبقى كل جهاز مسجّلاً حتى 30 يوماً من آخر استخدام. إن رأيت جهازاً لا تعرفه فسجّل الخروج منه، أو اخرج من كل الأجهزة. يتوقف وصول الجهاز إلى حسابك فوراً.
        قد يبقى الجهاز مفتوحاً بضع دقائق بعد الخروج منه، حتى تنتهي صلاحية دخوله الحالي.
      </p>
      <ActionForm action={logoutEverywhere}>
        <button className="button secondary" type="submit">الخروج من كل الأجهزة</button>
      </ActionForm>
    </section>
  );
}
