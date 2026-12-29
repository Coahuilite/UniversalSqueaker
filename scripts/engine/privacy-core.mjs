import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import zlib from 'node:zlib';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { resolveGitExe, sha256Buffer } from './runtime.mjs';

const BS = String.fromCharCode(92);
export const PATH_PATTERN_JS = /(?<![A-Za-z0-9/:\\])[A-Za-z]:[\\/]{1,2}/;
const UNC_COMPONENT = `[^\\]\\[(){}\\s${BS}${BS}/"'|<>?*:;=,+]+`;
export const UNC_PATTERN_JS = new RegExp(`(${BS.repeat(4)}${UNC_COMPONENT}[${BS}${BS}/]${UNC_COMPONENT}|${BS.repeat(4)}[?.]${BS.repeat(2)}(UNC${BS.repeat(2)}|[A-Za-z]:))`);
export const POSIX_HOME_JS = /(?<![A-Za-z0-9/:])\/(?:home|Users)\/[\p{L}\p{N}._-]+/u;
export const EMAIL_JS = /(?<![A-Za-z0-9._%+-])[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}/g;
export const PUBLISHED_ID_JS = /(?:<PublishedFileId\b[^<>]*>\s*\d+|\bPublishedFileId["']?\s*[:=]\s*["']?0*[1-9]\d*)/i;
const BINARY_EXT_RE = /\.(dll|png|jpg|jpeg|gif|tga|bmp|zip|pdb|ttf|otf|mp3|ogg|wav)$/i;
const NOREPLY_RE = /^[^<]+ <[0-9]+\+[^@]+@users\.noreply\.github\.com>$/;
const BOT_RE = /^GitHub <noreply@github\.com>$/;
export const ALLOWED_EMAIL_RE = /^(?:noreply@github\.com|[^@]+@(?:users\.noreply\.github\.com|example\.(?:com|org|net)|localhost|w3\.org))$/i;

export const CRED_PATTERNS = [
  ['github-classic-pat', 'ghp_[A-Za-z0-9]{36}', /ghp_[A-Za-z0-9]{36}/],
  ['github-fine-grained', 'github_pat_[A-Za-z0-9_]{20,}', /github_pat_[A-Za-z0-9_]{20,}/],
  ['github-auth', 'gh[ours]_[A-Za-z0-9]{36}', /gh[ours]_[A-Za-z0-9]{36}/],
  ['gitlab-token', 'glpat-[A-Za-z0-9_-]{20,}', /glpat-[A-Za-z0-9_-]{20,}/],
  ['npm-token', 'npm_[A-Za-z0-9]{36}', /npm_[A-Za-z0-9]{36}/],
  ['google-api-key', 'AIza[0-9A-Za-z_-]{35}', /AIza[0-9A-Za-z_-]{35}/],
  ['slack-token', 'xox[baprs]-[A-Za-z0-9-]{10,}', /xox[baprs]-[A-Za-z0-9-]{10,}/],
  ['openai-style-key', '(^|[^A-Za-z0-9_-])sk-[A-Za-z0-9_-]{20,}', /(?<![A-Za-z0-9_-])sk-[A-Za-z0-9_-]{20,}/],
  ['aws-access-key', '(AKIA|ASIA)[0-9A-Z]{16}', /(?:AKIA|ASIA)[0-9A-Z]{16}/],
  ['private-key-block', `${'-----'}BEGIN ([A-Z0-9]+ )*PRIVATE KEY-----`, new RegExp(`${'-----'}BEGIN ([A-Z0-9]+ )*PRIVATE KEY-----`)],
];

export function resolveRuntimeIdentity() {
  let username = process.env.USERNAME?.trim() || process.env.USER?.trim() || '';
  let usernameSource = username ? 'env' : '';
  if (!username) {
    try {
      username = os.userInfo().username?.trim() || '';
      if (username) usernameSource = 'os.userInfo';
    } catch {}
  }
  if (!username) {
    const profile = process.platform === 'win32' ? process.env.USERPROFILE : process.env.HOME;
    const base = profile && path.isAbsolute(profile) ? path.basename(profile).trim() : '';
    if (base) {
      username = base;
      usernameSource = 'profile-basename';
    }
  }
  let hostname = process.env.COMPUTERNAME?.trim() || '';
  if (!hostname) {
    try {
      hostname = os.hostname()?.trim() || '';
    } catch {}
  }
  if (!username || !hostname) {
    throw new Error('Cannot determine the effective runtime identities (username/hostname).');
  }
  return { username, hostname, usernameSource };
}

function escapeRegex(s) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

const PNG_SIG = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
const PNG_INFLATE = { maxOutputLength: 16 * 1024 * 1024 };

export function extractPngMetadataChunks(bytes) {
  const texts = [];
  const names = [];
  const parseErrors = [];
  if (!Buffer.isBuffer(bytes) || bytes.length < 8 || !bytes.subarray(0, 8).equals(PNG_SIG)) {
    parseErrors.push('invalid PNG signature');
    return { text: '', names, parseErrors };
  }
  let i = 8;
  let sawIend = false;
  while (i < bytes.length) {
    if (i + 12 > bytes.length) {
      parseErrors.push(`truncated PNG chunk header at offset ${i}`);
      break;
    }
    const len = bytes.readUInt32BE(i);
    if (len > bytes.length - i - 12) {
      parseErrors.push(`truncated PNG chunk at offset ${i}`);
      break;
    }
    const type = bytes.subarray(i + 4, i + 8).toString('ascii');
    const data = bytes.subarray(i + 8, i + 8 + len);
    if (type === 'tEXt') {
      names.push(type);
      texts.push(`${type}: ${data.toString('latin1')}`);
    } else if (type === 'zTXt') {
      names.push(type);
      const nul = data.indexOf(0);
      if (nul < 0 || nul + 2 > data.length || data[nul + 1] !== 0) {
        parseErrors.push('malformed zTXt chunk');
        texts.push(`${type}: ${data.toString('latin1')}`);
      } else {
        const keyword = data.subarray(0, nul).toString('latin1');
        try {
          texts.push(`${type}: ${keyword}\0${zlib.inflateSync(data.subarray(nul + 2), PNG_INFLATE).toString('latin1')}`);
        } catch {
          parseErrors.push('unreadable zTXt compressed stream');
        }
      }
    } else if (type === 'iTXt') {
      names.push(type);
      const nul1 = data.indexOf(0);
      const compFlag = nul1 >= 0 && nul1 + 2 < data.length ? data[nul1 + 1] : -1;
      const compMethod = nul1 >= 0 && nul1 + 2 < data.length ? data[nul1 + 2] : -1;
      const nul2 = nul1 >= 0 ? data.indexOf(0, nul1 + 3) : -1;
      const nul3 = nul2 >= 0 ? data.indexOf(0, nul2 + 1) : -1;
      if (nul3 < 0 || (compFlag !== 0 && compFlag !== 1)) {
        parseErrors.push('malformed iTXt chunk');
        texts.push(`${type}: ${data.toString('utf8')}`);
      } else {
        const header = data.subarray(0, nul3 + 1).toString('utf8');
        const payload = data.subarray(nul3 + 1);
        if (compFlag === 1) {
          if (compMethod !== 0) {
            parseErrors.push(`unsupported iTXt compression method ${compMethod}`);
          } else {
            try {
              texts.push(`${type}: ${header}\n${zlib.inflateSync(payload, PNG_INFLATE).toString('utf8')}`);
            } catch {
              parseErrors.push('unreadable iTXt compressed stream');
            }
          }
        } else {
          texts.push(`${type}: ${header}\n${payload.toString('utf8')}`);
        }
      }
    } else if (type === 'eXIf' || type === 'caBX') {
      names.push(type);
      const extracted = extractPrintableStrings(data, 4).join('\n');
      if (extracted) texts.push(`${type}: ${extracted}`);
    }
    i += 12 + len;
    if (type === 'IEND') {
      sawIend = true;
      break;
    }
  }
  if (!sawIend && parseErrors.length === 0) {
    parseErrors.push('missing PNG IEND terminator');
  }
  if (sawIend && i !== bytes.length) parseErrors.push('data after PNG terminator');
  return { text: texts.join('\n'), names, parseErrors };
}

export function extractPrintableStrings(bytes, minLen = 6) {
  const out = [];
  let run = '';
  for (let i = 0; i < bytes.length; i += 1) {
    const b = bytes[i];
    if (b >= 32 && b <= 126) {
      run += String.fromCharCode(b);
    } else {
      if (run.length >= minLen) out.push(run);
      run = '';
    }
  }
  if (run.length >= minLen) out.push(run);

  for (const startOffset of [0, 1]) {
    run = '';
    for (let i = startOffset; i + 1 < bytes.length; i += 2) {
      const lo = bytes[i];
      const hi = bytes[i + 1];
      if (hi === 0 && lo >= 32 && lo <= 126) {
        run += String.fromCharCode(lo);
      } else {
        if (run.length >= minLen) out.push(run);
        run = '';
      }
    }
    if (run.length >= minLen) out.push(run);
  }
  return out;
}

// Never include a match, a Git pathname or a native process error in a finding.
export class AuditError extends Error {}

const TEXT_RULES = [
  ['personal-path', PATH_PATTERN_JS],
  ['unc-path', UNC_PATTERN_JS],
  ['posix-home', POSIX_HOME_JS],
  ['local identity', /(?<![A-Za-z0-9/:\\])\\{1,2}(?:users|home)\\{1,2}[\p{L}\p{N}._-]+/iu],
  ['local-file-uri', /\bfile:\/+(?:[a-z]:[\\/]|(?:home|users)\/[\p{L}\p{N}._-]+)/iu],
  ['published-file-id-value', PUBLISHED_ID_JS],
  ...CRED_PATTERNS.map(([label, , re]) => ['credential ' + label, re]),
  ['credential URL', /\b(?:https?|ftps?|ssh|git):\/\/[^\s/:@?#]*:[^\s/@?#]+@/i],
  ['credential private key', /-{5}BEGIN PGP PRIVATE KEY BLOCK-{5}/],
  ['credential webhook', /(?:discord(?:app)?\.com\/api\/webhooks\/\d+\/|hooks\.slack\.com\/services\/)[\w/-]{24,}/i],
  ['credential authorization', /\b(?:bearer|authorization\s*:\s*basic)[ \t]+[A-Za-z0-9._~+/-]{16,}={0,2}/i],
  ['credential assignment', /\b(?:api[_-]?key|client[_-]?secret|access[_-]?token|auth[_-]?token|password|passwd)["']?\s*[:=]\s*["']?[A-Za-z0-9+/_~.-]{12,}/i],
];

function textRules(text, runtime = []) {
  const rules = new Set();
  function check(value) {
    for (const [label, pattern] of TEXT_RULES) {
      if (pattern.test(value)) rules.add(label);
    }
    if (value.includes('@')) {
      // A repository SSH locator is not a mailbox. Keep the rest of the line.
      const prose = value.replace(/(?<![A-Za-z0-9._%+-])git@github\.com:(?=[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+\.git\b)/g, '');
      if (prose.match(EMAIL_JS)?.some(email => !ALLOWED_EMAIL_RE.test(email))) rules.add('non-placeholder email');
    }
    if (runtime.some(({ token, boundary }) => value.includes(token) && boundary.test(value))) {
      rules.add('local identity');
    }
  }
  check(text);
  if (/%[\da-f]{2}/i.test(text)) {
    check(text.replace(/(?:%[0-9a-f]{2})+/gi, run => Buffer.from(run.replaceAll('%', ''), 'hex').toString('utf8')));
  }
  return rules;
}

function binaryMetadata(bytes, png) {
  if (png) {
    const meta = extractPngMetadataChunks(bytes);
    return { text: meta.text, errors: meta.parseErrors };
  }
  return { text: extractPrintableStrings(bytes, 4).join('\n'), errors: [] };
}

export function scanTextForPrivacy(text, { includeRuntime = true } = {}) {
  const runtime = includeRuntime ? runtimeTokens() : [];
  return [...textRules(String(text ?? ''), runtime)];
}

// Also used by the software packer. Its entry labels and return shape stay intact.
export function scanBinaryBufferForPrivacy(bytes, fileLabel, isPng) {
  const { text, errors } = binaryMetadata(bytes, isPng);
  const hits = [];
  if (errors.length) hits.push(fileLabel + ': unreadable PNG metadata (' + errors.join('; ') + ')');
  for (const rule of textRules(text, runtimeTokens())) hits.push(fileLabel + ': ' + rule);
  return hits;
}

function filenameRules(name, policy, runtime) {
  const rules = textRules(name, runtime);
  const forbidden = policy === 'path-component'
    ? name.split(/[\\/]/).some(part => /^(users?|workspace)$/i.test(part))
    : /(^|\/)users?\/|workspace/i.test(name);
  if (forbidden || /[A-Za-z]:|\\\\/.test(name)) rules.add('forbidden filename');
  if (/(^|[\\/])PublishedFileId\.txt$/i.test(name)) rules.add('PublishedFileId.txt');
  if (/(^|[\\/])(?:\.env(?:\..*)?|\.netrc|\.git-credentials|id_(?:dsa|rsa|ecdsa|ed25519)|[^/]+\.(?:pfx|p12|kdbx))$/i.test(name)) {
    rules.add('private configuration or key file');
  }
  return rules;
}

// Raw binary-safe Git input/output. Keep names and runtime identities out of argv.
// Do not use replacement objects, textconv, an external diff or a lazy remote fetch.
export function auditGit(root, args, input, allowMissing = false) {
  const result = spawnSync(resolveGitExe(), ['--no-pager', '--no-replace-objects', '-C', root, ...args], {
    env: { ...process.env, GIT_NO_LAZY_FETCH: '1', GIT_OPTIONAL_LOCKS: '0' },
    input, stdio: [input === undefined ? 'ignore' : 'pipe', 'pipe', 'pipe'],
    maxBuffer: 128 * 1024 * 1024, timeout: 120000, windowsHide: true,
  });
  if (!result.error && result.status === 0) return result.stdout;
  if (allowMissing && !result.error && result.status === 1) return null;
  throw new AuditError('Cannot inspect repository (git ' + args[0] + ' failed).');
}

const utf8 = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true });
const oid = /^(?:[0-9a-f]{40}|[0-9a-f]{64})$/;

function records(bytes) {
  if (!bytes.length) return [];
  if (bytes.at(-1) !== 0) throw new AuditError('Incomplete Git path inventory.');
  return utf8.decode(bytes.subarray(0, -1)).split('\0');
}

function indexEntries(root) {
  return records(auditGit(root, ['ls-files', '--stage', '-z'])).map(row => {
    const [mode, id, stage] = row.slice(0, row.indexOf('\t')).split(' ');
    const name = row.slice(row.indexOf('\t') + 1);
    if (!name || !oid.test(id) || stage !== '0') throw new AuditError('Unresolved or malformed Git index.');
    return { mode, id, name };
  });
}

// A rev-list object name alone is not an inventory of paths: one blob can
// reappear at a different name, including a case-only rename or a merge.
function changedPaths(root, commits, { earlier, local, outgoing, supplemental }) {
  // Keep commit headers: one tree walk tells us both where a blob occurs and
  // whether any change to that exact pair is outside the approved history.
  const paths = new Map();
  const raw = records(auditGit(root, ['diff-tree', '--stdin', '--root', '-m', '-r', '--no-renames',
    '--no-ext-diff', '--no-textconv', '--diff-filter=AMT', '--raw', '--no-abbrev', '-z'],
  [...commits].join('\n') + '\n'));
  let rev;
  for (let i = 0; i < raw.length;) {
    const row = raw[i++];
    if (commits.has(row)) {
      rev = row;
      continue;
    }
    const fields = /^:[0-7]{6} ([0-7]{6}) [a-f0-9]+ ([a-f0-9]+) [AMT]$/.exec(row);
    const name = raw[i++];
    if (!rev || !fields || !oid.test(fields[2]) || !name) throw new AuditError('Invalid historical path record.');
    const [, mode, id] = fields;
    if (!paths.has(id)) paths.set(id, new Map());
    const names = paths.get(id);
    const entry = names.get(name) ?? { mode, name, historic: true, reviewed: true };
    if (mode !== '120000') entry.mode = mode;
    entry.outgoing ||= outgoing.has(rev);
    entry.supplemental ||= supplemental.has(rev);
    entry.local ||= local.has(rev);
    entry.reviewed &&= earlier.has(rev);
    names.set(name, entry);
  }
  return paths;
}

// Size the batches before reading them. An object with missing bytes/type or
// out-of-order framing must never silently drop itself or the following blob.
function objectInventory(root, ids) {
  if (!ids.length) return [];
  if (ids.some(id => !oid.test(id))) throw new AuditError('Invalid Git object identifier.');
  const rows = auditGit(root, ['cat-file', '--batch-check'], ids.join('\n') + '\n').toString('ascii').trimEnd().split('\n');
  if (rows.length !== ids.length) throw new AuditError('Incomplete Git object inventory.');
  return rows.map((row, i) => {
    const [id, type, length] = row.split(' ');
    const size = Number(length);
    if (id !== ids[i] || !['commit', 'tag', 'tree', 'blob'].includes(type) || !Number.isSafeInteger(size) || size < 0) {
      throw new AuditError('Missing or malformed reachable Git object.');
    }
    return { id, type, size };
  });
}

function visitObjects(root, objects, visit) {
  for (let start = 0; start < objects.length;) {
    let size = 0, end = start;
    do {
      size += objects[end++].size + 96;
    } while (end < objects.length && size + objects[end].size < 16 * 1024 * 1024);
    const batch = objects.slice(start, end);
    const bytes = auditGit(root, ['cat-file', '--batch', '--buffer'], batch.map(o => o.id + '\n').join(''));
    let pos = 0;
    for (const object of batch) {
      const nl = bytes.indexOf(10, pos);
      const header = object.id + ' ' + object.type + ' ' + object.size;
      const next = nl + 1 + object.size;
      if (nl < 0 || bytes.toString('ascii', pos, nl) !== header || bytes[next] !== 10) {
        throw new AuditError('Incomplete Git object stream.');
      }
      visit(object, bytes.subarray(nl + 1, next));
      pos = next + 1;
    }
    if (pos !== bytes.length) throw new AuditError('Unexpected Git object data.');
    start = end;
  }
}

function candidatesFromList(file) {
  const names = utf8.decode(fs.readFileSync(file)).replace(/^\uFEFF/, '').split(/\r?\n/).map(s => s.trim()).filter(Boolean);
  if (!names.length) throw new AuditError('Candidate list is empty.');
  return names.map(name => {
    if (path.parse(name).root || /(^|[\\/])(?:dist|bin|obj|\.git)([\\/]|$)/i.test(name) || /\.local\.(?:props|psd1)$/i.test(name)) {
      throw new AuditError('Candidate must be a repository-relative, non-private file.');
    }
    return { name, mode: '100644' };
  });
}

// Walk supplied components before normalization. In particular, do not cancel
// a link followed by ".." or use a Git pathspec to read a candidate.
function workingBytes(root, name, directories, candidate) {
  let parent = root;
  const parts = name.split(path.sep === '/' ? '/' : /[\\/]/);
  for (const [i, part] of parts.entries()) {
    if (!part || part === '.') continue;
    if (part === '..') {
      if (parent === root) throw new AuditError('Path escapes the repository.');
      parent = path.dirname(parent);
      continue;
    }
    let spelling = part;
    if (process.platform === 'win32') {
      // Classify directory entries first: lstat can follow an unknown reparse tag.
      if (!directories.has(parent)) {
        directories.set(parent, new Map(fs.readdirSync(parent, { withFileTypes: true }).map(e => [e.name, e])));
      }
      const entries = directories.get(parent);
      let entry = entries.get(part);
      if (!entry) {
        const matches = [...entries.values()].filter(e => e.name.toLowerCase() === part.toLowerCase());
        if (!matches.length && !candidate && !fs.existsSync(path.join(parent, part))) return;
        if (matches.length !== 1) throw new AuditError('Cannot verify path spelling or directory entry.');
        [entry] = matches;
      }
      if (entry.isSymbolicLink() || (!entry.isDirectory() && !entry.isFile())) {
        throw new AuditError('Symbolic link or reparse point in audit input.');
      }
      spelling = entry.name;
    }
    parent = path.join(parent, spelling);
    const stat = fs.lstatSync(parent, { throwIfNoEntry: false });
    if (!stat && !candidate) return; // Tracked worktree deletion, not an index deletion.
    if (!stat || stat.isSymbolicLink() || (i === parts.length - 1 ? !stat.isFile() : !stat.isDirectory())) {
      throw new AuditError('Missing or non-regular file in audit input.');
    }
  }
  return { bytes: fs.readFileSync(parent), spelling: path.relative(root, parent).split(path.sep).join('/') };
}

function content(bytes, name) {
  const png = bytes.subarray(0, PNG_SIG.length).equals(PNG_SIG) || /\.png$/i.test(name);
  const bom = bytes.length >= 2 && bytes.readUInt16BE(0);
  const wide = bom === 0xfffe || bom === 0xfeff;
  if (png || (!wide && (BINARY_EXT_RE.test(name) || bytes.includes(0)))) {
    const meta = binaryMetadata(bytes, png);
    return { text: meta.text, binary: true, malformed: meta.errors.length > 0 };
  }
  const decoder = new TextDecoder(wide ? (bom === 0xfffe ? 'utf-16le' : 'utf-16be') : 'utf-8', { fatal: true });
  try {
    return { text: decoder.decode(bytes) };
  } catch {
    return { text: bytes.toString('utf8'), malformed: true };
  }
}

function checkIdentity(object, bytes, policy, runtime, identities, report) {
  const raw = utf8.decode(bytes);
  const split = raw.indexOf('\n\n');
  const header = raw.slice(0, split);
  const fields = {};
  const roles = object.type === 'commit' ? ['author', 'committer'] : ['tagger'];
  if (split === -1) throw new AuditError('Malformed commit or tag message.');
  for (const role of roles) {
    const lines = header.split('\n').filter(line => line.startsWith(role + ' '));
    const identity = lines.length === 1 && /^(.+ <[^<>]*>) \d+ [+-]\d{4}$/.exec(lines[0].slice(role.length + 1))?.[1];
    if (!identity || (!NOREPLY_RE.test(identity) && !BOT_RE.test(identity) && !policy.acceptedAutomationIdentities?.includes(identity))) {
      report('unaccepted ' + role);
    }
    if (identity) {
      identities.add(identity);
      fields[role] = identity;
    }
  }
  // Inspect the raw bytes as well as the parsed identities. This includes tag
  // names and trailers without mailmap rewrites or pretty-format truncation.
  for (const rule of textRules(raw, runtime)) {
    if (rule === 'local identity' && NOREPLY_RE.test(fields.author) && BOT_RE.test(fields.committer)) {
      const name = fields.author.slice(0, fields.author.indexOf(' <'));
      // Only defer a username match confined to this one author display field.
      // A second occurrence anywhere (including encoded prose) still fails.
      if (runtime.some(t => t.account && t.token === name) &&
          !textRules(raw.replace('\nauthor ' + name + ' <', '\nauthor <'), runtime).has(rule)) {
        report(rule, fields.author);
        continue;
      }
    }
    report(rule);
  }
}

// The existing authorization is an integrity commitment to a closed set of
// (Git object id, exact Git path, rule) triples. Never derive it from matches,
// account names, candidate content or an environment-specific denylist.
function historyApprovals(bytes, expected) {
  if (!expected || sha256Buffer(bytes) !== expected) {
    throw new AuditError('Historical approval integrity mismatch; restore the reviewed policy.');
  }
  return new Set(JSON.parse(utf8.decode(bytes)));
}

function runtimeTokens() {
  if (process.env.GITHUB_ACTIONS === 'true' || process.env.TF_BUILD === 'True') return [];
  const { username, hostname } = resolveRuntimeIdentity();
  return [...new Set([username, hostname])].map(token => ({
    token, account: token === username && token !== hostname,
    boundary: new RegExp('(?<![A-Za-z0-9])' + escapeRegex(token) + '(?![A-Za-z0-9])'),
  }));
}

const HISTORY_CACHE_VERSION = 1;
const HISTORY_CACHE_FILE = 'us-privacy-audit-cache.json';

function isMarkdownDoc(name, fileMode) {
  return fileMode !== '120000' && /\.md$/i.test(name) && !/^dist[\\/]/i.test(name);
}

// Local-only, content-addressed cache for clean immutable historical blobs.
// Any change in audit scripts, policy, historical exceptions, or runtime identity
// invalidates the entire cache via its combined SHA-256 key; no raw identity is stored.
function openHistoryCache(root, policy, runtime, cacheInputs) {
  try {
    const rawDir = auditGit(root, ['rev-parse', '--git-common-dir']).toString('utf8').trim();
    if (!rawDir) return null;
    const gitDir = path.isAbsolute(rawDir) ? rawDir : path.resolve(root, rawDir);
    const file = path.join(gitDir, HISTORY_CACHE_FILE);
    const parts = [Buffer.from('us-privacy-cache-v' + HISTORY_CACHE_VERSION + '\0')];
    const sources = [
      fileURLToPath(import.meta.url),
      ...cacheInputs,
      path.join(root, 'scripts/repo.config.json'),
      ...(policy.historyExceptionsFile ? [path.join(root, policy.historyExceptionsFile)] : []),
    ];
    for (const src of sources) {
      parts.push(Buffer.from(path.basename(src) + '\0'), fs.readFileSync(src), Buffer.from('\0'));
    }
    for (const item of runtime) parts.push(Buffer.from(item.token + '\0'));
    const key = sha256Buffer(Buffer.concat(parts));
    const blobs = new Map();
    if (fs.existsSync(file)) {
      try {
        const parsed = JSON.parse(fs.readFileSync(file, 'utf8'));
        if (parsed && parsed.version === HISTORY_CACHE_VERSION && parsed.key === key && parsed.blobs && typeof parsed.blobs === 'object') {
          for (const [id, flags] of Object.entries(parsed.blobs)) {
            if (oid.test(id) && (flags === 1 || flags === 3)) blobs.set(id, flags);
          }
        }
      } catch {
        // Treat a corrupted cache file as an empty cache and self-heal on write.
      }
    }
    return { file, key, blobs, dirty: false };
  } catch {
    return null;
  }
}

function saveHistoryCache(cache, activeBlobIds) {
  if (!cache || !cache.dirty) return;
  try {
    const entries = {};
    for (const [id, flags] of cache.blobs) {
      if (activeBlobIds.has(id)) entries[id] = flags;
    }
    const tmp = cache.file + '.tmp.' + process.pid;
    fs.writeFileSync(tmp, JSON.stringify({ version: HISTORY_CACHE_VERSION, key: cache.key, blobs: entries }));
    fs.renameSync(tmp, cache.file);
  } catch {
    // Non-fatal (e.g. read-only .git directory in sandboxed runs).
  }
}

export async function runPrivacyAudit(options) {
  const {
    repoRoot: root, policy = {}, fullHistory = false, prePush = false, staged = false, candidateList = '',
    publicDocRules, approvalSeal, historicalPolicyBlob, reviewedThrough, reviewedMetadata, validatePolicy,
    pushTips = [], outgoing = new Set(), supplemental = new Set(), refNames = new Set(), log = console.log,
    noCache = false, showPaths = false, cacheInputs = [],
  } = options;
  if ((candidateList && (staged || fullHistory || prePush)) || (staged && (fullHistory || prePush))) {
    throw new AuditError('Run candidate, index and history reviews separately.');
  }

  const mode = candidateList ? 'candidate-list' : staged ? 'staged' : 'working-tree';
  const findings = new Map();
  const runtime = runtimeTokens();
  const allowPaths = Boolean(showPaths && runtime.length);
  const approved = new Set();
  let approvals, selected = 0, binaries = 0, historyBinaries = 0, historyDocs = 0;
  function fail(scope, rule, location) {
    const label = scope + ': ' + rule;
    if (!findings.has(label)) findings.set(label, { count: 0, examples: new Set() });
    const group = findings.get(label);
    group.count++;
    if (runtime.length && group.examples.size < 10) group.examples.add(location);
  }

  function accepted(id, name, rule) {
    const proof = sha256Buffer([id, name, rule].join('\0'));
    if (!approvals?.has(proof)) return false;
    approved.add(proof);
    return true;
  }

  function scan(bytes, entries, id) {
    // A rename may also change how bytes should be interpreted. Reuse the
    // text scan, but always evaluate names, exact exceptions and link bases.
    const views = new Map();
    let cacheable = true;
    let checkedNonPubDoc = false;
    for (const entry of entries) {
      const { name, mode: fileMode, historic } = entry;
      const scope = !historic ? mode : entry.outgoing ? 'outgoing' : entry.local ? 'local history' : 'history';
      const eligible = historic && entry.reviewed && !entry.outgoing;
      const nameHits = filenameRules(name, policy.filenamePolicy, runtime);
      const redactedLocation = id ? 'blob ' + id.slice(0, 12) : 'file #' + entry.number;
      const contentLocation = allowPaths && nameHits.size === 0
        ? (historic && id ? name + ' (' + id.slice(0, 12) + ')' : name)
        : redactedLocation;
      for (const rule of nameHits) fail(scope, 'name: ' + rule, redactedLocation);
      if (!['100644', '100755', '120000'].includes(fileMode)) {
        fail(scope, 'unsupported file mode', contentLocation);
        cacheable = false;
        continue;
      }
      if (name === 'scripts/repo.config.json' && validatePolicy) {
        validatePolicy(JSON.parse(utf8.decode(bytes)).privacy);
        cacheable = false;
      }
      if (name === policy.historyExceptionsFile && !(eligible && id === historicalPolicyBlob)) {
        const policySet = historyApprovals(bytes, approvalSeal);
        if (!historic) approvals = policySet;
        cacheable = false;
      } else if (name === policy.historyExceptionsFile) {
        cacheable = false;
      }
      const kind = /\.png$/i.test(name) ? 'png' : BINARY_EXT_RE.test(name) ? 'binary' : 'auto';
      if (!views.has(kind)) {
        const data = content(bytes, name);
        views.set(kind, { ...data, rules: textRules(data.text, runtime) });
      }
      const { text, binary, malformed, rules } = views.get(kind);
      if (binary) {
        if (historic) historyBinaries++;
        else binaries++;
        cacheable = false;
      }
      if (malformed) {
        fail(scope, binary ? 'unreadable binary metadata' : 'invalid text encoding', contentLocation);
        cacheable = false;
      }
      if (rules.size > 0) cacheable = false;
      for (const rule of rules) {
        const label = (binary ? 'metadata: ' : '') + rule;
        if (eligible && accepted(id, name, label)) continue;
        fail(scope, label, contentLocation);
      }
      if (publicDocRules && isMarkdownDoc(name, fileMode)) {
        if (historic) historyDocs++;
        // Link layout and encoding are publication checks for the selected
        // bytes and changed outgoing documents, not retroactive format rules.
        const publication = !historic || entry.outgoing || entry.supplemental;
        if (binary || malformed || /[\x00-\x08\x0b\x0c\x0e-\x1f\x7f]/.test(text)) {
          if (publication) fail(scope, 'public-doc: unreadable or binary Markdown', contentLocation);
          cacheable = false;
        } else {
          const docHits = publicDocRules(name, text, publication);
          if (docHits.size > 0) cacheable = false;
          else if (!publication) checkedNonPubDoc = true;
          for (const rule of docHits) fail(scope, 'public-doc: ' + rule, contentLocation);
        }
      }
    }
    return cacheable ? (checkedNonPubDoc ? 3 : 1) : 0;
  }

  const entries = candidateList ? candidatesFromList(candidateList) : indexEntries(root);
  if (staged) {
    if (!entries.length) throw new AuditError('Git index is empty.');
    if (policy.requireStagedCleanMatch && auditGit(root, ['diff', '--name-only', '-z']).length) {
      fail(mode, 'working tree differs from index', 'index');
    }
    const byId = new Map();
    for (const entry of entries) {
      if (!byId.has(entry.id)) byId.set(entry.id, []);
      byId.get(entry.id).push(entry);
    }
    visitObjects(root, objectInventory(root, [...byId.keys()]), ({ id, type }, bytes) => {
      if (type !== 'blob') throw new AuditError('Cannot review a non-blob index entry.');
      const group = byId.get(id);
      scan(bytes, group, id);
      selected += group.length;
    });
  } else {
    const directories = new Map();
    for (const [i, entry] of entries.entries()) {
      try {
        const file = workingBytes(root, entry.name, directories, Boolean(candidateList));
        if (!file) continue;
        const name = candidateList ? file.spelling : entry.name;
        scan(file.bytes, [{ ...entry, number: i + 1, name }]);
        selected++;
      } catch (error) {
        fail(mode, error instanceof AuditError ? error.message : 'cannot inspect file', 'file #' + (i + 1));
      }
    }
  }
  if (!candidateList && policy.historyExceptionsFile && !approvals) throw new AuditError('Missing reviewed history policy.');
  log(mode + ': ' + selected + ' file(s), ' + binaries + ' binary metadata source(s)');
  log(runtime.length ? 'runtime identities: ' + runtime.length + ' checked' : 'runtime identities: skipped (hosted runner)');

  if (!candidateList && !staged) {
    if (fullHistory && auditGit(root, ['rev-parse', '--is-shallow-repository']).toString().trim() !== 'false') {
      throw new AuditError('Full privacy review needs complete local history; shallow clone rejected.');
    }
    const revArgs = ['rev-list', '--objects', '--no-object-names', '--all', ...pushTips];
    if (!fullHistory) revArgs.push('--filter=tree:0');
    const ids = auditGit(root, revArgs).toString('ascii').trim().split(/\s+/).filter(Boolean);
    const objects = objectInventory(root, ids);
    const commits = objects.filter(o => o.type === 'commit').map(o => o.id);
    const metadata = objects.filter(o => o.type === 'commit' || o.type === 'tag');
    if (!commits.length) throw new AuditError('No commits to review.');
    const commitIds = new Set(commits);
    const earlier = commitIds.has(reviewedThrough)
      ? new Set(auditGit(root, ['rev-list', reviewedThrough]).toString('ascii').trim().split('\n')) : new Set();
    // Local tracking refs label findings only. They cannot waive a check,
    // replace the actual hook destination or prove the state of a server.
    const local = fullHistory ? new Set(auditGit(root, ['rev-list', '--all', ...pushTips, '--not', '--remotes'])
      .toString('ascii').split(/\s+/).filter(Boolean)) : new Set();
    const identities = new Set();
    // Git may enumerate a later squash before the reviewed one. Resolve both
    // in memory after the single metadata pass, without a stored identity list.
    const pendingAuthors = [];
    let reviewedAuthor;
    visitObjects(root, metadata, (object, bytes) => {
      const scope = (outgoing.has(object.id) ? 'outgoing ' : local.has(object.id) ? 'local ' : '') + object.type;
      checkIdentity(object, bytes, policy, runtime, identities, (rule, author) => {
        if (!outgoing.has(object.id) && earlier.has(object.id) && accepted(object.id, '', rule)) return;
        if (author && reviewedMetadata) {
          if (sha256Buffer([object.id, '', rule].join('\0')) === reviewedMetadata) reviewedAuthor = author;
          pendingAuthors.push({ author, scope, id: object.id });
          return;
        }
        fail(scope, rule, object.id.slice(0, 12));
      });
    });
    let publicAuthors = 0;
    for (const { author, scope, id } of pendingAuthors) {
      if (author === reviewedAuthor) publicAuthors++;
      else fail(scope, 'local identity', id.slice(0, 12));
    }
    if (publicAuthors) log('metadata: ' + publicAuthors + ' recognized public GitHub author field(s)');
    log('metadata: ' + commits.length + ' commit(s), ' + (metadata.length - commits.length)
      + ' annotated tag(s), ' + identities.size + ' distinct identity/identities');

    if (fullHistory) {
      const named = auditGit(root, ['for-each-ref', '--format=%(refname)', 'refs/heads', 'refs/tags']);
      const refs = new Set([...refNames, ...utf8.decode(named).split('\n').filter(Boolean)]);
      for (const name of refs) {
        for (const rule of textRules(name, runtime)) fail('ref name', rule, 'refs');
      }
      const paths = changedPaths(root, commitIds, { earlier, local, outgoing, supplemental });
      const blobs = objects.filter(o => o.type === 'blob');
      if (paths.size !== blobs.length || blobs.some(o => !paths.has(o.id)) ||
          [...outgoing, ...supplemental].some(id => !commitIds.has(id))) {
        throw new AuditError('Reachable objects and historical path inventory disagree.');
      }
      const cache = !noCache && runtime.length ? openHistoryCache(root, policy, runtime, cacheInputs) : null;
      const blobsToScan = [];
      let pairs = 0, cachedBlobs = 0;
      for (const blob of blobs) {
        const list = [...paths.get(blob.id).values()];
        const flags = cache ? (cache.blobs.get(blob.id) || 0) : 0;
        const needsDoc = Boolean(publicDocRules) && list.some(e => isMarkdownDoc(e.name, e.mode));
        const canSkip = (flags & 1) !== 0 && (!needsDoc || (flags & 2) !== 0) && list.every(e =>
          !e.outgoing && !e.supplemental &&
          e.name !== 'scripts/repo.config.json' && e.name !== policy.historyExceptionsFile &&
          !/\.png$/i.test(e.name) && !BINARY_EXT_RE.test(e.name));
        if (canSkip) {
          cachedBlobs++;
          pairs += list.length;
          for (const entry of list) {
            const scope = entry.local ? 'local history' : 'history';
            const redactedLocation = 'blob ' + blob.id.slice(0, 12);
            const nameHits = filenameRules(entry.name, policy.filenamePolicy, runtime);
            for (const rule of nameHits) fail(scope, 'name: ' + rule, redactedLocation);
            if (!['100644', '100755', '120000'].includes(entry.mode)) {
              const loc = allowPaths && nameHits.size === 0 ? entry.name + ' (' + blob.id.slice(0, 12) + ')' : redactedLocation;
              fail(scope, 'unsupported file mode', loc);
              continue;
            }
            if (publicDocRules && isMarkdownDoc(entry.name, entry.mode)) historyDocs++;
          }
        } else {
          blobsToScan.push(blob);
        }
      }
      visitObjects(root, blobsToScan, ({ id }, bytes) => {
        const names = paths.get(id);
        const cleanFlags = scan(bytes, names.values(), id);
        if (cache && cleanFlags) {
          const merged = (cache.blobs.get(id) || 0) | cleanFlags;
          if (cache.blobs.get(id) !== merged) {
            cache.blobs.set(id, merged);
            cache.dirty = true;
          }
        }
        pairs += names.size;
      });
      if (cache) {
        if (cache.blobs.size > paths.size) cache.dirty = true;
        saveHistoryCache(cache, new Set(paths.keys()));
      }
      log('history: ' + blobs.length + ' unique blob(s), ' + pairs + ' blob/path pair(s), '
        + historyDocs + ' Markdown, ' + historyBinaries + ' binary metadata source(s)');
      if (cache) log('history-cache: ' + cachedBlobs + ' cached, ' + blobsToScan.length + ' scanned');
      log('history: ' + approved.size + ' exact accepted historical debt tuple(s)');
      log('history: ' + local.size + ' commit(s) outside locally recorded remote-tracking history');
    }
  }

  if (prePush) {
    if (auditGit(root, ['status', '--porcelain=v1', '-z']).length) fail('pre-push', 'working tree is dirty', 'worktree');
    if (policy.requireRemoteOnPrePush !== false && !auditGit(root, ['config', '--name-only', '--get-regexp', '^remote\\..*\\.url$'], undefined, true)) {
      fail('pre-push', 'no git remote configured', 'configuration');
    }
  }
  const failures = [...findings].map(([rule, { count, examples }]) =>
    rule + ' (' + count + ')' + (examples.size ? '; ' + [...examples].join(', ') : ''));
  for (const failure of failures) log('[FAIL] ' + failure);
  return { ok: failures.length === 0, failures, knownHits: [...approved] };
}
