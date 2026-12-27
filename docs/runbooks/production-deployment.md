# دليل النشر والتشغيل في الإنتاج

يشرح هذا الدليل تشغيل منصة ديارك على خادم واحد باستخدام Docker. القرار المعماري موثّق في ADR-0060.

## المكوّنات

```
الإنترنت ──► Caddy (HTTPS تلقائي) ──► portal (Next.js) ──► api (.NET) ──► PostgreSQL
                     └──────────────────────────────────► api (للتطبيقات لاحقاً)
migrations: تُطبَّق تلقائياً قبل تشغيل الـAPI في كل نشر
backup: نسخة يومية من قاعدة البيانات والصور مع حذف الأقدم من 14 يوماً
```

## 1. متطلبات الخادم

- **نظام التشغيل:** Ubuntu 24.04 أو أحدث، مع Docker Engine و Docker Compose v2.
- **الحد الأدنى للبداية:** معالجان (vCPU)، وذاكرة 4 GB، ومساحة SSD بحجم 40 GB.
- **المنافذ المفتوحة:** 80 و443 فقط. لا تفتح منفذ قاعدة البيانات (5432).
- **عند اختيار مزوّد الاستضافة وشبكة CDN:** تأكد أن شروط استخدامهما تسمح بخدمة مستخدمين في سوريا.

## 2. النطاق (DNS)

نطاق المنصة هو `diyarak.app`. أنشئ في لوحة مسجّل النطاق السجلات التالية، وكلها تشير إلى عنوان IP الخادم. أضف `AAAA` بالأسماء نفسها إذا كان للخادم عنوان IPv6:

| النوع | الاسم | القيمة | الاستخدام |
|---|---|---|---|
| `A` | `@` | عنوان IP الخادم | الموقع `diyarak.app` |
| `A` | `www` | عنوان IP الخادم | يُحوَّل تلقائياً إلى `diyarak.app` |
| `A` | `api` | عنوان IP الخادم | الـAPI `api.diyarak.app` |

يحصل Caddy على شهادات HTTPS ويجدّدها تلقائياً بمجرد أن يشير النطاق إلى الخادم.

> نطاقات `.app` تعمل عبر HTTPS فقط، فالمتصفحات ترفض فتحها عبر HTTP. لذلك لن يفتح الموقع قبل أن يصدر Caddy الشهادة. تأكد أن المنفذين 80 و443 مفتوحان قبل التشغيل الأول.

للتحقق من أن السجلات وصلت قبل التشغيل:

```bash
dig +short diyarak.app www.diyarak.app api.diyarak.app
```

### خرائط المواقع

تعرض الخرائط بلاطات OpenStreetMap العامة افتراضياً. هذا يكفي للإطلاق والزيارات القليلة، لكن سياسة استخدام OpenStreetMap تطلب ممن تكثر زياراته استخدام مزوّد بلاطات خاص به. عند ازدياد الزيارات:

1. أنشئ حساباً لدى مزوّد بلاطات، مثل MapTiler أو Stadia Maps.
2. ضع رابط البلاطات في `MAP_TILE_URL` داخل `deploy/.env`.
3. ضع نص حقوق الخريطة الذي يطلبه المزوّد في `MAP_ATTRIBUTION`.
4. أعد تشغيل `portal` لتطبيق الإعداد. لا حاجة لإعادة البناء.

لا يرى الزوار الموقع الدقيق للعقار أبداً، بل منطقة تقريبية بنصف قطر 500 متر (ADR-0065).

### تنبيهات البحث المحفوظ برسائل SMS

هذه التنبيهات مطفأة افتراضياً، لأن كل رسالة مدفوعة. لتفعيلها:

1. ضع `SavedSearchAlerts__Enabled=true` في `deploy/api.env`.
2. اضبط `SavedSearchAlerts__PortalUrl` على عنوان الموقع.
3. تأكد أن مزوّد الرسائل يستخدم `{message}` في إعداداته، فـTwilio مثلاً يستخدمه.

