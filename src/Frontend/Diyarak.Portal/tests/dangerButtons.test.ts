import { readdirSync, readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";

const root = join(__dirname, "..");

function sources(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return sources(path);
    return path.endsWith(".tsx") ? [path] : [];
  });
}

describe("danger buttons", () => {
  it("are outlined: .button.danger only sets the text and border colour", () => {
    // On the filled accent background the red text of .button.danger is unreadable.
    const offenders: string[] = [];
    for (const file of [...sources(join(root, "app")), ...sources(join(root, "components"))]) {
      for (const match of readFileSync(file, "utf8").matchAll(/className="([^"]*)"/g)) {
        const classes = match[1]!.split(/\s+/);
        if (classes.includes("button") && classes.includes("danger") && !classes.includes("secondary"))
          offenders.push(`${file.slice(root.length + 1)}: ${match[1]}`);
      }
    }
    expect(offenders).toEqual([]);
  });
});
