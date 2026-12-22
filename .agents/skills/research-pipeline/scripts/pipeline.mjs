#!/usr/bin/env node
// research-pipeline helper (Node >= 18, no dependencies).
//
//   build     <content.json> [--en en.json] [--out page.html] [--strict] [--open]   validate + fill the template
//   validate  <content.json> [--strict]                                              check against the contract
//   extract   <content.json> [--out ru.json] [--all]                                 flat {pointer: russian text} map to translate
//   merge     <content.json> --en en.json --out merged.json                          fold an English overlay into {ru,en} values
//   skeleton                                                                         print a minimal valid content.json
//
// The assistant writes ONLY content.json (the contract in ../contract/pipeline.schema.json). The page is the fixed
// template ../template/pipeline.html. English is optional and comes from a flat overlay {"/json/pointer": "text"}.

import fs from 'node:fs';
import path from 'node:path';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.join(HERE, '..');
const SCHEMA_PATH = path.join(ROOT, 'contract', 'pipeline.schema.json');
const TEMPLATE_PATH = path.join(ROOT, 'template', 'pipeline.html');
const DATA_MARKER = '/*__PIPELINE_DATA__*/null';
const TITLE_MARKER = '__PIPELINE_TITLE__';
const CYRILLIC = /[\u0400-\u04FF]/;

function die(msg) { console.error('ERROR: ' + msg); process.exit(1); }
function parseArgs(argv) {
  const a = { _: [] };
  for (let i = 0; i < argv.length; i++) {
    const t = argv[i];
    if (t.startsWith('--')) {
      const k = t.slice(2), next = argv[i + 1];
      if (next === undefined || next.startsWith('--')) a[k] = true; else { a[k] = next; i++; }
    } else a._.push(t);
  }
  return a;
}
function readJson(p) {
  let raw;
  try { raw = fs.readFileSync(p, 'utf8'); } catch (e) { die(`cannot read ${p}: ${e.message}`); }
  if (raw.charCodeAt(0) === 0xFEFF) raw = raw.slice(1);
  try { return JSON.parse(raw); } catch (e) { die(`${p} is not valid JSON: ${e.message}`); }
}
function writeFile(p, s) { fs.mkdirSync(path.dirname(path.resolve(p)), { recursive: true }); fs.writeFileSync(p, s, 'utf8'); }