بعد التفعيل يتلقى المستخدم الذي فعّل التنبيه رسالة واحدة يومياً على الأكثر، بين الساعة 10 صباحاً و8 مساءً بتوقيت دمشق (ADR-0070).

### إشعار المعلن بقرارات الإدارة برسائل SMS

يصل المعلن إشعار حين توقف الإدارة إعلانه، وحين تراجعه فتبقيه موقوفاً أو تعيد نشره. ويصل صاحب المكتب العقاري إشعار حين تقبل الإدارة توثيق مكتبه أو ترفضه، وحين تفعّل له باقة أو تلغيها (ADR-0096)، وقبل أسبوع من انتهاء باقته (ADR-0163). إن كانت لمعلن واحد إعلانات عدة تنتظر تأكيده أو توقف عرضها، تصله رسالة واحدة بعددها.

كل رسالة مدفوعة. الإشعارات مفعّلة في `deploy/api.env.example`، لأن إيقاف الإعلانات غير المؤكدة يحتاجها (ADR-0182). إن كان ملف `deploy/api.env` على خادمك أقدم من ذلك:

1. ضع فيه `OwnerNotices__Enabled=true`.
2. اضبط `OwnerNotices__PortalUrl` على عنوان الموقع.
3. فعّلها على نسخة واحدة فقط من الـAPI.

تُرسل الرسائل بين الساعة 9 صباحاً و9 مساءً بتوقيت دمشق. القرار المتخذ ليلاً ينتظر حتى الصباح. الإشعار الذي ينتظر أكثر من 72 ساعة لا يُرسل، فلا تصل رسائل قديمة بعد تفعيل الميزة (ADR-0094).

### تذكير المشرفين

تصل كل مشرف رسالة واحدة في اليوم على الأكثر، حين ينتظر شيء في `/admin` (ADR-0207)، بين الساعة 10 صباحاً و9 مساءً بتوقيت دمشق. كل رسالة مدفوعة. إن كان ملف `deploy/api.env` على خادمك أقدم من ذلك:

1. ضع فيه `ModeratorReminders__Enabled=true`.
2. اضبط `ModeratorReminders__PortalUrl` على عنوان الموقع.

لإيقافها ضع `ModeratorReminders__Enabled=false`.

### إيقاف الإعلانات التي لا يؤكدها أصحابها

الإعلان الذي لم يؤكد صاحبه منذ 60 يوماً أنه ما زال متاحاً يتوقف عرضه مؤقتاً. قبل ذلك بأسبوع على الأقل تصل صاحبه رسالة تطلب التأكيد، ويستطيع بعد الإيقاف إعادة عرضه بضغطة (ADR-0110). هذا مفعّل في `deploy/api.env.example` (ADR-0182). على خادم أقدم ضع في `deploy/api.env`:

1. `OwnerNotices__Enabled=true`، وإلا لا يعمل الـAPI.
2. `ListingExpiry__Enabled=true`.
3. `ListingExpiry__AfterDays=60`.

لإيقاف ذلك ضع `ListingExpiry__Enabled=false`.

### حماية رصيد الرسائل

كل رمز دخول رسالة مدفوعة. لذلك يستلم الرقم الواحد 10 رموز في اليوم على الأكثر. وإن أُرسل 100 رمز إلى أرقام جديدة خلال ساعة ولم تُستعمل، تنتظر الأرقام الجديدة حتى تمر ساعة. من لديه حساب يدخل دائماً (ADR-0123).

إن نبّهتك `/admin` إلى رموز كثيرة لم تُستعمل، فراجع رصيدك عند مزوّد الرسائل، واطلب منه منع الإرسال إلى دول لا تحتاجها. وإن كان السبب إقبالاً حقيقياً، فارفع `Authentication__Phone__UnusedNewNumberCodesPerHour` في `deploy/api.env`.

### حذف رموز الدخول والجلسات المنتهية

