import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it, vi } from "vitest";
import { projectPage } from "@/lib/formPost";
import { photoSrc } from "@/lib/format";
import { photoFormAction, photosPage } from "@/lib/photoOrder";
import { coverPreview, entityPageMetadata } from "@/lib/seo";

vi.mock("server-only", () => ({}));

const id = "11111111-1111-1111-1111-111111111111";

describe("photos of a project (ADR-0209)", () => {
  it("have addresses of their own, apart from those of listings", () => {
    expect(photoSrc(id, "p", "projects")).toBe(`/media/projects/${id}/photos/p`);
    expect(photoFormAction(id, "projects")).toBe(`/my/projects/${id}/photos`);
    expect(photosPage(id, "photo-failed", "projects")).toContain(`/my/projects/${id}?notice=photo-failed`);
    expect(photoSrc(id, "p")).toBe(`/media/listings/${id}/photos/p`);
    expect(photoFormAction(id)).toBe(`/my/listings/${id}/photos`);
  });

  it("lead back to the project, or to the list when the address has no usable id", () => {
    expect(projectPage(id)).toBe(`/my/projects/${id}`);
    expect(projectPage(id, "form-failed")).toBe(`/my/projects/${id}?notice=form-failed`);
    expect(projectPage("//example.com")).toBe("/my/projects");
  });

  it("give a shared link its picture, and leave one without photos as it was", () => {
    const image = coverPreview(id, [{ photoId: "first" }, { photoId: "second" }], "projects");
    expect(image).toMatch(new RegExp(`^/media/projects/${id}/photos/first\\?w=\\d+$`));
    const page = { title: "أبراج", description: "وصف", path: `/projects/${id}` };
    expect(entityPageMetadata({ ...page, image })).toMatchObject({ openGraph: { images: [{ url: image }] }, twitter: { card: "summary_large_image" } });
    const plain = entityPageMetadata({ ...page, image: coverPreview(id, [], "projects") });
    expect(plain.openGraph).not.toHaveProperty("images");
    expect(plain.twitter).toMatchObject({ card: "summary" });
  });

  it("are read by moderators through the moderator's address only", () => {
    const route = (area: string) => readFileSync(join(__dirname, "..", "app", area, "project-photo", "[projectId]", "[photoId]", "route.ts"), "utf8");
    expect(route("admin")).toContain("/api/moderation/projects/");
    expect(route("my")).toContain("/api/market/offplan/");
    expect(route("my")).not.toContain("/api/moderation/");
  });
});
