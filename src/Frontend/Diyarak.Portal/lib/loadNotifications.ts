import "server-only";
import { managementFetch } from "./managementApi";
import { notificationsFrom, type DecisionNews, type FavoriteNews, type FeaturedNews, type Notification, type ReviewNews, type SearchNews } from "./notifications";

/** Everything that the bell tells the signed-in person. What does not answer now is left out. */
export async function loadNotifications(): Promise<Notification[]> {
  const [searches, reviews, favorites, featured, decisions] = await Promise.all([
    managementFetch<{ items: SearchNews[] }>("/api/market/saved-searches"),
    managementFetch<ReviewNews>("/api/market/reviews/news"),
    managementFetch<FavoriteNews>("/api/market/favorites/news"),
    managementFetch<FeaturedNews>("/api/market/payments/news"),
    managementFetch<DecisionNews>("/api/market/decisions/news"),
  ]);
  return notificationsFrom(
    searches.ok ? searches.value.items : [],
    reviews.ok ? reviews.value : { received: [], answers: [] },
    favorites.ok ? favorites.value : { priceChanges: [], ended: [] },
    featured.ok ? featured.value : { items: [] },
    decisions.ok ? decisions.value : { items: [] },
    new Date(),
  );
}
