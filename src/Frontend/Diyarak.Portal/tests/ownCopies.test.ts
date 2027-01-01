import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { OwnCopies } from "@/components/OwnCopies";
import type { OwnPhotoCopy } from "@/lib/listingModeration";

const copy = (values: Partial<OwnPhotoCopy>): OwnPhotoCopy => ({ listingId: "a", headline: "شقة", status: "Published", takenDown: false, photos: 2, ...values });
const render = (...copies: OwnPhotoCopy[]) => renderToStaticMarkup(createElement(OwnCopies, { copies }));

describe("other listings of the owner with the same photos (ADR-0319)", () => {
  it("says nothing without any", () => {
    expect(render()).toBe("");
  });

  it("advises against a second listing and links to the first", () => {
    const html = render(copy({}));
    expect(html).toContain("موجودة في إعلان آخر لك");
    expect(html).toContain('href="/my/listings/a"');
    expect(html).not.toContain("أوقفته الإدارة");
  });

  it("explains the review when moderators took the other one down", () => {
    const html = render(copy({ takenDown: true, status: "Closed", headline: null }));
    expect(html).toContain("أوقفته الإدارة");
    expect(html).toContain("إعلان بدون عنوان");
    expect(html).not.toContain("موجودة في إعلان آخر لك");
  });
});