// ── a tiny JSON-Schema subset (type, enum, const, required, properties, additionalProperties:false, items,
//    oneOf (+ x-discriminator), $ref, minLength, pattern, minItems, maxItems). Enough for the contract. ──────────
function deref(root, node) {
  let n = node, guard = 0;
  while (n && n.$ref && guard++ < 20) {
    n = n.$ref.replace(/^#\//, '').split('/').reduce((a, k) => (a == null ? a : a[k]), root);
  }
  return n;
}
const kindOf = (v) => (v === null ? 'null' : Array.isArray(v) ? 'array' : typeof v);
function typeOk(type, v) {
  if (type === 'integer') return Number.isInteger(v);
  if (type === 'number') return typeof v === 'number';
  return kindOf(v) === type;
}
function pickDiscriminated(root, s, data) {
  const key = s['x-discriminator'];
  const val = data && typeof data === 'object' ? data[key] : undefined;
  const branches = s.oneOf.map((b) => deref(root, b));
  const branch = branches.find((b) => b.properties && b.properties[key] && b.properties[key].const === val);
  return { branch, key, allowed: branches.map((b) => b.properties?.[key]?.const).filter(Boolean) };
}
function validate(root, schemaNode, data, ptr, errs) {
  const s = deref(root, schemaNode);
  if (!s) return;
  const at = ptr || '/';
  if (s.const !== undefined) { if (data !== s.const) errs.push(`${at}: must be ${JSON.stringify(s.const)}`); return; }
  if (s.enum) { if (!s.enum.includes(data)) errs.push(`${at}: must be one of ${s.enum.join(' | ')} (got ${JSON.stringify(data)})`); return; }
  if (s.oneOf) {
    if (s['x-discriminator']) {
      const { branch, key, allowed } = pickDiscriminated(root, s, data);
      if (!branch) { errs.push(`${at}: "${key}" must be one of ${allowed.join(' | ')}`); return; }
      validate(root, branch, data, ptr, errs); return;
    }
    let best = null;
    for (const b of s.oneOf) {
      const e = []; validate(root, b, data, ptr, e);
      if (!e.length) return;
      if (!best || e.length < best.length) best = e;
    }
    if (s['x-i18n']) errs.push(`${at}: expected a non-empty string (Russian) or {"ru": "...", "en": "..."} (got ${kindOf(data)})${kindOf(data) === 'object' ? ' — ' + best[0] : ''}`);
    else errs.push(...best);
    return;
  }
  if (s.type && !typeOk(s.type, data)) { errs.push(`${at}: expected ${s.type}, got ${kindOf(data)}`); return; }
  if (s.type === 'string') {
    if (s.minLength != null && data.length < s.minLength) errs.push(`${at}: must not be empty`);
    if (s.pattern && !new RegExp(s.pattern).test(data)) errs.push(`${at}: "${data}" does not match ${s.pattern}`);
  }
  if (s.type === 'array') {
    if (s.minItems != null && data.length < s.minItems) errs.push(`${at}: needs at least ${s.minItems} item(s)`);
    if (s.maxItems != null && data.length > s.maxItems) errs.push(`${at}: at most ${s.maxItems} item(s)`);
    if (s.items) data.forEach((v, i) => validate(root, s.items, v, `${ptr}/${i}`, errs));
  }
  if (s.type === 'object') {
    for (const r of s.required || []) if (!(r in data)) errs.push(`${at}: missing required "${r}"`);
    const props = s.properties || {};
    for (const k of Object.keys(data)) {
      if (props[k]) validate(root, props[k], data[k], `${ptr}/${k}`, errs);
      else if (s.additionalProperties === false) errs.push(`${at}: unknown field "${k}" (allowed: ${Object.keys(props).join(', ')})`);
    }
  }
}

// every translatable string (a node whose schema is marked x-i18n)
function collectI18n(root, schemaNode, data, ptr, out) {
  const s = deref(root, schemaNode);
  if (!s || data == null) return;
  if (s['x-i18n']) { out.push({ ptr, value: data }); return; }
  if (s.oneOf) {
    let branch;
    if (s['x-discriminator']) branch = pickDiscriminated(root, s, data).branch;
    else branch = s.oneOf.find((b) => { const e = []; validate(root, b, data, ptr, e); return !e.length; });
    if (branch) collectI18n(root, branch, data, ptr, out);
    return;
  }
  if (s.type === 'array' && Array.isArray(data) && s.items) data.forEach((v, i) => collectI18n(root, s.items, v, `${ptr}/${i}`, out));
  if (s.type === 'object' && kindOf(data) === 'object' && s.properties) {
    for (const k of Object.keys(data)) if (s.properties[k]) collectI18n(root, s.properties[k], data[k], `${ptr}/${k}`, out);
  }
}
const ruOf = (v) => (typeof v === 'string' ? v : v.ru);

function locate(data, ptr) {
  const tokens = ptr.split('/').slice(1).map((t) => t.replace(/~1/g, '/').replace(/~0/g, '~'));
  let parent = null, key = null, cur = data;
  for (const t of tokens) { parent = cur; key = t; cur = cur?.[t]; }
  return { parent, key };
}

// ── cross-reference checks the schema cannot express ──────────────────────────────────────────────────────────
function semantic(d) {
  const errors = [], warnings = [];
  const ids = (list, what) => {
    const seen = new Set();
    for (const o of list || []) { if (seen.has(o.id)) errors.push(`${what}: duplicate id "${o.id}"`); seen.add(o.id); }
    return seen;
  };
  const layers = ids(d.layers, 'layers'), stores = ids(d.stores, 'stores'), tracks = ids(d.tracks, 'tracks'), issues = ids(d.issues, 'issues');
  ids(d.phases, 'phases'); ids(d.comparisons, 'comparisons');
  const tableKeys = new Set();
  for (const t of d.tables || []) {
    if (!stores.has(t.store)) errors.push(`tables: "${t.name}" refers to unknown store "${t.store}"`);
    const k = `${t.store}/${t.name}`;
    if (tableKeys.has(k)) errors.push(`tables: duplicate "${k}"`);
    tableKeys.add(k);
  }
  const stepIds = new Set(), usedStores = new Set();
  let noWhere = 0, noStores = 0, stepCount = 0;
  for (const ph of d.phases || []) for (const s of ph.steps || []) {
    stepCount++;
    if (stepIds.has(s.id)) errors.push(`step "${s.id}": duplicate id (ids are unique across all phases)`);
    stepIds.add(s.id);
    for (const l of s.layers || []) if (!layers.has(l)) errors.push(`step ${s.id}: unknown layer "${l}"`);
    if (s.track && !tracks.has(s.track)) errors.push(`step ${s.id}: unknown track "${s.track}"`);
    for (const i of s.issues || []) if (!issues.has(i)) errors.push(`step ${s.id}: unknown issue "${i}"`);
    for (const e of s.stores || []) {
      if (!stores.has(e.store)) { errors.push(`step ${s.id}: unknown store "${e.store}"`); continue; }
      usedStores.add(e.store);
      if ((d.tables || []).length) for (const n of e.tables || []) {
        if (!tableKeys.has(`${e.store}/${n}`)) warnings.push(`step ${s.id}: table "${n}" of store "${e.store}" is not declared in tables[]`);
      }
    }
    if (!s.where || !s.where.length) noWhere++;
    if (!s.stores || !s.stores.length) noStores++;
  }
  for (const is of d.issues || []) for (const o of is.options || []) for (const id of o.touches || []) {
    if (!stepIds.has(id)) errors.push(`issue ${is.id}: option touches unknown step "${id}"`);
  }
  for (const c of d.comparisons || []) c.rows.forEach((r, i) => {
    if (r.length !== c.columns.length + 1) errors.push(`comparison ${c.id}: row ${i} has ${r.length} cells, expected ${c.columns.length + 1} (label + one per column)`);
  });
  for (const id of stores) if (!usedStores.has(id)) warnings.push(`store "${id}" is declared but no step uses it`);
  if (!(d.caveats || []).length) warnings.push('no caveats: state what was NOT verified or not read');
  if (noWhere) warnings.push(`${noWhere} of ${stepCount} step(s) have no "where" (code / doc location that proves them)`);
  if ((d.stores || []).length && noStores === stepCount) warnings.push('stores are declared but no step lists any');
  return { errors, warnings, stepCount, stepIds };
}

function loadAndCheck(file, strict) {
  const schema = readJson(SCHEMA_PATH);
  const data = readJson(file);
  const errs = [];
  validate(schema, schema, data, '', errs);
  let sem = { errors: [], warnings: [], stepCount: 0 };
  if (!errs.length) sem = semantic(data);
  const errors = [...errs, ...sem.errors];
  const warnings = sem.warnings;
  for (const w of warnings) console.error('warning: ' + w);
  if (errors.length) {
    for (const e of errors.slice(0, 40)) console.error('error: ' + e);
    if (errors.length > 40) console.error(`... and ${errors.length - 40} more`);
    die(`${file} does not match the contract (${errors.length} error(s)). Fix the JSON and run again.`);
  }
  if (strict && warnings.length) die(`--strict: ${warnings.length} warning(s)`);
  return { schema, data, sem };
}

function readOverlay(p) {
  const o = readJson(p);
  const flat = o && typeof o === 'object' && o.strings && typeof o.strings === 'object' && Object.keys(o).length === 1 ? o.strings : o;
  if (!flat || typeof flat !== 'object' || Array.isArray(flat)) die(`${p}: expected a flat object {"/pointer": "English text"}`);
  return flat;
}
function applyOverlay(schema, data, overlay) {
  const items = [];
  collectI18n(schema, schema, data, '', items);
  const known = new Set(items.map((i) => i.ptr));
  let applied = 0; const unknown = [];
  for (const [ptr, en] of Object.entries(overlay)) {
    if (typeof en !== 'string' || !en.trim()) continue;
    if (!known.has(ptr)) { unknown.push(ptr); continue; }
    const { parent, key } = locate(data, ptr);
    const cur = parent[key];
    parent[key] = typeof cur === 'string' ? { ru: cur, en } : { ...cur, en };
    applied++;
  }
  return { applied, unknown };
}
function coverage(schema, data) {
  const items = []; collectI18n(schema, schema, data, '', items);
  let needs = 0, done = 0;
  for (const it of items) {
    const ru = ruOf(it.value);
    if (!CYRILLIC.test(ru)) continue; // language-neutral (identifiers, English already)
    needs++;
    if (typeof it.value === 'object' && it.value.en) done++;
  }
  return { needs, done, total: items.length };
}

function cmdValidate(a) {
  const file = a._[1]; if (!file) die('usage: validate <content.json> [--strict]');
  const { sem } = loadAndCheck(file, !!a.strict);
  console.log(`OK: ${file} matches the contract (${sem.stepCount} steps)`);
}

function cmdExtract(a) {
  const file = a._[1]; if (!file) die('usage: extract <content.json> [--out ru.json] [--all]');
  const { schema, data } = loadAndCheck(file, false);
  const items = []; collectI18n(schema, schema, data, '', items);
  const out = {}; let chars = 0;
  for (const it of items) {
    const ru = ruOf(it.value);
    const hasEn = typeof it.value === 'object' && it.value.en;
    if (!a.all && (hasEn || !CYRILLIC.test(ru))) continue;
    out[it.ptr] = ru; chars += ru.length;
  }
  const json = JSON.stringify(out, null, 2) + '\n';
  if (a.out && a.out !== true) { writeFile(a.out, json); console.error(`extracted ${Object.keys(out).length} string(s), ${chars} chars -> ${a.out}`); }
  else process.stdout.write(json);
}

function cmdMerge(a) {
  const file = a._[1]; if (!file || !a.en || !a.out || a.en === true || a.out === true) die('usage: merge <content.json> --en en.json --out merged.json');
  const { schema, data } = loadAndCheck(file, false);
  const r = applyOverlay(schema, data, readOverlay(a.en));
  writeFile(a.out, JSON.stringify(data, null, 2) + '\n');
  console.log(`merged ${r.applied} English value(s) -> ${a.out}` + (r.unknown.length ? `; ${r.unknown.length} unknown pointer(s) ignored` : ''));
}

function cmdBuild(a) {
  const file = a._[1]; if (!file) die('usage: build <content.json> [--en en.json] [--out page.html] [--strict] [--open]');
  const { schema, data, sem } = loadAndCheck(file, !!a.strict);
  let note = '';
  if (a.en && a.en !== true) {
    const r = applyOverlay(schema, data, readOverlay(a.en));
    note = `English overlay: ${r.applied} value(s) applied` + (r.unknown.length ? `, ${r.unknown.length} unknown pointer(s) ignored (e.g. ${r.unknown[0]})` : '');
  }
  const cov = coverage(schema, data);
  data._build = { en_done: cov.done, en_needs: cov.needs }; // for the page's "EN: translated N of M" hint only
  let tpl;
  try { tpl = fs.readFileSync(TEMPLATE_PATH, 'utf8'); } catch (e) { die(`cannot read template: ${e.message}`); }
  if (!tpl.includes(DATA_MARKER)) die('template has no data marker; reinstall the skill');
  const title = ruOf(data.meta.title).replace(/`/g, '');
  const json = JSON.stringify(data).replace(/</g, '\\u003c').replace(/\u2028/g, '\\u2028').replace(/\u2029/g, '\\u2029');
  const html = tpl.replace(TITLE_MARKER, () => title.replace(/&/g, '&amp;').replace(/</g, '&lt;')).replace(DATA_MARKER, () => json);
  const out = (a.out && a.out !== true) ? a.out : path.join(path.dirname(file), path.basename(file).replace(/\.json$/i, '') + '.html');
  writeFile(out, html);
  const hasEn = cov.done > 0;
  console.log(`wrote ${out}`);
  console.log(`${data.phases.length} phase(s), ${sem.stepCount} step(s), ${(data.stores || []).length} store(s), ${(data.tables || []).length} table(s), ${(data.issues || []).length} issue(s)`);
  console.log(hasEn ? `languages: RU + EN (EN covers ${cov.done} of ${cov.needs} Russian strings)${note ? '; ' + note : ''}` : 'languages: RU only (no language switch shown)');
  if (a.open) {
    const abs = path.resolve(out);
    if (process.platform === 'win32') spawn('cmd', ['/c', 'start', '', abs], { detached: true, stdio: 'ignore' }).unref();
    else spawn(process.platform === 'darwin' ? 'open' : 'xdg-open', [abs], { detached: true, stdio: 'ignore' }).unref();
  }
}

function cmdSkeleton() {
  const sk = {
    schema: 'research-pipeline/1',
    meta: { title: 'Заголовок исследования', subtitle: 'как это работает сейчас', generated: new Date().toISOString().slice(0, 10) },
    intro: { summary: 'Ответ одним абзацем: что это и как работает.' },
    layers: [{ id: 'ui', label: 'UI', tone: 'blue' }, { id: 'api', label: 'Backend', tone: 'violet' }],
    stores: [{ id: 'pg', label: 'Postgres', kind: 'database', engine: 'PostgreSQL, схема public', description: 'Что тут лежит для этого потока.' }],
    tables: [{ store: 'pg', name: 'example_table', purpose: 'Что в таблице.', writers: 'Кто и когда пишет.' }],
    phases: [{
      id: '1', title: 'Первая фаза', actor: 'кто · где',
      steps: [{
        id: '1.1', title: 'Первый шаг', summary: 'Одна строка: что происходит.',
        layers: ['api'],
        stores: [{ store: 'pg', tables: ['example_table'], access: 'write', note: 'какие колонки' }],
        blocks: [{ type: 'text', text: 'Подробности. Можно `код` и **жирный**.' }],
        where: [{ path: 'src/file.ts', symbol: 'functionName', lines: '10-40' }]
      }]
    }],
    caveats: ['Что не проверено или не прочитано.'],
    sources: [{ path: 'src/file.ts' }]
  };
  process.stdout.write(JSON.stringify(sk, null, 2) + '\n');
}

function help() {
  console.log(`research-pipeline helper
  node pipeline.mjs build <content.json> [--en en.json] [--out page.html] [--strict] [--open]
  node pipeline.mjs validate <content.json> [--strict]
  node pipeline.mjs extract <content.json> [--out ru.json] [--all]
  node pipeline.mjs merge <content.json> --en en.json --out merged.json
  node pipeline.mjs skeleton`);
}

const args = parseArgs(process.argv.slice(2));
switch (args._[0]) {
  case 'build': cmdBuild(args); break;
  case 'validate': cmdValidate(args); break;
  case 'extract': cmdExtract(args); break;
  case 'merge': cmdMerge(args); break;
  case 'skeleton': cmdSkeleton(); break;
  case undefined: case 'help': case '--help': help(); break;
  default: die(`unknown command "${args._[0]}" (try: build, validate, extract, merge, skeleton)`);
}
