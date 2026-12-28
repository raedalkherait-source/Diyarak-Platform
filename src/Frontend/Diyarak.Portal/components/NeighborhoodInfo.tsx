import Link from "next/link";
import { estimatorHref } from "@/lib/estimator";
import { categoryPluralLabels, governorateLabels, label } from "@/lib/labels";
import { textFor } from "@/lib/pageParams";
import type { PublicListingArea } from "@/lib/types";

interface NeighborhoodInfoProps {
  governorate: string | null;
  district: string | null;
  transactionIntent: string;
  propertyCategory: string;
  area: PublicListingArea | null;
}

const governorateDescriptions: Record<string, string> = {
  Damascus: "العاصمة السورية — مركز تجاري وثقافي، أسعار عقارية مرتفعة نسبياً مع تنوع في الأحياء من الشعبية إلى الراقية.",
  RifDimashq: "محافظة واسعة تحيط بدمشق — أسعار أقل من العاصمة مع خيارات سكنية متنوعة ومشاريع جديدة.",
  Aleppo: "أكبر مدينة سورية صناعياً — سوق عقاري نشط مع إعادة إعمار وفرص استثمارية.",
  Homs: "وسط سوريا — أسعار معتدلة وموقع استراتيجي بين المحافظات.",
  Latakia: "على الساحل السوري — طلب مرتفع على العقارات السياحية والسكنية.",
  Tartus: "ساحلية هادئة — أسعار أقل من اللاذقية مع نمو عقاري مطّرد.",
  Hama: "مدينة تاريخية — سوق عقاري مستقر بأسعار معقولة.",
};

export function NeighborhoodInfo({ governorate, district, transactionIntent, propertyCategory, area }: NeighborhoodInfoProps) {
  if (!governorate) return null;
  const kinds = label(categoryPluralLabels, propertyCategory) || "إعلانات";
  const govLabel = label(governorateLabels, governorate);
  const estimator = estimatorHref(governorate, district, propertyCategory, area);
  const search = (place: Record<string, string>) => `/search?${new URLSearchParams({ transactionIntent, propertyCategory, ...place })}`;
  const description = textFor(governorateDescriptions, governorate);

  return (
    <section className="panel neighborhood-info">
      <h2>عن المنطقة</h2>
      {description ? <p>{description}</p> : null}
      <div className="neighborhood-links">
        <Link href={search({ governorate })}>
          {kinds} أخرى في {govLabel}
        </Link>
        {district ? (
          <Link href={search({ governorate, district })}>
            {kinds} في {district}
          </Link>
        ) : null}
        <Link href={`/prices?governorate=${encodeURIComponent(governorate)}`}>
          أسعار العقارات في {govLabel}
        </Link>
        {estimator ? <Link href={estimator} rel="nofollow">تقدير قيمة عقار كهذا في {govLabel}</Link> : null}
      </div>
    </section>
  );
}
