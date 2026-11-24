import fs from 'node:fs';
import path from 'node:path';
import { args, cli, files, repoRoot } from './us-script-support.mjs';
import { toPosixRel } from './engine/runtime.mjs';

const backend = /Mouse\.IsOver|Event\.current|\bGUI\.|GUIUtility|\bWidgets\.(Button|Label|BeginScrollView|EndScrollView|DrawBoxSolid|TextField)|Verse\.Widgets\.|\bGenMapUI\./g;
const button = /UiNative\s*\.\s*Button\s*\(/g;
const blank = '\x01';
const whitelist = new Map([
  ['Patches/Patch_GlobalControlsUtility_CameraIndicator.cs', 'Frozen camera indicator fallback: legacy Verse Widgets.Label only.'],
  ['UI/SettingsWindowOwner.cs', 'Maintainer task-60: legacy settings opener outside a UiKit session; retire when the opener gets a context or the shell retires.'],
  ['Patches/Patch_SettingsEntries.cs', 'WO-US06-UIUX-20261025 UI06-ENTRY: native menu/options entry only; retire when vanilla exposes a public mod entry seam.'],
]);

// Keep offsets and line breaks. Comments are not whitespace in the overload metric.
function stripComments(source) {
  let result = '';
  let state = 'code';
  for (let i = 0; i < source.length; i++) {
    const ch = source[i];
    const next = source[i + 1];
    if (state === 'line' || state === 'block') {
      if (state === 'block' && ch === '*' && next === '/') {
        result += blank + blank; i++; state = 'code';
      } else {
        result += ch === '\n' || ch === '\r' ? ch : blank;
        if (state === 'line' && (ch === '\n' || ch === '\r')) state = 'code';
      }
    } else if (state === 'code' && ch === '/' && (next === '/' || next === '*')) {
      result += blank + blank; i++; state = next === '/' ? 'line' : 'block';
    } else if (state === 'code' && ch === '@' && next === '"') {
      result += '@"'; i++; state = 'verbatim';
    } else {
      result += ch;
      if (state === 'code' && (ch === '"' || ch === "'")) state = ch;
      else if (state === 'verbatim' && ch === '"' && next === '"') { result += next; i++; }
      else if (state === 'verbatim' && ch === '"') state = 'code';
      else if ((state === '"' || state === "'") && ch === '\\' && next !== undefined) { result += next; i++; }
      else if (state === ch) state = 'code';
    }
  }
  return result;
}

function hasContext(source, start) {
  let depth = 1;
  for (let i = start; i < source.length; i++) {
    if (source[i] === '(') depth++;
    if (source[i] === ')' && --depth === 0) return false;
    if (source[i] === ',' && depth === 1) return true;
  }
  return false;
}

function scan(source) {
  const code = stripComments(source);
  const hits = [...code.matchAll(backend)].map((entry) => ({ entry, match: entry[0] }));
  for (const entry of code.matchAll(button)) {
    if (!hasContext(code, entry.index + entry[0].length)) hits.push({ entry, match: 'UiNative.Button(' });
  }
  const lines = code.split(/\r?\n/);
  return hits.map(({ entry, match }) => {
    const line = code.slice(0, entry.index).split('\n').length;
    return { line, match, code: lines[line - 1].replaceAll(blank, ' ').trim() };
  }).sort((a, b) => a.line - b.line);
}

function selfTest() {
  const offending = scan(probeOffending);
  const clean = scan(probeClean);
  const overloads = scan(probeOverloads);
  if (offending.length !== 1 || !offending[0].code.includes('ButtonInvisible') || clean.length !== 0) {
    throw new Error('UI boundary self-test failed (code, comments or clean control).');
  }
  const codes = overloads.map((hit) => hit.code).join('\n');
  if (overloads.length !== 3 || !['DrawRaw', 'DrawNested', 'DrawSpaced'].every((name) => codes.includes(name)) ||
      /DrawWithContext|DrawProtectedAcrossLines/.test(codes)) throw new Error('UI boundary self-test failed (button overloads).');
}

cli(import.meta.url, (argv) => {
  const f = args(argv, ['project-root']);
  selfTest();
  console.log('selftest: existing comment, clean-code and overload controls passed');
  const root = path.join(path.resolve(repoRoot, f['project-root'] || '.'), 'Source/UniversalSqueaker');
  const inputs = [...files(root, ['obj', 'bin'])].filter((name) => /\.cs$/i.test(name));
  const seen = new Map();
  let hovers = 0;
  let failed = false;
  const fail = (message) => { failed = true; console.error('[FAIL] ' + message); };
  const clipboard = 'Diagnostics/SqueakDiagnosticsClipboard.cs';
  const expectedClipboard = 'usingUnityEngine;namespaceUniversalSqueaker;internalstaticclassSqueakDiagnosticsClipboard{internalstaticvoidWrite(stringtext)=>GUIUtility.systemCopyBuffer=text;}';
  let clipboardValid = false;
  for (const file of inputs) {
    const rel = toPosixRel(root, file);
    const source = fs.readFileSync(file, 'utf8');
    const hits = scan(source);
    seen.set(rel, hits.length);
    hovers += hits.filter((hit) => hit.match === 'Mouse.IsOver').length;
    if (rel === clipboard) {
      clipboardValid = stripComments(source).replace(/[\s\x01]/g, '') === expectedClipboard &&
        hits.length === 1 && hits[0].match === 'GUIUtility';
      if (clipboardValid) continue;
    }
    if (!whitelist.has(rel)) for (const hit of hits) fail(rel + ':' + hit.line + ' ' + hit.match + ' <- ' + hit.code);
  }
  if (!clipboardValid) fail('DIAG-07 requires exactly the sole clipboard setter; no extra member, getter or rendering.');
  if (hovers) fail('Expected zero raw Mouse.IsOver; use UiNative.IsMouseOver.');
  for (const [file, reason] of whitelist) {
    if (!seen.has(file)) fail('Whitelist path no longer exists: ' + file);
    else if (!seen.get(file)) console.log('NOTE only-shrink: ' + file + ' has no hits.');
    else console.log('exempt ' + file + ' x' + seen.get(file) + ' — ' + reason);
  }
  console.log('scan: ' + inputs.length + ' files; raw Mouse.IsOver=' + hovers + '; whitelist=' + whitelist.size);
  if (failed) process.exitCode = 1;
  else console.log('UI BOUNDARY AUDIT CLEAN');
});

const probeOffending = "using UnityEngine;\nusing Verse;\npublic class Offending {\n    // A comment that says Widgets.ButtonInvisible(rect) and Mouse.IsOver(rect) is still a comment.\n    void Draw(Rect r) { if (Widgets.ButtonInvisible(r)) { Close(); } }\n}";

const probeClean = "using UnityEngine;\npublic class Clean {\n    // GUI.Label is avoided here because it does not clip; see the boundary gate.\n    void Draw(Rect r) { UiThemeDraw.Surface(r, theme, fill, border); }\n}";

const probeOverloads = "using Verse;\npublic class Overloads {\n    void DrawRaw(Rect r) { if (UiNative.Button(r)) { Close(); } }\n    void DrawWithContext(Rect r, UiWidgetContext ctx) { if (UiNative.Button(r, ctx)) { Close(); } }\n    void DrawNested(Rect r) { if (UiNative.Button(new Rect(0f, 0f, r.width, r.height))) { Close(); } }\n    void DrawSpaced(Rect r) { if (UiNative . Button(r)) { Close(); } }\n    void DrawProtectedAcrossLines(Rect r, UiWidgetContext ctx) { if (UiNative.Button(\n        r, ctx)) { Close(); } }\n}";
