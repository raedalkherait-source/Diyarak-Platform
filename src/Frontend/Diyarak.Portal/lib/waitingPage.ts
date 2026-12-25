/** Seconds until the page tries again by itself. */
export const waitingPageRetrySeconds = 10;

/**
 * Shown instead of the login page while a sign-in that is still valid cannot be renewed (ADR-0114).
 * The middleware sends it as a finished page, so it carries its own styles (those of public/sw.js)
 * and tries again without a script.
 */
export function waitingPage(formSent: boolean, nonce: string): string {
  return `<!doctype html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex">
<meta http-equiv="refresh" content="${waitingPageRetrySeconds}">
<title>لحظات من فضلك | ديارك</title>
<style>
  :root { color-scheme: light; --bg: #f6f4ef; --surface: #ffffff; --text: #1d2327; --muted: #5f6b73; --line: #e3dfd6; --brand: #0f6b5c; --accent: #9c6023; --on-accent: #ffffff; }
  :root.dark { color-scheme: dark; --bg: #12171a; --surface: #1b2226; --text: #e8ecee; --muted: #9aa7ae; --line: #2b353a; --brand: #3fb59f; --accent: #e0a060; --on-accent: #12171a; }
  body { margin: 0; background: var(--bg); color: var(--text); font-family: "Segoe UI", Tahoma, "Noto Sans Arabic", "Geeza Pro", Arial, sans-serif; line-height: 1.7; }
  header { background: var(--surface); border-block-end: 1px solid var(--line); padding: 14px 16px; color: var(--brand); font-size: 1.5rem; font-weight: 800; }
  main { max-width: 420px; margin-inline: auto; padding: 56px 16px; text-align: center; }
  h1 { font-size: 1.5rem; margin: 0 0 12px; }
  p { color: var(--muted); margin: 0 0 24px; }
  a { display: inline-block; font-weight: 700; border-radius: 10px; padding: 10px 24px; background: var(--accent); color: var(--on-accent); text-decoration: none; }
</style>
<script nonce="${nonce}">
  // The colours the visitor chose with the button in the site's header (components/ThemeToggle.tsx).
  let theme = null;
  try { theme = localStorage.getItem("diyarak_theme"); } catch { }
  if (theme === "dark" || (theme !== "light" && matchMedia("(prefers-color-scheme: dark)").matches)) document.documentElement.className = "dark";
</script>
</head>
<body>
<header>ديارك</header>
<main>
  <h1>لحظات من فضلك</h1>
  <p>ما زلت مسجّل الدخول، لكن الخدمة لا تستجيب الآن. نعيد المحاولة تلقائياً كل ${waitingPageRetrySeconds} ثوانٍ.${formSent ? " لم يُحفظ ما أرسلته للتو، فأرسله مجدداً." : ""}</p>
  <a href="">إعادة المحاولة</a>
</main>
</body>
</html>`;
}
