import { hasMoved } from "@/lib/ownMove";

const messages = "[role=status], [role=alert], .success, .form-success, .form-error";
const pressable = "a[href], button:not([disabled]), summary";

/**
 * Keeps the place of people who use a keyboard or a screen reader (ADR-0148). A button that is pressed
 * is often switched off or replaced by the answer. The browser then forgets where the focus was, and the
 * next Tab starts at the top of the page. This puts the focus on the answer, or as close as possible.
 *
 * It never takes the focus from an element that has it, and never gives it to a field, which would open
 * the keyboard of a phone.
 *
 * @returns Stops watching.
 */
export function watchFocus(): () => void {
  let last: { element: HTMLElement; around: HTMLElement[] } | null = null;
  let shown: Element | null = null;
  // The message that appeared last since the focus moved. Older ones answered something else.
  let message: HTMLElement | null = null;
  let timer: ReturnType<typeof setTimeout> | undefined;
  const loaded = window.location.href;

  const lost = () => !document.activeElement || document.activeElement === document.body;

  function focus(target: HTMLElement, scroll: boolean) {
    if (!target.matches(pressable) && !target.hasAttribute("tabindex")) target.tabIndex = -1;
    target.focus({ preventScroll: !scroll });
  }

  function recover() {
    if (!lost()) return;

    // What the page answers to the last action, after a redirect.
    const answer = document.querySelector<HTMLElement>("main [data-answer]");
    if (answer && answer !== shown) {
      shown = answer;
      // An answer that came with the page does not bring back who has scrolled on (ADR-0186).
      return focus(answer, window.location.href !== loaded || !hasMoved());
    }
    if (!last) return;

    const { element, around } = last;
    if (element.isConnected) {
      // Still switched off: the answer is on its way.
      if (!element.matches(":disabled")) focus(element, false);
      return;
    }

    const near = around.find((parent) => parent.isConnected) ?? document.querySelector<HTMLElement>("main");
    if (!near) return;
    if (message && near.contains(message)) return focus(message, false);
    const others = near.querySelectorAll<HTMLElement>(pressable);
    const next = others.length > 0 && others.length <= 3 && !near.querySelector("h1, h2, h3") ? others[0] : near;
    focus(next ?? near, false);
  }

  // Not at once: a dialog that closes moves the focus itself.
  function check() {
    clearTimeout(timer);
    timer = setTimeout(recover, 50);
  }

  function onFocusIn(event: FocusEvent) {
    const element = event.target as HTMLElement;
    const around: HTMLElement[] = [];
    for (let parent = element.parentElement; parent && parent !== document.body; parent = parent.parentElement) around.push(parent);
    last = { element, around };
    message = null;
  }

  // Somebody left it on purpose, unless it was switched off or removed.
  function onFocusOut(event: FocusEvent) {
    const element = event.target as HTMLElement;
    if (!event.relatedTarget && element.isConnected && !element.matches(":disabled")) {
      const left = last;
      // A removal can be reported before it has happened.
      setTimeout(() => last === left && element.isConnected && !element.matches(":disabled") && (last = null));
    }
  }

  function onPointerDown(event: PointerEvent) {
    if (!last?.element.contains(event.target as Node)) last = null;
  }

  const observer = new MutationObserver((changes) => {
    for (const { addedNodes } of changes) {
      for (const node of addedNodes) {
        if (node instanceof HTMLElement) message = node.matches(messages) ? node : (node.querySelector<HTMLElement>(messages) ?? message);
      }
    }
    if (lost()) check();
  });
  observer.observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ["disabled"] });
  document.addEventListener("focusin", onFocusIn);
  document.addEventListener("focusout", onFocusOut);
  document.addEventListener("pointerdown", onPointerDown);
  check();

  return () => {
    clearTimeout(timer);
    observer.disconnect();
    document.removeEventListener("focusin", onFocusIn);
    document.removeEventListener("focusout", onFocusOut);
    document.removeEventListener("pointerdown", onPointerDown);
  };
}
