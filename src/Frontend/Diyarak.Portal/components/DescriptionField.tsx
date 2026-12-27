import { maximumDescription } from "@/lib/listingForm";

/** The publisher's own words about the property, in the forms for a new and for a saved listing (ADR-0218). */
export function DescriptionField({ value, error }: { value: string; error: React.ReactNode }) {
  return (
    <label className="field wide">
      وصف العقار (اختياري)
      <textarea
        name="description"
        rows={6}
        dir="auto"
        maxLength={maximumDescription}
        defaultValue={value}
        placeholder="مثال: البناء حديث مع مصعد، والشقة مشمسة وقريبة من المدارس والسوق."
      />
      <span className="notice">اذكر ما لا يظهر في الصور والحقول الأخرى. لا تكتب رقم هاتفك هنا، فالزوار يصلون إليك بزر التواصل.</span>
      {error}
    </label>
  );
}
