/** GET /api/moderation/system: what otherwise only the server's logs show (ADR-0119). */
export interface SystemStatus {
  problems: string[];
  databaseBackupAt: string | null;
  photoBackupAt: string | null;
  /** null also when the owner has not set up copies outside the server (ADR-0271). */
  outsideCopyAt: string | null;
  freeBytes: number | null;
  totalBytes: number | null;
  stuckPhotoFiles: number;
  /** Phones, since the last sign-in code that was sent, or used (ADR-0120). */
  failedCodePhones: number;
  unusedCodePhones: number;
  /** Codes of the last day sent to phones without an account that nobody used (ADR-0123). */
  unusedNewNumberCodes: number;
}

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short", timeZone: "Asia/Damascus" });

function space(status: SystemStatus): string | null {
  if (status.freeBytes === null || status.totalBytes === null) return null;
  const gigabytes = (bytes: number) => (bytes / 1024 ** 3).toFixed(bytes < 10 * 1024 ** 3 ? 1 : 0);
  return `${gigabytes(status.freeBytes)} غيغابايت حرة من ${gigabytes(status.totalBytes)}`;
}

/** "رقمين", "3 أرقام", "11 رقماً", after a preposition. */
function phones(count: number): string {
  if (count === 2) return "رقمين";
  return count <= 10 ? `${count} أرقام` : `${count} رقماً`;
}

/** What is wrong, in words for a person who then has to act on the server. */
export function systemProblemTexts(status: SystemStatus): string[] {
  const last = (at: string | null) => (at ? dateFormat.format(new Date(at)) : "غير معروف");
  const texts: Record<string, string> = {
    SignInCodesFailing: `رموز الدخول لا تُرسل، فلا يستطيع أحد تسجيل الدخول. تعذّر الإرسال إلى آخر ${phones(status.failedCodePhones)}. راجع مزوّد الرسائل ورصيدك عنده.`,
    SignInCodesUnused: `طُلبت لآخر ${phones(status.unusedCodePhones)} رموز دخول ولم يُستعمل أي رمز. ربما لا تصل الرسائل رغم أن المزوّد يقبلها. جرّب الدخول برقمك من جهاز آخر.`,
    SignInCodesWasted: `رموز دخول كثيرة أُرسلت إلى أرقام جديدة خلال آخر 24 ساعة ولم تُستعمل، وعددها ${status.unusedNewNumberCodes}. ربما يستنزف أحد رصيد الرسائل عمداً. راجع رصيدك عند المزوّد.`,
    DatabaseBackupMissing: "لم تُؤخذ أي نسخة احتياطية من قاعدة البيانات بعد.",
    DatabaseBackupLate: `النسخ الاحتياطي لقاعدة البيانات متوقف. آخر نسخة سليمة: ${last(status.databaseBackupAt)}.`,
    PhotoBackupMissing: "لم تُؤخذ أي نسخة احتياطية من الصور بعد.",
    PhotoBackupLate: `النسخ الاحتياطي للصور متوقف. آخر نسخة سليمة: ${last(status.photoBackupAt)}.`,
    OutsideCopyMissing: "لم تصل أي نسخة احتياطية إلى المكان الذي اخترته خارج الخادم. راجع السبب في السجل كما في القسم 6 من الدليل.",
    OutsideCopyLate: `النسخ الاحتياطية لا تصل إلى خارج الخادم. آخر نسخة وصلت: ${last(status.outsideCopyAt)}.`,
    DiskAlmostFull: `مساحة الخادم توشك أن تنفد: ${space(status) ?? "غير معروف"}. إن امتلأ القرص يتوقف الموقع.`,
    PhotoFilesStuck: `ملفات صور محذوفة ما زالت على الخادم وتعذّر حذفها، وعددها ${status.stuckPhotoFiles}.`,
  };
  return status.problems.map((problem) => texts[problem] ?? `مشكلة في الخادم: ${problem}`);
}

/** One line for when all is well. */
export function systemHealthyText(status: SystemStatus): string {
  const at = (label: string, time: string | null) => (time ? `${label} ${dateFormat.format(new Date(time))}` : null);
  const parts = [at("آخر نسخة احتياطية", status.databaseBackupAt), at("وآخر نسخة خارج الخادم", status.outsideCopyAt), space(status)];
  return `الخادم سليم: ${parts.filter(Boolean).join(" · ")}.`;
}
