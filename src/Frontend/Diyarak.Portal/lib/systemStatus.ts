/** GET /api/moderation/system: what otherwise only the server's logs show (ADR-0119). */
export interface SystemStatus {
  problems: string[];
  databaseBackupAt: string | null;
  photoBackupAt: string | null;
  /** null also when the owner has not set up copies outside the server (ADR-0271). */
  outsideCopyAt: string | null;
  /** The last update of the platform, or null until a start has recorded one (ADR-0304). */
  updatedAt: string | null;
  /** The last time the monitor outside the server asked, or null until it has (ADR-0305). */
  monitoredAt: string | null;
  /** Background work that failed at least three times in a row since the server started (ADR-0306). Missing from an older API, as for a moment in an update. */
  failingWork?: { name: string; failures: number; since: string }[];
  /** The last time a backup was restored to try it, or null until one was (ADR-0308). */
  backupTestedAt?: string | null;
  freeBytes: number | null;
  totalBytes: number | null;
  stuckPhotoFiles: number;
  /** Addresses, since the last sign-in code that was sent, or used (ADR-0120). */
  failedCodeEmails: number;
  unusedCodeEmails: number;
  /** Codes of the last day sent to addresses without an account that nobody used (ADR-0123). */
  unusedNewAddressCodes: number;
  /** Of the last 24 hours, and what the mailbox may send in that time; 0 when nobody has said (ADR-0293). */
  sentEmails: number;
  dailyEmailLimit: number;
  /** The same for the last hour (ADR-0295). */
  sentEmailsLastHour: number;
  hourlyEmailLimit: number;
  /** So many hold up new addresses now, when that is a problem (ADR-0299). */
  unusedNewAddressCodesLastHour: number;
}

/** What the mailbox has sent, for each limit that somebody has said. */
function mailUse(status: SystemStatus): string {
  return [
    status.hourlyEmailLimit > 0 && `${status.sentEmailsLastHour} رسالة من ${status.hourlyEmailLimit} خلال آخر ساعة`,
    status.dailyEmailLimit > 0 && `${status.sentEmails} رسالة من ${status.dailyEmailLimit} خلال آخر 24 ساعة`,
  ]
    .filter(Boolean)
    .join("، و");
}

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short", timeZone: "Asia/Damascus" });

function space(status: SystemStatus): string | null {
  if (status.freeBytes === null || status.totalBytes === null) return null;
  const gigabytes = (bytes: number) => (bytes / 1024 ** 3).toFixed(bytes < 10 * 1024 ** 3 ? 1 : 0);
  return `${gigabytes(status.freeBytes)} غيغابايت حرة من ${gigabytes(status.totalBytes)}`;
}

/** The names that the API gives its background work (ADR-0306). */
export const workNames: Record<string, string> = {
  OwnerNotices: "الإشعارات إلى أصحاب الإعلانات",
  SavedSearchAlerts: "تنبيهات عمليات البحث المحفوظة",
  ListingExpiry: "سؤال أصحاب الإعلانات القديمة وإيقاف غير المؤكد منها",
  SignInDataCleanup: "حذف رموز الدخول والجلسات القديمة",
  PhotoFileCleanup: "حذف ملفات الصور المحذوفة",
  ReturnedAccounts: "حذف الحسابات التي أعادتها نسخة احتياطية",
  ModeratorReminders: "تذكير المشرفين بما ينتظرهم",
};

/** "يتعطل عمل يجري في الخلفية: تنبيهات عمليات البحث المحفوظة (فشل التشغيل 3 مرات متتالية منذ …)", worded for any name. */
function failingWork(status: SystemStatus): string {
  const failing = status.failingWork ?? [];
  const works = failing
    .map((work) => `${workNames[work.name] ?? work.name} (فشل التشغيل ${work.failures} ${work.failures <= 10 ? "مرات" : "مرة"} متتالية منذ ${dateFormat.format(new Date(work.since))})`)
    .join("، و");
  return `${failing.length > 1 ? "تتعطل أعمال تجري" : "يتعطل عمل يجري"} في الخلفية: ${works}`;
}

/** "عنوانين", "3 عناوين", "11 عنواناً", after a preposition. */
function addresses(count: number): string {
  if (count === 2) return "عنوانين";
  return count <= 10 ? `${count} عناوين` : `${count} عنواناً`;
}

