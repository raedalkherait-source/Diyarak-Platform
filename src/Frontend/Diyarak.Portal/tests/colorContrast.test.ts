import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";

const css = readFileSync(fileURLToPath(new URL("../app/globals.css", import.meta.url)), "utf8");

function tokens(block: string): Record<string, string> {
  return Object.fromEntries([...block.matchAll(/--([\w-]+):\s*(#[0-9a-fA-F]{6})\s*;/g)].map((m) => [m[1]!, m[2]!]));
}

function block(selector: string): string {
  const start = css.indexOf(selector);
  expect(start, `${selector} not found in globals.css`).toBeGreaterThanOrEqual(0);
  return css.slice(start, css.indexOf("}", start));
}

function luminance(hex: string): number {
  const [r, g, b] = [1, 3, 5].map((i) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r! + 0.7152 * g! + 0.0722 * b!;
}

function sixDigits(hex: string): string {
  return hex.length === 4 ? `#${[...hex.slice(1)].map((c) => c + c).join("")}` : hex;
}

function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi! + 0.05) / (lo! + 0.05);
}

const light = tokens(block(":root {"));
const themes = {
  light,
  "dark (system)": { ...light, ...tokens(block(':root:not([data-theme="light"]) {')) },
  "dark (chosen)": { ...light, ...tokens(block(':root[data-theme="dark"] {')) },
};

// Foreground/background pairs the portal renders as body-size text (WCAG AA needs 4.5:1).
const pairs: [string, string][] = [
  ["text", "bg"], ["text", "surface"],
  ["muted", "bg"], ["muted", "surface"],
  ["accent", "bg"], ["accent", "surface"],
  ["brand", "bg"], ["brand", "surface"],
  ["on-accent", "accent"],
  ["on-brand", "brand"],
  ["on-hero", "hero-from"], ["on-hero", "hero-to"],
  ["brand-strong", "brand-soft"],
  ["danger", "danger-soft"], ["danger", "surface"], ["danger", "bg"],
  ["success", "success-soft"],
  ["warning", "warning-soft"],
  ["info", "info-soft"],
  ["neutral", "neutral-soft"],
  ["text", "surface-alt"],
];

// Icons and other non-text graphics need 3:1 (WCAG 1.4.11).
const graphicPairs: [string, string][] = [
  ["favorite", "surface"], ["favorite", "bg"],
];

describe.each(Object.entries(themes))("%s theme colour contrast", (_, theme) => {
  it.each(pairs)("--%s on --%s meets WCAG AA", (fg, bg) => {
    expect(theme[fg], `--${fg} missing`).toBeDefined();
    expect(theme[bg], `--${bg} missing`).toBeDefined();
    expect(contrast(theme[fg]!, theme[bg]!)).toBeGreaterThanOrEqual(4.5);
  });

  it.each(graphicPairs)("--%s graphics on --%s meet WCAG AA", (fg, bg) => {
    expect(contrast(theme[fg]!, theme[bg]!)).toBeGreaterThanOrEqual(3);
  });
});

describe("dark themes", () => {
  it.each([':root:not([data-theme="light"]) {', ':root[data-theme="dark"] {'])("%s redefines every light colour", (selector) => {
    const dark = tokens(block(selector));
    expect(Object.keys(light).filter((name) => !(name in dark))).toEqual([]);
  });
});

/** Every top-level rule as [selector, declarations]; nested at-rule bodies are included as their own rules. */
function rules(): [string, string][] {
  const withoutComments = css.replace(/\/\*[\s\S]*?\*\//g, "");
  return [...withoutComments.matchAll(/([^{}]+)\{([^{}]*)\}/g)].map((m) => [m[1]!.trim(), m[2]!]);
}

describe("status colours", () => {
  const statusSelector = /\.(form-error|form-success|success|warning|field-error|status-[\w-]+|close-listing|danger)\b/;

  it("take their colours from the theme, so dark mode changes them too", () => {
    const hardCoded = rules()
      .filter(([selector, body]) => statusSelector.test(selector) && /#[0-9a-fA-F]{3,8}\b/.test(body))
      .map(([selector]) => selector);
    expect(hardCoded).toEqual([]);
  });

  // Fixed colours that stay the same in both themes.
  it.each([".button.whatsapp", ".notification-badge", ".featured-badge"])("%s text meets WCAG AA", (selector) => {
    const rule = rules().find(([candidate]) => candidate === selector);
    expect(rule, `${selector} not found`).toBeDefined();
    const background = rule![1].match(/background:\s*(#[0-9a-fA-F]{3,6})\b/)?.[1];
    const color = rule![1].match(/(?<![-\w])color:\s*(#[0-9a-fA-F]{3,6})\b/)?.[1];
    expect(background, `${selector} background`).toBeDefined();
    expect(color, `${selector} color`).toBeDefined();
    expect(contrast(sixDigits(color!), sixDigits(background!))).toBeGreaterThanOrEqual(4.5);
  });
});

describe("globals.css variables", () => {
  it("defines every custom property used without a fallback", () => {
    const defined = new Set([...css.matchAll(/--([\w-]+)\s*:/g)].map((m) => m[1]));
    const used = new Set([...css.matchAll(/var\(--([\w-]+)\s*\)/g)].map((m) => m[1]));
    expect([...used].filter((name) => !defined.has(name))).toEqual([]);
  });
});
