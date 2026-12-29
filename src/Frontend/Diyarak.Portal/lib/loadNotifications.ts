import "server-only";
import { managementFetch, type ApiResult } from "./managementApi";
import { awaitingConfirmation, myListingsApiPath } from "./myListings";
import { notificationsFrom, type DecisionNews, type FavoriteNews, type FeaturedNews, type Notification, type ReviewNews, type QuotaInfo, type SearchNews, type WaitingListings } from "./notifications";

/** Everything that the bell tells the signed-in person. What does not answer now is left out. A page that needs the quota itself shares its call. */
export async function loadNotifications(quotaCall: Promise<ApiResult<QuotaInfo>> = managementFetch<QuotaInfo>("/api/market/quota")): Promise<Notification[]> {
  const [searches, reviews, favorites, featured, decisions, waiting, quota] = await Promise.all([
    managementFetch<{ items: SearchNews[] }>("/api/market/saved-searches"),
    managementFetch<ReviewNews>("/api/market/reviews/news"),
    managementFetch<FavoriteNews>("/api/market/favorites/news"),
    managementFetch<FeaturedNews>("/api/market/payments/news"),
    managementFetch<DecisionNews>("/api/market/decisions/news"),
    managementFetch<WaitingListings>(myListingsApiPath({ status: awaitingConfirmation, text: "", page: 1 })),
    quotaCall,
  ]);
  return notificationsFrom(
    searches.ok ? searches.value.items : [],
    reviews.ok ? reviews.value : { received: [], answers: [] },
    favorites.ok ? favorites.value : { priceChanges: [], ended: [] },
    featured.ok ? featured.value : { items: [] },
    decisions.ok ? decisions.value : { items: [] },
    waiting.ok ? waiting.value : { items: [], total: 0 },
    quota.ok ? quota.value : null,
    new Date(),
  );
}
