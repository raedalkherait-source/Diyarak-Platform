// Shows a page of our own when a page cannot be loaded, because the phone has no connection or the
// site cannot be reached. That page is part of this file and needs no other: it looks right and its
// button works without a connection, and nothing is stored that could grow or go stale (ADR-0074).
const offlinePage = `<!doctype html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>تعذّر الاتصال | ديارك</title>
<style>
  :root { color-scheme: light; --bg: #f6f4ef; --surface: #ffffff; --text: #1d2327; --muted: #5f6b73; --line: #e3dfd6; --brand: #0f6b5c; --accent: #9c6023; --on-accent: #ffffff; }
  :root.dark { color-scheme: dark; --bg: #12171a; --surface: #1b2226; --text: #e8ecee; --muted: #9aa7ae; --line: #2b353a; --brand: #3fb59f; --accent: #e0a060; --on-accent: #12171a; }
  body { margin: 0; background: var(--bg); color: var(--text); font-family: "Segoe UI", Tahoma, "Noto Sans Arabic", "Geeza Pro", Arial, sans-serif; line-height: 1.7; }
  header { background: var(--surface); border-block-end: 1px solid var(--line); padding: 14px 16px; color: var(--brand); font-size: 1.5rem; font-weight: 800; }
  main { max-width: 420px; margin-inline: auto; padding: 56px 16px; text-align: center; }
  h1 { font-size: 1.5rem; margin: 0 0 12px; }
  p { color: var(--muted); margin: 0 0 24px; }
  button { font: inherit; font-weight: 700; border: 0; border-radius: 10px; min-height: 44px; padding: 10px 24px; background: var(--accent); color: var(--on-accent); cursor: pointer; }
</style>
<script>
  // The colours the visitor chose with the button in the site's header (components/ThemeToggle.tsx).
  let theme = null;
  try { theme = localStorage.getItem("diyarak_theme"); } catch { }
  if (theme === "dark" || (theme !== "light" && matchMedia("(prefers-color-scheme: dark)").matches)) document.documentElement.className = "dark";
  addEventListener("online", () => location.reload());
</script>
</head>
<body>
<header>ديارك</header>
<main>
  <h1>تعذّر الاتصال بديارك</h1>
  <p>تحقق من اتصالك بالإنترنت ثم حاول مجدداً. سنعيد المحاولة تلقائياً عند عودة الاتصال.</p>
  <button type="button" onclick="location.reload()">إعادة المحاولة</button>
</main>
</body>
</html>`;

self.addEventListener("install", () => self.skipWaiting());

self.addEventListener("activate", (event) => event.waitUntil(activate()));

async function activate() {
  // Earlier versions stored pages, styles and photos here.
  for (const name of await caches.keys()) await caches.delete(name);
  // The browser asks for a page while this worker is still starting, so visits do not get slower.
  await self.registration.navigationPreload?.enable();
  await self.clients.claim();
}

self.addEventListener("fetch", (event) => {
  // Only pages: photos, styles and data keep to the browser's own cache.
  if (event.request.mode === "navigate" && event.request.method === "GET") event.respondWith(page(event));
});

async function page(event) {
  try {
    return (await event.preloadResponse) ?? (await fetch(event.request));
  } catch {
    return new Response(offlinePage, { status: 503, headers: { "Content-Type": "text/html; charset=utf-8" } });
  }
}
