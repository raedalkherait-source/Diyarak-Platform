import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { PublishButton } from "@/components/PublishButton";

function render(reviewBeforePublication: boolean, photoCount = 2): string {
  return renderToStaticMarkup(createElement(PublishButton, { listingId: "042ecc0e-8025-4104-948b-3d89c06756ed", version: 3, photoCount, reviewBeforePublication }));
}

describe("publish button", () => {
  it("publishes at once when drafts do not wait for review", () => {
    const html = render(false);
    expect(html).toContain(">نشر الإعلان</button>");
    expect(html).not.toContain("سيراجع فريق ديارك");
    expect(html).toContain('name="version" value="3"');
  });

  it("says before it is pressed that the listing goes to the moderators first", () => {
    const html = render(true);
    expect(html).toContain(">إرسال للمراجعة</button>");
    expect(html).not.toContain("نشر الإعلان");
    expect(html).toContain("سيراجع فريق ديارك هذا الإعلان قبل نشره، ويظهر للزوار بعد الموافقة عليه.");
    expect(html).toContain("أثناء المراجعة أو سحبه منها.");
  });

  it("still recommends a photo when there is none", () => {
    expect(render(true, 0)).toContain("ننصح بإضافة صورة واحدة على الأقل قبل النشر.");
    expect(render(true, 1)).not.toContain("ننصح بإضافة صورة");
  });
});
