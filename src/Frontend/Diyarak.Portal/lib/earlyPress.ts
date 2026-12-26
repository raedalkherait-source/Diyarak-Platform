/**
 * Presses on buttons of a page that React has not taken over yet (ADR-0158). On a slow line that takes
 * seconds after the buttons are on the screen, and until then they do nothing.
 */

interface EarlyPress {
  button: HTMLElement;
  /** What the button showed when it was pressed. */
  state: string;
  time: number;
}

declare global {
  interface Window {
    diyarakEarlyPress?: EarlyPress | null;
  }
}

/** Nobody still waits for a button after this. */
const forgottenAfterMs = 30_000;

/**
 * Runs in the page before its files arrive. Remembers the last press only, and marks its button.
 * The state is that of stateOf below.
 */
export const rememberEarlyPress = `addEventListener("click",function(e){var b=e.target&&e.target.closest&&e.target.closest("button[data-early]");if(!b)return;var p=window.diyarakEarlyPress;if(p)p.button.removeAttribute("aria-busy");window.diyarakEarlyPress={button:b,state:b.getAttribute("aria-expanded")||b.getAttribute("aria-pressed")||b.getAttribute("aria-label")||"",time:Date.now()};b.setAttribute("aria-busy","true")},true)`;

/** Whether something is open, chosen or switched on, as the button says it to screen readers. */
export function stateOf(button: Element): string {
  return button.getAttribute("aria-expanded") || button.getAttribute("aria-pressed") || button.getAttribute("aria-label") || "";
}

/** React has the button now: takes its early press, if it has one. */
export function takeEarlyPress(button: HTMLElement): EarlyPress | null {
  button.removeAttribute("data-early");
  const press = window.diyarakEarlyPress;
  if (press?.button !== button) return null;
  window.diyarakEarlyPress = null;
  return press;
}

/** Presses the button again, unless what it does has happened meanwhile, from what the browser remembers. */
export function repeatPress(press: EarlyPress): void {
  press.button.removeAttribute("aria-busy");
  if (press.button.isConnected && Date.now() - press.time < forgottenAfterMs && stateOf(press.button) === press.state) press.button.click();
}