تحذف كل نسخة من الـAPI، مرة كل ساعة، رموز الدخول التي مضى يوم على طلبها، والجلسات التي مضى يوم على انتهائها أو على الخروج منها. صفحة الخصوصية تَعِد بذلك، لذا يعمل الحذف افتراضياً ولا يحتاج إعداداً. يمكن تشغيله على كل النسخ معاً (ADR-0097).

أول حذف يجري بعد ساعة من تشغيل الـAPI. إن تراكمت بيانات كثيرة قبل ذلك فتُحذف في الدورة الأولى على دفعات من ألف صف. لإيقافه ضع `SignInDataCleanup__Enabled=false`، وعندها يجب تعديل صفحة الخصوصية.

### إعادة محاولة حذف ملفات الصور

حين تُحذف صورة أو مسودة أو حساب تُحذف ملفات الصور فوراً. وإن تعذّر حذف ملف، لأن القرص لا يستجيب مثلاً، يبقى اسمه في جدول `market.photo_file_deletions`، وتعيد كل نسخة من الـAPI المحاولة مرة كل ساعة. كذلك تُحذف ملفات عمليات الرفع التي انقطعت في منتصفها. يعمل هذا افتراضياً ولا يحتاج إعداداً (ADR-0116).

إن ظهر في السجل `files could not be deleted and stay queued` في أكثر من دورة فافحص مجلد الصور: صلاحياته ومساحة القرص. لا تحذف صفوف الجدول يدوياً، فهي السجل الوحيد لهذه الملفات.

## 3. التثبيت لأول مرة

```bash
git clone https://github.com/raedalkherait-source/Diyarak-Platform.git
```

```bash
cd Diyarak-Platform
```

```bash
bash deploy/setup.sh
```

ينشئ هذا الأمر الملفين `deploy/.env` و`deploy/api.env`، وفيهما كلمة مرور جديدة لقاعدة البيانات ومفتاح جديد لتوقيع الجلسات، ثم يعدّد ما بقي عليك (ADR-0187). عدّل الملفين:

- **`deploy/.env`:** بريدك في `ACME_EMAIL`، لإشعارات الشهادات. النطاقان مضبوطان مسبقاً على `diyarak.app` و`api.diyarak.app`.
- **`deploy/api.env`:**
  - إعدادات مزوّد الرسائل `Messaging__Sms__Http__*` حسب توثيق المزوّد. ارجع إلى قسم «SMS gateway» في `development.md`.
  - أرقام المشرفين في `Moderation__ModeratorPhoneNumbers__0` وما بعده.
  - حساباتك الحقيقية في `Payments__Methods__*`، فهذا النص يراه من يريد تمييز إعلانه. ضع `#` أول سطر الطريقة التي لا تستخدمها.

ثم أعد الأمر نفسه. كل سطر يبدأ بـ`✗` يجب إصلاحه قبل التشغيل، والسطر الذي يبدأ بـ`!` تنبيه للمراجعة. يفحص الأمر أيضاً Docker والمنافذ والذاكرة والنطاقات، ولا يغيّر ملفاً موجوداً ولا يطبع سراً، فأعده متى شئت:

```bash
bash deploy/setup.sh
```

الملفان مقروءان لمستخدمك فقط ومُستثنيان في `.gitignore`. لا تضفهما إلى git، واحفظ نسخة منهما في مكان آمن خارج الخادم.

حين يقول «كل شيء جاهز» شغّل المنصة:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env up -d --build
```

تحقق من الحالة:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env ps
```

النتيجة المتوقعة:

- `migrations` في حالة `Exited (0)`.
- `postgres` و`api` و`portal` في حالة `healthy`.
- `caddy` و`backup` في حالة `Up`.

اختبر من جهازك:

```bash
curl -s https://api.diyarak.app/health/ready
```

ثم افتح `https://diyarak.app`، وسجّل الدخول برقم مشرف، وافتح `/admin`.

## 4. نشر تحديث

