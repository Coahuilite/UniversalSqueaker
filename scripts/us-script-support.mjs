import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { getVolumeRoot, isChildPath, loadJson, normalizeComparePath, parseCliArgs, runGitSync, spawnStreaming } from './engine/runtime.mjs';
import { assertNoTrackedDescendants, resolveRecoveryRoot } from './engine/dist-stage.mjs';

export const scriptsDir = path.dirname(fileURLToPath(import.meta.url));
export const repoRoot = path.dirname(scriptsDir);
export const config = loadJson(path.join(scriptsDir, 'repo.config.json'));
export const hosted = process.env.GITHUB_ACTIONS === 'true';
export const dotnet = process.platform === 'win32' ? 'dotnet.exe' : 'dotnet';

export function cli(url, fn) {
  if (!process.argv[1] || pathToFileURL(path.resolve(process.argv[1])).href !== url) return;
  Promise.resolve().then(() => fn(process.argv.slice(2))).catch((error) => {
    console.error((hosted || process.argv.includes('--ci-mode') || process.argv.includes('--check-ci-projection')) ? '[FAIL] Script failed; see the local verification receipt when available.' : error.message);
    process.exitCode = error.exitCode || 1;
  });
}

export function args(argv, strings = [], switches = []) {
  const parsed = parseCliArgs(argv);
  if (parsed.positionals.length) throw new Error('Use named options (see docs/build-and-debug.md).');
  for (const [key, value] of Object.entries(parsed.flags)) {
    if (strings.includes(key) && typeof value === 'string' && value.length) continue;
    if (switches.includes(key) && value === true) continue;
    throw new Error('Unknown, repeated or invalid option: --' + key);
  }
  return parsed.flags;
}

export function git(root, argv) {
  const result = runGitSync(root, argv);
  if (result.exitCode !== 0) throw Object.assign(new Error('git ' + argv[0] + ' failed: ' + result.stderr), { exitCode: result.exitCode });
  return String(result.stdout).trim();
}

export async function command(root, executable, argv, { log = () => {}, env } = {}) {
  log('$ ' + executable + ' ' + JSON.stringify(argv));
  const result = await spawnStreaming(executable, argv, { cwd: root, env });
  for (const output of [result.stdout, result.stderr]) if (output.length) log(String(output).trimEnd());
  if (result.exitCode !== 0) throw Object.assign(new Error(path.basename(executable) + ' exited ' + result.exitCode), { exitCode: result.exitCode });
}

export function appendOutput(name, value) {
  if (process.env.GITHUB_OUTPUT) fs.appendFileSync(process.env.GITHUB_OUTPUT, name + '=' + value + '\n');
}

export function fileExists(file) {
  return fs.existsSync(file) && fs.statSync(file).isFile();
}

export function* files(dir, skipDirs = []) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const child = path.join(dir, entry.name);
    if (entry.isSymbolicLink()) throw new Error('Unexpected link in input tree: ' + child);
    if (entry.isDirectory() && !skipDirs.includes(entry.name)) yield* files(child, skipDirs);
    if (entry.isFile()) yield child;
  }
}

// Read the repository's small metadata documents without resolving DTDs or external entities.
export function xml(file) {
  const source = fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '');
  const document = { children: [], text: '' };
  const stack = [document];
  const tokens = /<!--[\s\S]*?-->|<\?[\s\S]*?\?>|<!\[CDATA\[[\s\S]*?\]\]>|<\/?[A-Za-z_][\w:.-]*(?:[^<>"']|"[^"]*"|'[^']*')*>|[^<]+/gy;
  let at = 0;
  while (at < source.length) {
    tokens.lastIndex = at;
    const token = tokens.exec(source)?.[0];
    if (!token) throw new Error('Malformed or unsupported XML: ' + file);
    at += token.length;
    const node = stack.at(-1);
    if (token.startsWith('<!--') || token.startsWith('<?')) continue;
    if (token.startsWith('<![CDATA[')) node.text += token.slice(9, -3);
    else if (token.startsWith('</')) {
      if (stack.length === 1 || token.slice(2, -1).trim() !== node.name) throw new Error('Unbalanced XML: ' + file);
      stack.pop();
    } else if (token.startsWith('<')) {
      const open = /^<([\w:.-]+)([\s\S]*?)(\/?)>$/.exec(token);
      const attributes = Object.create(null);
      const attr = /\s+([\w:.-]+)\s*=\s*(?:"([^"]*)"|'([^']*)')/gy;
      let offset = 0;
      while (open[2].slice(offset).trim()) {
        attr.lastIndex = offset;
        const item = attr.exec(open[2]);
        if (!item || Object.hasOwn(attributes, item[1])) throw new Error('Invalid XML attribute: ' + file);
        attributes[item[1]] = item[2] ?? item[3];
        offset = attr.lastIndex;
      }
      const child = { name: open[1], attributes, children: [], text: '' };
      node.children.push(child);
      if (!open[3]) stack.push(child);
    } else node.text += token;
  }
  if (stack.length !== 1 || document.children.length !== 1 || document.text.trim()) throw new Error('Invalid XML document: ' + file);
  return document.children[0];
}

export function select(node, ...names) {
  return names.reduce((nodes, name) => nodes.flatMap((entry) => entry.children.filter((child) => child.name === name)), [node]);
}

export function value(node, ...names) {
  const matches = select(node, ...names);
  return matches.length === 1 ? matches[0].text.trim() : '';
}

export function containsPath(parent, child) {
  return isChildPath(parent, child) || normalizeComparePath(parent) === normalizeComparePath(child);
}

export function statOrMissing(file) {
  try { return fs.lstatSync(file); } catch (error) {
    if (error.code === 'ENOENT') return null;
    throw error;
  }
}

// The Core path check is repo-scoped. Validate external destinations from the volume root as well.
export function assertPlainPath(target) {
  if (/^(?:\\\\|\/\/)/.test(target)) throw new Error('Use a canonical local filesystem path.');
  for (let p = target; ; p = path.dirname(p)) {
    const stat = statOrMissing(p);
    if (stat && (stat.isSymbolicLink() || normalizeComparePath(fs.realpathSync.native(p)) !== normalizeComparePath(p))) {
      throw new Error('Refusing a reparse point or noncanonical path: ' + p);
    }
    if (p !== target && stat && !stat.isDirectory()) throw new Error('Expected directory ancestor: ' + p);
    if (p === path.dirname(p)) break;
  }
  return target;
}

export function usRecoveryRoot(root, exclusions = []) {
  const recovery = assertPlainPath(resolveRecoveryRoot(root, 'us'));
  const current = statOrMissing(recovery);
  if ((current && !current.isDirectory()) || getVolumeRoot(root) !== getVolumeRoot(recovery) ||
      containsPath(recovery, root) || [path.join(root, 'dist/ci-artifacts'), ...exclusions].some((p) => containsPath(p, recovery))) {
    throw new Error('US_RETIRE_ROOT must be on the same volume and outside the protected trees.');
  }
  if (containsPath(root, recovery)) assertNoTrackedDescendants(root, recovery);
  return recovery;
}
