import { useEffect, type RefObject } from "react";

/** Shorter is a press that slipped. */
const shortestSwipe = 40;

/** What a finger that moved this far asks for. The next photo comes in from the left, as Arabic is read. */
export function swiped(right: number, down: number): "next" | "previous" | null {
  if (Math.abs(right) < shortestSwipe || Math.abs(right) < 1.5 * Math.abs(down)) return null;
  return right > 0 ? "next" : "previous";
}

/** Turns photos with a finger. While the page is enlarged, the finger moves the page (ADR-0176). */
export function useSwipe(ref: RefObject<HTMLElement | null>, active: boolean, turn: (to: "next" | "previous") => void): void {
  useEffect(() => {
    const element = ref.current;
    if (!active || !element) return;
    const view = window.visualViewport;
    const enlarged = () => !!view && view.scale > 1.01;
    let start: { id: number; x: number; y: number } | null = null;
    let turnedAt = -Infinity;

    const leaveSidewaysToUs = () => { element.style.touchAction = enlarged() ? "" : "pan-y pinch-zoom"; };
    const down = (event: PointerEvent) => {
      turnedAt = -Infinity;
      start = event.pointerType === "touch" && event.isPrimary && !enlarged() ? { id: event.pointerId, x: event.clientX, y: event.clientY } : null;
    };
    const up = (event: PointerEvent) => {
      const to = start?.id === event.pointerId ? swiped(event.clientX - start.x, event.clientY - start.y) : null;
      start = null;
      if (!to) return;
      turnedAt = event.timeStamp;
      turn(to);
    };
    const cancel = () => { start = null; };
    // Some browsers report a press at the end of a swipe, too. A press of its own begins with a finger down.
    const click = (event: MouseEvent) => {
      if (event.timeStamp - turnedAt < 300) { event.preventDefault(); event.stopPropagation(); }
    };

    leaveSidewaysToUs();
    view?.addEventListener("resize", leaveSidewaysToUs);
    element.addEventListener("pointerdown", down);
    element.addEventListener("pointerup", up);
    element.addEventListener("pointercancel", cancel);
    element.addEventListener("click", click, true);
    return () => {
      view?.removeEventListener("resize", leaveSidewaysToUs);
      element.removeEventListener("pointerdown", down);
      element.removeEventListener("pointerup", up);
      element.removeEventListener("pointercancel", cancel);
      element.removeEventListener("click", click, true);
    };
  }, [ref, active, turn]);
}