/** What is wrong, in words for a person who then has to act on the server. */
export function systemProblemTexts(status: SystemStatus): string[] {
  const last = (at: string | null) => (at ? dateFormat.format(new Date(at)) : "غير معروف");
  const texts: Record<string, string> = {
    SignInCodesFailing: `رموز الدخول لا تُرسل، فلا يستطيع أحد تسجيل الدخول. تعذّر الإرسال إلى آخر ${addresses(status.failedCodeEmails)}. راجع إعدادات خادم البريد وكلمة مروره.`,
    SignInCodesUnused: `طُلبت لآخر ${addresses(status.unusedCodeEmails)} رموز دخول ولم يُستعمل أي رمز. ربما تذهب الرسائل إلى البريد غير المرغوب فيه، أو لا تصل. جرّب الدخول ببريدك من جهاز آخر.`,
    SignInCodesWasted: `رموز دخول كثيرة أُرسلت إلى عناوين جديدة خلال آخر 24 ساعة ولم تُستعمل، وعددها ${status.unusedNewAddressCodes}. ربما يرسلها أحد عمداً إلى عناوين غيره. راجع حد الإرسال في صندوق بريدك.`,
    NewAddressesPaused: `لا يستطيع الزوار الجدد التسجيل الآن: أُرسلت إلى عناوين جديدة خلال آخر ساعة رموز لم تُستعمل، وعددها ${status.unusedNewAddressCodesLastHour}. من لديه حساب يدخل كالمعتاد، وينتهي هذا وحده خلال ساعة. إن كان السبب إقبالاً حقيقياً فاطلب من مزوّد البريد حداً أعلى.`,
    MailAllowanceLow: `اقترب صندوق البريد من حد الإرسال: ${mailUse(status)}. تنتظر الإشعارات الآن، ويبقى الباقي لرموز الدخول. إن تكرر هذا فاطلب من مزوّد البريد حداً أعلى.`,
    DatabaseBackupMissing: "لم تُؤخذ أي نسخة احتياطية من قاعدة البيانات بعد.",
    DatabaseBackupLate: `النسخ الاحتياطي لقاعدة البيانات متوقف. آخر نسخة سليمة: ${last(status.databaseBackupAt)}.`,
    PhotoBackupMissing: "لم تُؤخذ أي نسخة احتياطية من الصور بعد.",
    PhotoBackupLate: `النسخ الاحتياطي للصور متوقف. آخر نسخة سليمة: ${last(status.photoBackupAt)}.`,
    OutsideCopyMissing: "لم تصل أي نسخة احتياطية إلى المكان الذي اخترته خارج الخادم. راجع السبب في السجل كما في القسم 6 من الدليل.",
    OutsideCopyLate: `النسخ الاحتياطية لا تصل إلى خارج الخادم. آخر نسخة وصلت: ${last(status.outsideCopyAt)}.`,
    BackupUntested: `${status.backupTestedAt ? `لم تنجح تجربة استعادة النسخة الاحتياطية منذ ${last(status.backupTestedAt)}` : "لم تنجح أي تجربة لاستعادة النسخة الاحتياطية بعد"}، فقد لا تنفعك النسخ عند الحاجة. جرّبها الآن بالأمر الذي في آخر القسم 6 من الدليل، وهو يعرض السبب ولا يغيّر بيانات الموقع.`,
    UpdateLate: `لم تُحدَّث المنصة منذ ${last(status.updatedAt)}، فقد تنقصها إصلاحات أمنية. نفّذ على الخادم bash deploy/update.sh، وهو يأخذ نسخة احتياطية أولاً. يلزم ذلك مرة كل شهر، ولو لم يصدر جديد.`,
    SiteMonitorStopped: `توقف فحص الموقع من خارج الخادم، وآخر فحص كان ${last(status.monitoredAt)}. لن يصلك تنبيه إن توقف الموقع. افتح المستودع في GitHub، ثم Actions، ثم Site monitor، وفعّله إن كان موقوفاً، ثم اضغط Run workflow.`,
    BackgroundWorkFailing: `${failingWork(status)}. اعرف السبب من سجل الـAPI كما في القسم 7 من الدليل. بعد الإصلاح يختفي كل عمل من هذا التنبيه بعد أول تشغيل ناجح له.`,
    DiskAlmostFull: `مساحة الخادم توشك أن تنفد: ${space(status) ?? "غير معروف"}. إن امتلأ القرص يتوقف الموقع.`,
    PhotoFilesStuck: `ملفات صور محذوفة ما زالت على الخادم وتعذّر حذفها، وعددها ${status.stuckPhotoFiles}.`,
  };
  return status.problems.map((problem) => texts[problem] ?? `مشكلة في الخادم: ${problem}`);
}

/** One line for when all is well. */
export function systemHealthyText(status: SystemStatus): string {
  const at = (label: string, time: string | null | undefined) => (time ? `${label} ${dateFormat.format(new Date(time))}` : null);
  const parts = [at("آخر نسخة احتياطية", status.databaseBackupAt), at("وآخر تجربة ناجحة لاستعادتها", status.backupTestedAt), at("وآخر نسخة خارج الخادم", status.outsideCopyAt), at("وآخر تحديث", status.updatedAt), at("وآخر فحص من خارج الخادم", status.monitoredAt), space(status)];
  return `الخادم سليم: ${parts.filter(Boolean).join(" · ")}.`;
}
