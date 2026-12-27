/**
 * The main part of a page arrives after its frame, and stays hidden until React's own small script puts it in its
 * place. That script waits for the browser to draw a frame. In WebKit none came now and then while the other
 * scripts were on their way, and visitors saw only the head and the foot of the page. This puts the part in its place
 * when it has waited for a while (ADR-0199).
 *
 * $RB holds what waits, and $RV puts it in place. Both are React's; without them this does nothing.
 */
export const showHeldContent =
  `(function(){var seen=0,timer=setInterval(function(){var held=window.$RB;` +
  `if(held&&held.length&&window.$RV){if(++seen>1){seen=0;window.$RV(held.splice(0))}return}` +
  `seen=0;if(document.readyState==="complete")clearInterval(timer)},500)})()`;
