import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it, vi } from "vitest";
import { contractorPage } from "@/lib/formPost";
import { photoSrc } from "@/lib/format";
import { backToPhotos } from "@/lib/photoButtons";
import { ownerPage, photoFormAction, photosPage } from "@/lib/photoOrder";
import { coverPreview } from "@/lib/seo";

vi.mock("server-only", () => ({}));

const id = "11111111-1111-1111-1111-111111111111";

describe("photos of a contractor's work (ADR-0215)", () => {
  it("have addresses of their own", () => {
    expect(photoSrc(id, "p", "contractors")).toBe(`/media/contractors/${id}/photos/p`);
    expect(photoFormAction(id, "contractors")).toBe(`/my/contractors/${id}/photos`);
    expect(coverPreview(id, [{ photoId: "first" }], "contractors")).toMatch(new RegExp(`^/media/contractors/${id}/photos/first\\?w=\\d+$`));
  });

  it("lead back to the one page of the owner's profile, whatever the address says", () => {
    expect(ownerPage(id, "contractors")).toBe("/my/contractor");
    expect(photosPage(id, "photo-failed", "contractors")).toBe("/my/contractor?notice=photo-failed#photos");
    expect(contractorPage("//example.com", "form-failed")).toBe("/my/contractor?notice=form-failed");
    expect(backToPhotos("contractors", id).headers.get("location")).toBe("/my/contractor#photos");
    expect(backToPhotos("contractors", "x").headers.get("location")).toBe("/my/contractor");
  });

  it("are read by moderators through the moderator's address only", () => {
    const route = (area: string) => readFileSync(join(__dirname, "..", "app", area, "contractor-photo", "[contractorId]", "[photoId]", "route.ts"), "utf8");
    expect(route("admin")).toContain("/api/moderation/contractors/");
    expect(route("my")).toContain("/api/market/contractor/");
    expect(route("my")).not.toContain("/api/moderation/");
  });
});
