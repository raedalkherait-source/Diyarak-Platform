import { afterEach, describe, expect, it, vi } from "vitest";
import { forgetDevice } from "@/lib/forgetDevice";

/** Its keys are its own properties, as in a browser. */
class Kept {
  constructor(...keys: string[]) {
    for (const key of keys) Object.assign(this, { [key]: "1" });
  }
  removeItem(key: string) {
    delete (this as Record<string, unknown>)[key];
  }
}

describe("forgetDevice", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("erases what belongs to a person, and keeps the theme and the exchange rate", () => {
    const localStorage = new Kept("diyarak_notes", "diyarak_recent", "diyarak_search_history", "diyarak_compare", "diyarak_notifications_read", "diyarak_theme", "diyarak_usd_syp_rate", "other");
    const sessionStorage = new Kept("diyarak_new_listing", "diyarak_edits.1.edit", "diyarak:viewed:1", "diyarak.photo-upload-failures.1");
    vi.stubGlobal("window", { localStorage, sessionStorage });
    forgetDevice();
    expect(Object.keys(localStorage).sort()).toEqual(["diyarak_theme", "diyarak_usd_syp_rate", "other"]);
    expect(Object.keys(sessionStorage)).toEqual([]);
  });
});
