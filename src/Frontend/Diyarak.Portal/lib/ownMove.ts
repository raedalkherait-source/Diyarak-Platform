/**
 * Whether somebody has touched, scrolled or typed on this page (ADR-0186). On a slow phone that
 * is seconds before our scripts run. After that they must not move the page: it would go away under the finger, and
 * a press that ends on something else than it began on does nothing.
 *
 * It keeps the page where that was: the press that led to another page is no move on that one (ADR-0312).
 */
declare global {
  interface Window {
    diyarakMoved?: string;
  }
}

/** Runs in the page before its files arrive. */
export const rememberOwnMove = `["pointerdown","touchstart","wheel","keydown"].forEach(function(t){addEventListener(t,function(){window.diyarakMoved=location.pathname},{capture:true,passive:true})})`;

export const hasMoved = (): boolean => window.diyarakMoved === window.location.pathname;
