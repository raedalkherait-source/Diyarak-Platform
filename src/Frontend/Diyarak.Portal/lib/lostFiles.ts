/**
 * Files of the page that got lost on their way (ADR-0144). Safari does not ask again for such a file,
 * not even when the page is loaded again. So it is fetched past the browser's memory first (ADR-0172).
 */
declare global {
  interface Window {
    diyarakLostFiles?: () => Promise<unknown>;
  }
}

const withoutStyles =
  "img{position:static!important;width:auto!important;height:auto!important;max-width:100%}" +
  "html[data-incomplete] .incomplete-page{display:block!important;position:sticky;top:0;padding:16px;background:#fff;color:#000}";

/**
 * Runs before the files of the page arrive. A script that got lost is asked for twice more, and meanwhile
 * nobody hears of it (ADR-0181). Its second try is another element, and what waits for the first one learns
 * from that how it went.
 *
 * When it stays lost: files that are asked for later carry data-webpack, and what needs them says so itself:
 * components/MapView.tsx and app/error.tsx. Without the others React never takes the page over, which the
 * banner of components/IncompletePage.tsx tells.
 *
 * A style sheet is asked for again too (ADR-0189). Without it a photo covers the whole screen, so a few
 * rules keep the page readable until it is there, and show the banner when it stays lost.
 *
 * React writes the style sheets before everything else, this script too. One that got lost before the script
 * ran is known by having no rules that can be read (ADR-0314): at once where the browser has given up on it,
 * and when the page has loaded at the latest. Until then no sheet may only mean that it is on its way.
 *
 * This script waits for the style sheets, as every script does, and Chrome tells meanwhile of scripts that got
 * lost. Those are found in what the browser has noted of its requests: nothing came, or a refusal (ADR-0315).
 */
export const watchLostFiles =
  `(function(){var lost=[];window.diyarakLostFiles=function(){var l=lost;lost=[];return Promise.all(l.map(function(u){return fetch(u,{cache:"reload"}).catch(function(){})}))};` +
  `function first(t,u){if(t.asked)return;t.asked=true;again(t,u,[500,2000])}` +
  `function again(t,u,waits){if(!waits.length)return end(t,"error");setTimeout(function(){fetch(u,{cache:"reload"}).then(function(r){` +
  // The server has answered: after an update of the site the file is gone for good.
  `if(!r.ok)return end(t,"error");return r.blob().then(function(){var s=document.createElement("script");s.nonce=t.nonce;s.again=true;` +
  `s.onload=function(){s.remove();end(t,"load")};s.onerror=function(){s.remove();again(t,u,waits.slice(1))};s.src=u;document.head.appendChild(s)})` +
  `}).catch(function(){again(t,u,waits.slice(1))})},waits[0])}` +
  // Webpack would wait for an element whose fate is sealed already.
  `function end(t,how){t.again=true;t.dispatchEvent(new Event(how));if(how==="error")t.remove()}` +
  `function restyle(t,u){var few=document.createElement("style");few.textContent="${withoutStyles}";document.head.appendChild(few);t.again=true;(function next(waits){` +
  `if(!waits.length)return gone();setTimeout(function(){fetch(u,{cache:"reload"}).then(function(r){if(!r.ok)return gone();return r.blob().then(function(){` +
  `var s=document.createElement("link");s.rel="stylesheet";s.again=true;s.onload=function(){few.remove()};s.onerror=function(){s.remove();next(waits.slice(1))};s.href=u;` +
  // In the place of the first one, which React may still look for.
  `t.parentNode?t.parentNode.insertBefore(s,t.nextSibling):document.head.appendChild(s)})}).catch(function(){next(waits.slice(1))})},waits[0])})([500,2000]);` +
  `function gone(){lost.push(u);document.documentElement.setAttribute("data-incomplete","")}}` +
  `addEventListener("error",function(e){var t=e.target,script=t&&t.tagName==="SCRIPT",u=script?t.src:t&&t.tagName==="LINK"?t.href:"";if(!u||u.indexOf("/_next/")<0)return;` +
  `if(!script&&t.rel==="stylesheet")return t.again?void 0:restyle(t,u);` +
  `if(script&&!t.again){e.stopImmediatePropagation();return first(t,u)}` +
  `if(script&&e.isTrusted)return;lost.push(u);` +
  `if(script&&!t.hasAttribute("data-webpack"))document.documentElement.setAttribute("data-incomplete","")},true);` +
  `function missed(loaded){[].forEach.call(document.querySelectorAll('link[rel="stylesheet"][href*="/_next/"]'),function(t){if(t.again||!loaded&&!t.sheet)return;` +
  `try{if(t.sheet.cssRules.length)return}catch(e){}restyle(t,t.href)})}missed();` +
  `if(window.performance&&performance.getEntriesByName)[].forEach.call(document.querySelectorAll('script[src*="/_next/"]'),function(t){` +
  `var tries=performance.getEntriesByName(t.src).filter(function(r){return r.initiatorType==="script"});` +
  `if(tries.length&&tries.every(function(r){return r.decodedBodySize===0||r.responseStatus>=400}))first(t,t.src)});` +
  `addEventListener("load",function(){missed(true)});` +
  `addEventListener("click",function(e){var a=e.target&&e.target.closest&&e.target.closest(".incomplete-page a");if(!a)return;e.preventDefault();a.setAttribute("aria-busy","true");` +
  `window.diyarakLostFiles().then(function(){location.assign(a.href)})})})()`;

export const fetchLostFiles = async (): Promise<void> => void (await window.diyarakLostFiles?.());

export const loadAgain = (): Promise<void> => fetchLostFiles().then(() => window.location.reload());
