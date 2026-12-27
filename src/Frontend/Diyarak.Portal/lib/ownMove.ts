/**
 * Whether somebody has touched, scrolled or typed since the page was loaded (ADR-0186). On a slow phone that
 * is seconds before our scripts run. After that they must not move the page: it would go away under the finger, and
 * a press that ends on something else than it began on does nothing.
 */
declare global {
  interface Window {
    diyarakMoved?: boolean;
  }
}

/** Runs in the page before its files arrive. */
export const rememberOwnMove = `["pointerdown","touchstart","wheel","keydown"].forEach(function(t){addEventListener(t,function(){window.diyarakMoved=true},{capture:true,passive:true})})`;

export const hasMoved = (): boolean => window.diyarakMoved === true;
