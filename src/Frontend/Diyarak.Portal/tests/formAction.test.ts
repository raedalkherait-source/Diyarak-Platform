import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { redirect } from "next/navigation";
import { describe, expect, it } from "vitest";
import { UnrecognizedActionError } from "next/dist/client/components/unrecognized-action-error";
import { answerOrFailure } from "@/lib/formAction";

const failed = (message: string) => ({ message });
const throws = (error: unknown) => () => Promise.reject(error);

describe("the action of a form", () => {
  it("answers as usual", async () => {
    expect(await answerOrFailure(async () => ({ message: "saved" }), failed)).toEqual({ message: "saved" });
  });

  it("answers with a message when the connection is lost or the site has changed", async () => {
    expect((await answerOrFailure(throws(new TypeError("Failed to fetch")), failed)).message).toContain("انقطع الاتصال");
    expect((await answerOrFailure(throws(new DOMException("Aborted", "AbortError")), failed)).message).toContain("طال الانتظار");
    expect((await answerOrFailure(throws(new UnrecognizedActionError("gone")), failed)).message).toContain("حدّث الصفحة");
  });

  it("lets redirects through", async () => {
    await expect(answerOrFailure(async () => redirect("/my"), failed)).rejects.toThrow("NEXT_REDIRECT");
  });

  it("is used by every form", () => {
    const root = join(__dirname, "..");
    const files = ["app", "components"].flatMap((folder) =>
      readdirSync(join(root, folder), { recursive: true, encoding: "utf8" }).filter((name) => name.endsWith(".tsx")).map((name) => join(root, folder, name)));
    expect(files.filter((file) => readFileSync(file, "utf8").includes("useActionState"))).toEqual([]);
    expect(files.filter((file) => readFileSync(file, "utf8").includes("useFormAction<")).length).toBeGreaterThan(9);
  });
});
