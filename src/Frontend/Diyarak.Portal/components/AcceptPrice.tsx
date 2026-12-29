import { acceptPrice } from "@/app/admin/actions";
import { ActionForm } from "@/components/ActionForm";
import type { UnusualPrice } from "@/lib/unusualPrices";

/** Leaves the unusual price that is shown beside it (ADR-0272). */
export function AcceptPrice({ item }: { item: UnusualPrice }) {
  if (!item.price.currency) return null;
  return (
    <ActionForm action={acceptPrice.bind(null, item.listingId, item.transactionIntent, item.price.currency, item.pricePerSquareMeter)}>
      <button className="button secondary" type="submit">السعر صحيح</button>
    </ActionForm>
  );
}
