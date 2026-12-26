/**
 * What the portal needs and phones without updates lack (ADR-0167). Runs in the page before its files:
 * - globalThis, which Next.js uses: before Chrome 71 and Safari 12.1.
 * - Object.hasOwn and at() of lists, which our pages and Next.js use: before Chrome 93 and Safari 15.4.
 * - Which button sent a form: before Chrome 81 and Safari 15.4. Without it nobody could enter the code to sign in,
 *   since the same form also asks for another code.
 * - The fields of a form with those of the pressed button: before Chrome 112 and Safari 16.4. React 19.3 asks for them
 *   this way, with the same result for signing in (ADR-0170).
 */
export const olderBrowsers =
  `if(typeof globalThis==="undefined")window.globalThis=window;` +
  `if(!Object.hasOwn)Object.defineProperty(Object,"hasOwn",{value:function(o,k){return Object.prototype.hasOwnProperty.call(o,k)}});` +
  `if(!Array.prototype.at)Object.defineProperty(Array.prototype,"at",{value:function(i){i=Math.trunc(i)||0;return this[i<0?i+this.length:i]}});` +
  `if(!window.SubmitEvent||!("submitter" in SubmitEvent.prototype))(function(){var p=null;` +
  `addEventListener("click",function(e){var b=e.target&&e.target.closest&&e.target.closest("button,input");p=b&&b.type==="submit"?b:null;setTimeout(function(){p=null})},true);` +
  `addEventListener("submit",function(e){if(!e.submitter)Object.defineProperty(e,"submitter",{value:p&&p.form===e.target?p:null})},true)})();` +
  `(function(){var F=window.FormData,f=document.createElement("form"),b=document.createElement("button");b.name="b";f.appendChild(b);if(new F(f,b).has("b"))return;` +
  `window.FormData=function(f,b){var d=f?new F(f):new F();if(b&&b.name)d.append(b.name,b.value);return d};window.FormData.prototype=F.prototype})();`;
