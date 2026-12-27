/**
 * Files of the page that got lost on their way (ADR-0144). Safari does not ask again for such a file,
 * not even when the page is loaded again. So it is fetched past the browser's memory first (ADR-0172).
 */
declare global {
  interface Window {
    diyarakLostFiles?: () => Promise<unknown>;
  }
}

/**
 * Runs before the files of the page arrive. Files that are asked for later carry data-webpack, and what
 * needs them says so itself: components/MapView.tsx and app/error.tsx. Without the others React never takes
 * the page over, which the banner of components/IncompletePage.tsx tells.
 */
export const watchLostFiles =
  `(function(){var lost=[];window.diyarakLostFiles=function(){var l=lost;lost=[];return Promise.all(l.map(function(u){return fetch(u,{cache:"reload"}).catch(function(){})}))};` +
  `addEventListener("error",function(e){var t=e.target,u=t&&(t.tagName==="SCRIPT"?t.src:t.tagName==="LINK"?t.href:"");if(!u||u.indexOf("/_next/")<0)return;lost.push(u);` +
  `if(t.tagName==="SCRIPT"&&!t.hasAttribute("data-webpack"))document.documentElement.setAttribute("data-incomplete","")},true);` +
  `addEventListener("click",function(e){var a=e.target&&e.target.closest&&e.target.closest(".incomplete-page a");if(!a)return;e.preventDefault();a.setAttribute("aria-busy","true");` +
  `window.diyarakLostFiles().then(function(){location.assign(a.href)})})})()`;

export const fetchLostFiles = async (): Promise<void> => void (await window.diyarakLostFiles?.());

export const loadAgain = (): Promise<void> => fetchLostFiles().then(() => window.location.reload());