خذ نسخة احتياطية أولاً، قبل `git pull`. إن انتهى الأمر بخطأ فلا تكمل التحديث:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env exec backup sh /scripts/backup.sh once
```

```bash
git pull
```

ثم نزّل أحدث إصلاحات PostgreSQL وCaddy، وابنِ صور المنصة فوق أحدث إصلاحات .NET وNode.js. لا يتغير الموقع أثناء هذين
الأمرين. إن فشل أحدهما فلا تكمل:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env pull --ignore-buildable
```

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env build --pull
```

ثم شغّل الجديد:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env up -d
```

خطوات التشغيل بالترتيب:

1. يُعاد تشغيل PostgreSQL إن صدر له إصلاح، ويتوقف الموقع أثناء ذلك لحظات.
2. تُطبَّق الـmigrations الجديدة.
3. إن فشلت الـmigrations، لا يتغيّر الـAPI.
4. إن نجحت، يُعاد تشغيل الـAPI ثم الواجهة.

**كرّر هذا القسم مرة كل شهر على الأقل، حتى إن لم يصدر جديد للمنصة.** الأمر `up -d --build` وحده يعيد استعمال ما نزّله
الخادم أول مرة، فلا تصل إليه الإصلاحات الأمنية (ADR-0171).

بعد نجاح التحديث احذف ما بقي من بناء الإصدارات السابقة، فكل تحديث يترك منه على القرص. لا يمسّ هذا البيانات ولا
الصور ولا النسخ الاحتياطية:

```bash
docker image prune -f
```

```bash
docker builder prune -f --filter until=168h
```

أثناء ذلك تنتظر طلبات الزوار بضع ثوانٍ بدل أن تفشل (ADR-0152).

إعدادات Caddy في المجلد `deploy/caddy`، ويأخذ Caddy تعديلاتها وحده بعد `git pull`. إن كان في الملف خطأ بقيت
الإعدادات القديمة، وظهر الخطأ في السجل:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env logs --tail 50 caddy
```

## 5. الرجوع إلى إصدار سابق

```bash
git checkout <الإصدار-السابق>
```

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env up -d --build
```

إن كان الإصدار الجديد قد أضاف migrations غيّرت شكل البيانات، فاستعد نسخة احتياطية من قبل النشر (القسم 6). لا تعتمد على الرجوع بالكود وحده.

## 6. النسخ الاحتياطي والاستعادة

- النسخ موجودة في volume اسمه `diyarak_backups`:
  - قاعدة البيانات في `db/`.
  - الصور في `media/`: مجلد كامل لكل نسخة. الصورة التي لم تتغير تُخزَّن مرة واحدة مهما تعددت النسخ (ADR-0118).
- **انسخها دورياً إلى مكان خارج الخادم.** النسخة على الخادم نفسه لا تحميك إن تعطّل الخادم.

يجمع الأمر التالي أحدث نسخة من القاعدة ومن الصور في ملف واحد. انقله بعدها إلى خارج الخادم:

```bash
docker run --rm -v diyarak_backups:/backups:ro postgres:17-alpine sh -c 'cd /backups && tar -cf - "$(ls -d db/*.dump | tail -n 1)" "$(ls -d media/media-* | tail -n 1)" $(ls erased-accounts 2>/dev/null)' > diyarak-backup.tar
```

عرض النسخ الموجودة:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env exec backup ls -la /backups/db /backups/media
```

حالة النسخ الاحتياطي (`healthy` تعني أن آخر نسخة من القاعدة ومن الصور حديثة):

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env ps backup
```

إن ظهرت `unhealthy` فاقرأ السبب:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env logs --tail 50 backup
```

النسخة التي تفشل تُعاد محاولتها كل ساعة. وما دام النسخ يفشل تبقى آخر نسخة سليمة ولو تجاوزت 14 يوماً (ADR-0117).

### استعادة قاعدة البيانات

أوقف الـAPI والواجهة أولاً:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env stop api portal
```

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env exec backup sh /scripts/backup.sh restore /backups/db/diyarak-<التاريخ>.dump
```

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env up -d
```

