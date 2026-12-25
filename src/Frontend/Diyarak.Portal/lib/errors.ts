/** Arabic messages for API problem codes shown in the publisher dashboard. */
const messages: Record<string, string> = {
  "identity.phone.invalid_phone_number": "رقم الهاتف غير صالح.",
  "identity.phone.invalid_code_format": "الرمز يجب أن يتكون من 6 أرقام.",
  "identity.phone.too_many_requests": "طلبت رموزاً كثيرة. انتظر 15 دقيقة ثم حاول مجدداً.",
  "identity.phone.verification_failed": "الرمز غير صحيح أو منتهي الصلاحية. اطلب رمزاً جديداً.",
  "identity.phone.concurrent_modification": "حدث تعارض. حاول مرة أخرى.",
  "identity.phone.delivery_failed": "تعذر إرسال رسالة الرمز حالياً. حاول بعد دقائق.",
  "identity.phone.daily_limit_reached": "وصل هذا الرقم إلى الحد اليومي لرموز الدخول. حاول غداً.",
  "identity.phone.new_numbers_paused": "الطلبات على رموز الدخول كثيرة جداً الآن، فأوقفنا إرسالها إلى الأرقام الجديدة مؤقتاً. حاول بعد ساعة.",
  "market.property.invalid_create_request": "بعض بيانات العقار غير صالحة. راجع الحقول.",
  "market.property.invalid_update": "بعض بيانات العقار غير صالحة. راجع الحقول.",
  "market.property.concurrent_modification": "تغيّرت تفاصيل العقار في مكان آخر. حدّث الصفحة وحاول مجدداً.",
  "market.listing.invalid_patch": "بعض بيانات الإعلان غير صالحة.",
  "market.listing.concurrent_modification": "تغيّر الإعلان في مكان آخر. حدّث الصفحة وحاول مجدداً.",
  "market.listing.cannot_edit": "لا يمكن تعديل إعلان منتهٍ.",
  "market.listing_status.invalid_transition": "لا يمكن تنفيذ هذا التغيير على حالة الإعلان الحالية.",
  "market.listing_status.concurrent_modification": "تغيّر الإعلان في مكان آخر. حدّث الصفحة وحاول مجدداً.",
  "market.listing.cannot_publish": "أكمل بيانات الإعلان (نوع العرض، العنوان، السعر) قبل النشر.",
  "market.listing.quota_exceeded": "وصلت إلى حد الإعلانات النشطة في باقتك. أنهِ إعلاناً منشوراً أو اشترك في باقة أكبر.",
  "market.listing.contact_phone_not_verified": "يجب تسجيل الدخول برقم هاتف موثّق لتفعيل التواصل.",
  "market.listing_photo.too_large": "حجم الصورة أكبر من 10 ميغابايت.",
  "market.listing_photo.unsupported_format": "الصيغ المدعومة: JPEG و PNG و WebP.",
  "market.listing_photo.invalid_image": "الملف ليس صورة صالحة.",
  "market.listing_photo.too_many_pixels": "أبعاد الصورة كبيرة جداً: حتى 50 ميغابكسل، و12 ميغابكسل لصور PNG. صغّرها أو احفظها بصيغة JPEG.",
  "market.listing_photo.limit_reached": "وصلت إلى الحد الأقصى (30 صورة).",
  "market.listing_photo.listing_not_editable": "لا يمكن تعديل صور إعلان منتهٍ.",
  "market.listing_photo.concurrent_modification": "حدث تعارض أثناء الرفع. حاول مجدداً.",
  "market.listing_photo.invalid_order": "تعذّر تغيير ترتيب الصور. حدّث الصفحة وحاول مجدداً.",
  "market.listing_photo.order_outdated": "تغيّرت الصور في مكان آخر. حدّث الصفحة وحاول مجدداً.",
  "market.contractor.already_exists": "لديك ملف مقاول بالفعل. عدّله من هذه الصفحة.",
  "market.contractor.cannot_delete_published": "ألغِ نشر الملف قبل حذفه.",
  "market.contractor.concurrent_modification": "تغيّر الملف في مكان آخر. حدّث الصفحة وحاول مجدداً.",
  "market.contractor.invalid_request": "بعض بيانات الملف غير صالحة. راجع الاسم ورقم الهاتف.",
  "market.contractor.not_found": "لم نجد ملف المقاول. حدّث الصفحة.",
  "market.import.invalid_request": "لا توجد إعلانات في هذا الملف.",
  "market.import.not_an_agency": "الاستيراد متاح للمكاتب العقارية. أنشئ صفحة لمكتبك أولاً.",
  "market.import.too_many_rows": "في الملف أكثر من 200 إعلان. قسّمه إلى ملفات أصغر.",
  "market.import.file_required": "اختر ملف Excel أو CSV.",
  "market.import.file_too_large": "حجم الملف يجب ألا يتجاوز 2 ميغابايت.",
  "market.import.unreadable_file": "لم نستطع قراءة الملف. في Excel اختر «حفظ باسم» ثم صيغة xlsx، بلا كلمة مرور.",
  "market.import.missing_columns": "ينقص الملف عمود مطلوب: نوع العقار، نوع العرض، صفة المعلن، عنوان الإعلان، المدينة. انسخ أسماء الأعمدة من الملف الجاهز.",
  "market.import.unclosed_quote": "في الملف علامة اقتباس بلا نهاية. احذفها أو أكملها ثم ارفع الملف مجدداً.",
  "market.offplan.concurrent_modification": "تغيّر المشروع في مكان آخر. حدّث الصفحة وحاول مجدداً.",
  "market.offplan.invalid_request": "بعض بيانات المشروع غير صالحة. راجع الحقول ونطاق السعر.",
  "market.offplan.invalid_transition": "لا يمكن تنفيذ هذا الآن. ألغِ نشر المشروع قبل حذفه.",
  "market.offplan.not_an_agency": "المشاريع على المخطط متاحة للمكاتب العقارية فقط.",
  "market.offplan.not_found": "لم نجد المشروع. حدّث الصفحة.",
  "moderation.moderator.invalid_request": "رقم الهاتف غير صالح. اكتبه مثل 0933123456 أو +963933123456.",
  "moderation.moderator.account_not_found": "لم يسجّل أحد الدخول إلى ديارك بهذا الرقم بعد. اطلب من صاحبه تسجيل الدخول مرة ثم أضفه.",
  "moderation.moderator.already_moderator": "صاحب هذا الرقم مشرف أصلاً.",
  "moderation.moderator.not_found": "لم يعد هذا الحساب مشرفاً. حدّث الصفحة.",
  confirm_required: "أكّد الحذف بوضع علامة في المربع أولاً.",
};

export function errorMessage(code: string | null | undefined, status?: number): string {
  const known = code && Object.hasOwn(messages, code) ? messages[code] : undefined;
  if (known) return known;
  if (status === 429) return "طلبات كثيرة. انتظر قليلاً ثم حاول مجدداً.";
  if (status === 404) return "العنصر غير موجود.";
  if (status === 502 || status === 503 || status === 504) return "تعذر الاتصال بالخدمة حالياً. حاول مرة أخرى بعد قليل.";
  return "حدث خطأ غير متوقع. حاول مرة أخرى.";
}
