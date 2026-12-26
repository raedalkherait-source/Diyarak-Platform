/**
 * Browsers translate a page by putting <font> elements in the place of its texts. React goes on with the
 * texts it knows, which are no longer on the page: what it changes is not seen, and when it takes one away
 * or puts something before it, the whole page fails. This leads React to what is there now (ADR-0166).
 */
export function followTranslation(): () => void {
  /** What was put in the place of a text of React. One of them is on the page, also after "show original". */
  const replacements = new WeakMap<Node, ChildNode[]>();
  /** The text of React that a copy stands for. */
  const originals = new WeakMap<Node, Node>();

  const replacementOf = (text: Node) => (text.isConnected ? undefined : replacements.get(text)?.find((node) => node.isConnected));

  const changes = new MutationObserver((records) => {
    for (const { target } of records) {
      const shown = replacementOf(target);
      if (!shown) continue;
      // A copy, since the translation passes over a text that it has seen.
      const copy = new Text(target.nodeValue ?? "");
      originals.set(copy, target);
      replacements.set(target, [copy]);
      shown.replaceWith(copy);
    }
  });

  const removals = new MutationObserver((records) => {
    for (const { removedNodes, previousSibling } of records) {
      if (previousSibling?.nodeName !== "FONT") continue;
      for (const node of removedNodes) {
        if (!(node instanceof Text) || node.isConnected) continue;
        const original = originals.get(node);
        replacements.set(original ?? node, original ? [previousSibling as Element, node] : [previousSibling as Element]);
        if (!original) changes.observe(node, { characterData: true });
      }
    }
  });
  removals.observe(document.body, { childList: true, subtree: true });

  const { insertBefore, removeChild } = Node.prototype;
  Node.prototype.insertBefore = function <T extends Node>(this: Node, node: T, before: Node | null): T {
    return insertBefore.call(this, node, (before && replacementOf(before)) ?? before) as T;
  };
  Node.prototype.removeChild = function <T extends Node>(this: Node, node: T): T {
    removeChild.call(this, replacementOf(node) ?? node);
    return node;
  };

  return () => {
    removals.disconnect();
    changes.disconnect();
    Object.assign(Node.prototype, { insertBefore, removeChild });
  };
}