- تُستعاد النسخة في قاعدة جديدة ثم تحل محل الحالية. إن فشلت الاستعادة لا يتغير شيء.
- تبقى القاعدة السابقة باسم يبدأ بـ`diyarak_replaced_`، ويطبع الأمر اسمها. احذفها بعد التأكد من عمل الموقع، ففيها بيانات المستخدمين:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env exec backup dropdb <اسم-القاعدة-السابقة>
```

- الحسابات التي حُذفت بعد أخذ النسخة تعود معها، فيحذفها الـAPI من جديد عند تشغيله، ويكتب عددها في السجل (ADR-0164). يعتمد في ذلك على الملف `erased-accounts` في مجلد النسخ، وفيه أرقام عشوائية فقط.
- الأجهزة التي خرج منها أصحابها تبقى خارجة، والمشرف الذي أُزيل يبقى مُزالاً، ومن كان مسجلاً يبقى مسجلاً.
- **كل ما عدا ذلك يعود كما كان وقت النسخة**: إعلان أوقفته يعود منشوراً، ودفعة أكدتها تعود بانتظار التأكيد. يعرض الأمر التالي قرارات الإدارة من القاعدة السابقة لتعيدها، فضع مكان `<وقت-النسخة>` وقتاً مثل `2026-12-26 03:00Z`:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env exec backup psql -d <اسم-القاعدة-السابقة> -c "SELECT occurred_at, action, subject_type, subject_id, note, details FROM market.moderation_log WHERE occurred_at > '<وقت-النسخة>' ORDER BY occurred_at"
```

- إن طبع أمر الاستعادة تحذيراً (`WARNING`) بأن الأجهزة والمشرفين كما في النسخة، فأنهِ كل الجلسات، ثم راجع قائمة المشرفين. سيدخل الجميع برمز جديد:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env exec backup psql -c "DELETE FROM identity.user_sessions"
```

### استعادة الصور

تعيد هذه الخطوة ملفات الصور من النسخة ولا تحذف الصور الأحدث منها:

```bash
docker run --rm -v diyarak_media:/media -v diyarak_backups:/backups:ro postgres:17-alpine cp -a /backups/media/media-<التاريخ>/. /media/
```

النسخ المأخوذة قبل ADR-0118 ملفات تنتهي بـ`.tar.gz`، وتُستعاد هكذا:

```bash
docker run --rm -v diyarak_media:/media -v diyarak_backups:/backups:ro postgres:17-alpine tar -xzf /backups/media/media-<التاريخ>.tar.gz -C /media
```

### تجربة الاستعادة

**جرّبها مرة كل شهر على الأقل.** نسخة احتياطية لم تُجرَّب استعادتها لا يمكن الاعتماد عليها. يستعيد هذا الأمر أحدث نسخة في قاعدة مؤقتة ثم يحذفها، ولا يمس الموقع:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env exec backup sh /scripts/backup.sh verify
```

## 7. المراقبة اليومية

السجلات:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env logs --tail 200 api
```

ما يجب متابعته:

- **فشل إرسال الرموز:** أخطاء `identity.phone.delivery_failed` المتكررة تعني مشكلة لدى مزوّد الرسائل أو في رصيدك عنده.
- **حالة النظام:** تعرض `/admin` في أعلاها آخر نسخة احتياطية والمساحة الحرة، وتنبّه إن تأخر النسخ أو قارب القرص الامتلاء أو تعذّر حذف ملفات صور (ADR-0119)، أو كانت رموز الدخول لا تُرسل أو لا يستعملها أحد (ADR-0120).
- **النسخ الاحتياطي:** يجب أن تكون حاوية `backup` بحالة `healthy` (القسم 6).
- **مساحة القرص:** الصور تكبر مع الوقت، ومعها نسختها الاحتياطية بالحجم نفسه تقريباً.
- **صفحات تعطلت عند الزوار:** تظهر في صفحة المراجعة خلال آخر 24 ساعة، بلا أي بيانات عن الزائر (ADR-0168). نص العطل في سجل البوابة:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env logs portal | grep "failed in a browser"
```

