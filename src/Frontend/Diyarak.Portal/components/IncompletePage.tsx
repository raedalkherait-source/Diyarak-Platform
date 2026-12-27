import { headers } from "next/headers";
import { rememberEarlyPress } from "@/lib/earlyPress";
import { rememberOwnMove } from "@/lib/ownMove";
import { showHeldContent } from "@/lib/heldContent";
import { watchLostFiles } from "@/lib/lostFiles";
import { olderBrowsers } from "@/lib/olderBrowsers";
import { reportPageErrors } from "@/lib/pageErrors";

/** The chosen theme, before anything is drawn. Otherwise the page is light until ThemeToggle runs (ADR-0158). */
const theme = `try{var t=localStorage.getItem("diyarak_theme");if(t==="light"||t==="dark"){document.documentElement.setAttribute("data-theme",t);document.documentElement.style.colorScheme=t}}catch(e){}`;

/**
 * When a script of the page does not arrive, React never takes the page over: it looks finished, but
 * its buttons do nothing. This says so, and works without React (ADR-0144).
 */
export async function IncompletePage() {
  const nonce = /'nonce-([^']+)'/.exec((await headers()).get("Content-Security-Policy") ?? "")?.[1];

  return (
    <>
      <script nonce={nonce} suppressHydrationWarning dangerouslySetInnerHTML={{ __html: `${olderBrowsers};${reportPageErrors};${watchLostFiles};${showHeldContent};${theme};${rememberOwnMove};${rememberEarlyPress}` }} />
      <div className="incomplete-page" role="alert" hidden>
        <p>لم تصل كل ملفات الصفحة، وقد لا تستجيب بعض الأزرار.</p>
        {/* An empty address is the page itself. */}
        <a className="button" href="">إعادة تحميل الصفحة</a>
      </div>
    </>
  );
}
