import type { Metadata } from "next";
import Link from "next/link";
import { breadcrumbStructuredData } from "@/lib/seo";
import { jsonForScript } from "@/lib/site";
import { publishingRulesHref } from "@/lib/terms";

const description = "كيف تعاين عقاراً وتتحقق من صاحبه وأوراقه قبل الدفع، وكيف تعرف الإعلان المحتال.";

export const metadata: Metadata = {
  title: "نصائح الأمان",
  description,
  alternates: { canonical: "/safety" },
  openGraph: { title: "نصائح الأمان — ديارك", description },
};

/** Linked from beside the numbers (ADR-0312). */
export default function SafetyPage() {
  return (
    <div className="container section narrow privacy-page">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        { name: "نصائح الأمان" },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        <span>نصائح الأمان</span>
      </nav>
      <h1>نصائح الأمان</h1>
      <p>ديارك يعرض الإعلانات، ولا يعاين العقارات ولا يتحقق من أوراقها ولا من أرقام المعلنين. هذه الخطوات تحميك.</p>

      <section>
        <h2>قبل أن تدفع</h2>
        <ol>
          <li><strong>عاين العقار بنفسك</strong>، أو أرسل من تثق به إن كنت بعيداً. لا تكفي الصور ولا مقطع الفيديو.</li>
          <li><strong>تأكد ممن يعرضه:</strong> اطلب هويته، وقارن الاسم باسم المالك في الأوراق. إن كان وكيلاً فاطلب الوكالة، وتأكد أنها ما زالت سارية.</li>
          <li><strong>تحقق من الملكية لدى الجهة الرسمية</strong>، لا من صورة على الهاتف. اسأل أيضاً عن أي رهن أو حجز أو شريك.</li>
          <li><strong>استعن بمحامٍ عند الشراء.</strong> تختلف أنواع الملكية، وتختلف معها الأوراق المطلوبة.</li>
          <li><strong>ادفع مقابل عقد موقّع أو إيصال</strong> فيه الأسماء والمبلغ والتاريخ، وبحضور شاهد إن دفعت نقداً.</li>
        </ol>
      </section>

      <section>
        <h2>علامات تدعو إلى الحذر</h2>
        <ul>
          <li>يطلب عربوناً أو تحويلاً «لحجز العقار» قبل أن تعاينه.</li>
          <li>السعر أقل بكثير من <Link href="/prices">أسعار المنطقة</Link>.</li>
          <li>يقول إنه مسافر ولا يستطيع أحد أن يريك العقار.</li>
          <li>يستعجلك لأن «مشترياً آخر ينتظر».</li>
          <li>يرفض أن يريك الأوراق، أو يرسل صوراً غير واضحة لها.</li>
          <li>الموقع أو الصور لا تطابق ما يقوله.</li>
        </ul>
      </section>

      <section>
        <h2>حسابك ورسائل باسم ديارك</h2>
        <ul>
          <li>رمز الدخول لك وحدك. لا يطلبه منك فريق ديارك أبداً، ومن يطلبه يريد الدخول إلى حسابك.</li>
          <li>لا يستلم ديارك ثمن عقار ولا عربوناً، ولا يحجز عقاراً لأحد. من يقول ذلك محتال.</li>
          <li>إن شككت في رسالة، فلا تضغط روابطها. افتح الموقع بنفسك، أو <Link href="/contact">راسلنا</Link>.</li>
        </ul>
      </section>

      <section>
        <h2>إن كنت صاحب العقار</h2>
        <ul>
          <li>لا تضع صور الهوية أو أوراق الملكية في الإعلان، ولا ترسلها إلى من لم تقابله.</li>
          <li>ليكن معك شخص آخر عند معاينة العقار، ولا تترك فيه أشياء ثمينة.</li>
          <li>لا تسلّم المفتاح ولا توقّع على استلام المبلغ قبل أن يصلك كاملاً.</li>
        </ul>
      </section>

      <section>
        <h2>إن رأيت إعلاناً مريباً</h2>
        <p>
          اضغط «الإبلاغ عن هذا الإعلان» في آخر صفحته واختر «احتيال أو نصب». لا يعرف المعلن من أبلغ عنه. يوقف المشرفون
          ما يخالف <Link href={publishingRulesHref}>شروط النشر</Link>. وإن دفعت مبلغاً لمحتال فاحتفظ بالرسائل والإيصالات، وأبلغ الشرطة أيضاً.
        </p>
      </section>
    </div>
  );
}