- **السجلات:** يحتفظ Docker بآخر 100 MB لكل حاوية ويحذف الأقدم (ADR-0153). استعلامات قاعدة البيانات الناجحة لا تُسجَّل.
  لإظهارها مؤقتاً أضف إلى `deploy/api.env` السطر
  `Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=Information`.
- **بلاغات المستخدمين:** راجعها يومياً من `/admin`.

### التنبيه عند توقف الموقع

يفحص GitHub الموقع من خارج الخادم كل ربع ساعة تقريباً (ADR-0121): هل يفتح الموقع، وهل يصل الـAPI إلى قاعدة البيانات، وهل شهادة الأمان سارية. عند أي مشكلة يفتح مشكلة (Issue) في المستودع ويسندها إليك، فتصلك رسالة بريد. يغلقها وحده حين يعود كل شيء إلى العمل.

لا يعمل الفحص قبل تفعيله. بعد أن يفتح الموقع لأول مرة:

1. افتح المستودع في GitHub، ثم **Settings**، ثم **Secrets and variables**، ثم **Actions**، ثم تبويب **Variables**.
2. أضف المتغيرين `PORTAL_DOMAIN` (مثل `diyarak.app`) و`API_DOMAIN` (مثل `api.diyarak.app`)، بالقيم نفسها في `deploy/.env`.
3. افتح **Actions**، ثم **Site monitor**، ثم **Run workflow**. يجب أن ينتهي التشغيل باللون الأخضر دون فتح مشكلة.

قبل صيانة طويلة، أوقف الفحص من الصفحة نفسها بخيار **Disable workflow**، وأعد تفعيله بعدها. ويوقفه GitHub وحده إن مرّ 60 يوماً دون أي تغيير في المستودع.

إن وصلك تنبيه، فابدأ بحالة الحاويات على الخادم ثم بالسجلات:

```bash
docker compose -f deploy/compose.production.yaml --env-file deploy/.env ps
```

## 8. ملاحظات أمنية

- **الأسرار موجودة فقط في `deploy/.env` و`deploy/api.env` على الخادم**: كلمة مرور قاعدة البيانات، ومفتاح توقيع الجلسات، ومفتاح مزوّد الرسائل.
- **تغيير `Authentication__Phone__SigningKey` يُخرج جميع المستخدمين.** استخدمه إن شككت بتسريب المفتاح.
- **الـAPI لا يثق بعنوان IP يرسله الزائر.** يقبل العنوان المُمرَّر فقط من داخل شبكة Docker الداخلية `172.28.0.0/24`، وCaddy يكتب هذا العنوان بنفسه.

## 9. ما يلزم لاحقاً عند نمو المنصة

- **تخزين الصور:** نقلها إلى تخزين كائنات متوافق مع S3، مع CDN أمامه.
- **قاعدة البيانات:** خادم مستقل مع نسخ احتياطية مُدارة.
- **المراقبة:** أداة لتجميع السجلات، ومراقبة توفر الخدمة كل دقيقة بدلاً من ربع ساعة.
- **زوار كثيرون في الوقت نفسه:** على 4 أنوية خدم الموقع نحو 140 صفحة في الثانية بلا أخطاء (ADR-0150). الحد هو
  البوابة، لأنها ترسم الصفحات على نواة واحدة، فأول توسيع هو تشغيل نسخة ثانية منها.
- **اتصالات قاعدة البيانات:** يفتح الـ API حتى 40 اتصالاً، ويقبل PostgreSQL 100. لتغيير الحد أضف
  `;Maximum Pool Size=...` إلى نص الاتصال، ومع ثلاث نسخ من الـ API ارفع `max_connections`.
