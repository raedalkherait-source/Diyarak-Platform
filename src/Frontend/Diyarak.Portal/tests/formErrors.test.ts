import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it, vi } from "vitest";
import { showAnswer } from "@/lib/formErrors";

/** The few parts of an element that showAnswer uses. */
function element(label?: { field: unknown }) {
  const attributes: Record<string, string> = {};
  return {
    attributes,
    tabIndex: 0,
    focus: vi.fn(),
    scrollIntoView: vi.fn(),
    setAttribute: (name: string, value: string) => { attributes[name] = value; },
    removeAttribute: (name: string) => { delete attributes[name]; },
    closest: () => (label ? { querySelector: () => label.field } : null),
  };
}

function form(errors: unknown[], message: unknown = null) {
  return { querySelectorAll: () => errors, querySelector: () => message } as unknown as HTMLElement;
}

describe("the answer of a form", () => {
  it("leads to the first wrong field, and marks all of them until the next answer", () => {
    const [first, second, message] = [element(), element(), element()];

    const clear = showAnswer(form([element({ field: first }), element({ field: second })], message));

    expect(first.scrollIntoView).toHaveBeenCalledWith({ block: "center" });
    expect(first.focus).toHaveBeenCalledWith({ preventScroll: true });
    expect(first.tabIndex).toBe(0);
    expect(second.focus).not.toHaveBeenCalled();
    expect(message.focus).not.toHaveBeenCalled();
    expect([first, second].map(({ attributes }) => attributes)).toEqual([{ "aria-invalid": "true" }, { "aria-invalid": "true" }]);
    clear();
    expect([first, second].map(({ attributes }) => attributes)).toEqual([{}, {}]);
  });

  it("leads to an error outside a label, or to the message, which cannot be focused by themselves", () => {
    const [error, message] = [element(), element()];
    showAnswer(form([error], message));
    expect(error.focus).toHaveBeenCalled();
    expect(error.tabIndex).toBe(-1);
    expect(message.focus).not.toHaveBeenCalled();

    showAnswer(form([], message));
    expect(message.focus).toHaveBeenCalled();
    expect(message.tabIndex).toBe(-1);
  });

  it("changes nothing before the first answer", () => {
    expect(() => showAnswer(form([]))()).not.toThrow();
  });

  it("is shown by every form with errors above its button", () => {
    const folder = join(__dirname, "../components");
    const forms = readdirSync(folder)
      .map((name) => ({ name, code: readFileSync(join(folder, name), "utf8") }))
      .filter(({ code }) => /className="field-error"|<form[^>]*>\s*(<input type="hidden"[^>]*>\s*|\{[^\n]*hidden[^\n]*\n\s*)*\{[^\n]*form-error/.test(code));
    expect(forms.map(({ name }) => name)).toEqual(expect.arrayContaining(["AgencyForms.tsx", "ContractorForm.tsx", "EditListingForm.tsx", "EditPropertyForm.tsx", "ListingForm.tsx"]));
    for (const { name, code } of forms.filter(({ name }) => name !== "FavoriteButton.tsx"))
      expect(code.match(/<form ref=/g)?.length ?? 0, name).toBe(code.match(/<form /g)?.length);
  });

  it("does not empty a form with an action, which React resets", () => {
    const folder = join(__dirname, "../components");
    for (const name of ["AgencyForms.tsx", "ContractorForm.tsx", "ListingForm.tsx", "OffPlanProjectForm.tsx", "ReviewSection.tsx"])
      for (const [form] of readFileSync(join(folder, name), "utf8").matchAll(/<form [^\n]*/g)) expect(form, name).toContain("onSubmit={keepInput(");
  });
});
