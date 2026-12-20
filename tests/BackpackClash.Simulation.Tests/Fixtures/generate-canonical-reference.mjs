/**
 * Regenerates canonical-typescript-reference.json from the frozen TypeScript reference.
 * Run from a checkout of RedVeil/backpack-clash at commit 390d77e…:
 *   node generate-canonical-reference.mjs /path/to/backpack-clash/src/snapshot/canonical.ts
 */
import { writeFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

const canonicalPath = process.argv[2];
if (!canonicalPath) {
  console.error('Usage: node generate-canonical-reference.mjs /path/to/canonical.ts');
  process.exit(1);
}

const { canonicalJson } = await import(pathToFileURL(canonicalPath).href);

const cases = [
  { name: 'null', value: null },
  { name: 'true', value: true },
  { name: 'false', value: false },
  { name: 'empty_string', value: '' },
  { name: 'quote_escape', value: 'a"b' },
  { name: 'newline', value: 'line\nbreak' },
  { name: 'tab', value: 'tab\there' },
  { name: 'backslash', value: 'backslash\\' },
  { name: 'unicode_accent', value: 'unicode é' },
  { name: 'emoji', value: 'unicode 😀' },
  { name: 'supplementary_plane', value: '𝐀' },
  { name: 'control_escape', value: '\u0008\f' },
  { name: 'zero', value: 0 },
  { name: 'negative_zero', value: -0 },
  { name: 'one', value: 1 },
  { name: 'negative_one', value: -1 },
  { name: 'one_and_half', value: 1.5 },
  { name: 'tenth', value: 0.1 },
  { name: 'hundredth', value: 0.01 },
  { name: 'ten_billion', value: 1e10 },
  { name: 'scientific_small', value: 1e-7 },
  { name: 'integer_123000', value: 123000 },
  { name: 'scientific_negative', value: -1.23e-10 },
  { name: 'max_safe_integer', value: 9007199254740991 },
  { name: 'min_safe_integer', value: -9007199254740991 },
  { name: 'max_double', value: Number.MAX_VALUE },
  { name: 'min_subnormal', value: 5e-324 },
  { name: 'nested_sort', value: { z: 1, a: 2, m: 3 } },
  { name: 'deep_nested_sort', value: { nested: { b: 1, a: 2 }, top: 0 } },
  { name: 'array_mixed', value: ['a', { y: 1, x: 2 }] },
  { name: 'snapshot_stable', value: { b: 1, a: [2, { d: 1, c: true }] } },
];

const payload = {
  sourceCommit: '390d77e1672c2d4428c1c20a97e3fd40e81a805d',
  cases: cases.map((c) => ({
    name: c.name,
    input: c.value,
    canonical: canonicalJson(c.value),
  })),
};

const out = new URL('./canonical-typescript-reference.json', import.meta.url);
writeFileSync(out, `${JSON.stringify(payload, null, 2)}\n`);
console.log(`Wrote ${payload.cases.length} cases to ${out.pathname}`);