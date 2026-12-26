import { headers } from "next/headers";

/**
 * Runs before the files of the page arrive. The map's files are asked for later, carry data-webpack,
 * and have a message of their own (components/MapView.tsx).
 */
const watch = `addEventListener("error",function(e){var t=e.target;if(t&&t.tagName==="SCRIPT"&&t.src.indexOf("/_next/")>0&&!t.hasAttribute("data-webpack"))document.documentElement.setAttribute("data-incomplete","")},true)`;

/**
 * When a script of the page does not arrive, React never takes the page over: it looks finished, but
 * its buttons do nothing. This says so, and works without React (ADR-0144).
 */
export async function IncompletePage() {
  const nonce = /'nonce-([^']+)'/.exec((await headers()).get("Content-Security-Policy") ?? "")?.[1];

  return (
    <>
      <script nonce={nonce} suppressHydrationWarning dangerouslySetInnerHTML={{ __html: watch }} />
      <div className="incomplete-page" role="alert" hidden>
        <p>لم تصل كل ملفات الصفحة، وقد لا تستجيب بعض الأزرار.</p>
        {/* An empty address is the page itself. */}
        <a className="button" href="">إعادة تحميل الصفحة</a>
      </div>
    </>
  );
}
