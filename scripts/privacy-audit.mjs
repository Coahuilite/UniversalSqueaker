import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { AuditError, auditGit, runPrivacyAudit } from './engine/privacy-core.mjs';
import { parseCliArgs } from './engine/runtime.mjs';

const repoRoot = path.dirname(path.dirname(fileURLToPath(import.meta.url)));

// Integrity of the authorized historical tuples, not hashes of private strings.
// The old policy is only recognized as historical data.
const approvalSeal = 'fbea66b35bb56757d69f2a166cbc47cb5d103f4f11214590a5aafd620f30f73b';
const historicalPolicyBlob = '0f7a1169a112e941f1cfdab80d7f640df1c50b8e';
const reviewedThrough = 'bb2b9f0b96886928bb3f4a5354754755739a170c';
// The existing object/path/rule commitment locates a reviewed GitHub author
// at runtime. Do not store an identity or extend the file-history approvals.
const reviewedMetadata = '4d093ae9d55f382bc62f937be9e0fd801660f40243662b86697a8706c89cd083';

function validatePolicy(policy) {
  if (Object.keys(policy).length !== 5 || policy.historyExceptionsFile !== 'scripts/privacy-history-exceptions.json' ||
      !Array.isArray(policy.acceptedAutomationIdentities) || policy.acceptedAutomationIdentities.length ||
      policy.filenamePolicy !== 'substring' || policy.requireRemoteOnPrePush !== true || policy.requireStagedCleanMatch !== false) {
    throw new AuditError('Unexpected US privacy policy. Do not add identity lists or change approval scope.');
  }
}

// Expand only block-prefix tabs. Slicing N columns then leaves the unused
// spaces of a split tab without changing tabs in the Markdown content.
function expandBlockTabs(line) {
  if (!line.includes('\t')) return line;
  const prefix = /^[ \t>]*(?:(?:[-+*]|[0-9]{1,9}[.)])[ \t]+)?/.exec(line)[0];
  let expanded = '';
  for (const ch of prefix) expanded += ch === '\t' ? ' '.repeat(4 - expanded.length % 4) : ch;
  return expanded + line.slice(prefix.length);
}

// Keep code examples out of the link scan. A fence closes only with its own
// marker; an inline code span closes with a backtick run of exactly its length.
function* markdownProse(text) {
  let fence = '', quoteDepth = 0, listIndents = [0], lines = [];
  function finishBlock() {
    const block = lines.join('\n').replace(/(?<![\\`])(`+)(?!`)[\s\S]*?(?<!`)\1(?!`)/g, 'CODE');
    lines = [];
    return block;
  }
  for (const raw of [...text.split('\n'), '']) {
    let line = expandBlockTabs(raw);
    const prefix = /^(?: {0,3}> ?)+/.exec(line)?.[0] || '';
    const depth = prefix.split('>').length - 1;
    line = line.slice(prefix.length);
    let listIndent = listIndents.at(-1);
    const inItem = !line.trim() || line.startsWith(' '.repeat(listIndent));
    if (fence && depth >= quoteDepth && inItem) {
      const close = /^ {0,3}(`+|~+)[ \t]*$/.exec(line.slice(listIndent));
      if (depth === quoteDepth && close?.[1].startsWith(fence)) fence = '';
      continue;
    }
    fence = ''; // Leaving a list item or quotation also ends its code block.
    const leftItem = !inItem && depth === quoteDepth;
    if (depth !== quoteDepth) listIndents = [0];
    else if (leftItem) listIndents = listIndents.filter(n => line.startsWith(' '.repeat(n)));
    listIndent = listIndents.at(-1);
    quoteDepth = depth;
    line = line.slice(listIndent);
    if (!lines.length && line.startsWith('    ')) continue; // Indented code cannot interrupt a paragraph.
    const divider = /^ {0,3}(?:(?:\*[ \t]*){3,}|(?:_[ \t]*){3,}|(?:-[ \t]*){3,})$/.test(line);
    const item = !divider && /^ {0,3}(?:[-+*]|(\d{1,9})[.)])(?: {1,4}(?=\S)| |$)/.exec(line);
    if (item && (!lines.length || leftItem || ((!item[1] || Number(item[1]) === 1) && line.slice(item[0].length).trim()))) {
      if (lines.length) yield finishBlock();
      listIndents.push(listIndent + item[0].length);
      line = line.slice(item[0].length);
      if (line.startsWith('    ')) continue;
    }
    const marker = /^ {0,3}(`{3,}|~{3,})(.*)$/.exec(line);
    if (marker && !(marker[1][0] === '`' && marker[2].includes('`'))) fence = marker[1];
    if (!fence && line.trim()) lines.push(line);
    if (lines.length && (fence || divider || !line.trim() || /^ {0,3}(?:#{1,6}(?:\s|$)|(?:=+|-+)[ \t]*$)/.test(line))) {
      yield finishBlock();
    }
  }
}

// A bare destination can contain balanced parentheses. Stop at its closing
// delimiter, not at a parenthesis that belongs to the path itself.
function linkDestination(tail, inline) {
  const input = tail.trimStart();
  const angle = input.startsWith('<');
  let i = angle ? 1 : 0, depth = 0;
  for (; i < input.length; i++) {
    const c = input[i];
    if (c === '\\' && /[!-/:-@\[-`{-~]/.test(input.charAt(i + 1))) { i++; continue; }
    if (angle) {
      if (c === '>') break;
      if (c === '<' || c === '\n') return;
    } else {
      if (/\s/.test(c) || (c === ')' && depth === 0)) break;
      if (c === '(') depth++;
      if (c === ')') depth--;
    }
  }
  if (depth || (angle && input[i] !== '>')) return;
  const rest = input.slice(i + (angle ? 1 : 0));
  if (inline && !/^(?:\s+(?:"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|\((?:\\.|[^)\\])*\)))?\s*\)/.test(rest)) return;
  return decodeDestination(input.slice(angle ? 1 : 0, i));
}

let namedReferences;
function decodeDestination(raw) {
  // One pass: an escaped ampersand or the result of &amp; cannot start another reference.
  return raw.replace(/\\([!-/:-@\[-`{-~])|&(?:#([0-9]{1,7})|#[xX]([\da-fA-F]{1,6})|([a-zA-Z][a-zA-Z0-9]*));/g,
    (literal, escaped, decimal, hex, name) => {
      if (escaped) return escaped;
      if (name) return (namedReferences ??= htmlNamedReferences()).get(name) ?? literal;
      const code = decimal ? Number(decimal) : parseInt(hex, 16);
      return String.fromCodePoint(code === 0 || code > 0x10ffff || (code >= 0xd800 && code <= 0xdfff) ? 0xfffd : code);
    });
}

function publicDocRules(name, text, publication) {
  const rules = new Set();
  text = text.replace(/\r\n?/g, '\n');
  const header = text.startsWith('---') && /^---[ \t]*\n([\s\S]*?)^---[ \t]*$/m.exec(text);
  // Strip only the first mapping key's indentation. Nested fields stay indented.
  const indent = header && header.index === 0 && /^( *)(?![ \t#\n])[^\n]+?:(?=[ \t]|$)/m.exec(header[1]);
  const fields = indent ? header[1].split('\n').filter(s => s.startsWith(indent[1])).map(s => s.slice(indent[1].length)).join('\n') : '';
  if (/^["']?document_type["']?[ \t]*:[ \t]+["']?(?:work_order|dispatch|worker_report|coordinator_summary)["']?[ \t]*(?:#.*)?$/im.test(fields) &&
      /^["']?(?:work_order_id|attempt_id|writeScope)["']?[ \t]*:([ \t]|$)/im.test(fields)) {
    rules.add('private exchange frontmatter: remove internal dispatch metadata');
  }
  for (const block of markdownProse(text)) {
    if (/(?:^|\s)file:\/\/[^\s<>]/i.test(block)) rules.add('file URI: use a repository link or public URL');
    const opens = [];
    for (const token of block.matchAll(/\\[!-/:-@\[-`{-~]|<file:\/\/[^<>\x00-\x20]*>|\[|\]/gi)) {
      if (token[0][0] === '<') { rules.add('file URI: use a repository link or public URL'); continue; }
      if (token[0] === '[') { opens.push(token.index); continue; }
      if (token[0] !== ']' || !opens.length) continue;
      const start = opens.pop(), end = token.index + 1;
      const inline = block[end] === '(';
      if (!inline && !(block[end] === ':' && /^ {0,3}$/.test(block.slice(block.lastIndexOf('\n', start) + 1, start)))) continue;
      const target = linkDestination(block.slice(end + 1), inline);
      if (!target) continue;
      if (/^file:\/\//i.test(target)) {
        rules.add('file URI: use a repository link or public URL');
        continue;
      }
      if (!publication || /^(?:[a-z][a-z0-9+.-]*:|\/|#|\?)/i.test(target)) continue;
      let local = target.split(/[?#]/, 1)[0];
      // Decode valid runs independently so a literal or malformed percent cannot hide a control byte.
      local = local.replace(/(?:%[0-9a-f]{2})+/gi, run => Buffer.from(run.replaceAll('%', ''), 'hex').toString('utf8'));
      if (/[\x00-\x1f\x7f]/.test(local)) {
        rules.add('invalid link target: remove control characters from the path');
        continue;
      }
      const resolved = path.resolve(repoRoot, path.dirname(name), local.replaceAll('\\', '/'));
      const rel = path.relative(repoRoot, resolved);
      if (rel === '..' || rel.startsWith('..' + path.sep) || path.isAbsolute(rel)) {
        rules.add('repo-escaping relative link: link inside the repository or use a public URL');
      }
    }
  }
  return rules;
}

function docGit(args) {
  return auditGit(repoRoot, args).toString('utf8');
}

function outgoingRevisions(rangeArgs) {
  return docGit(['rev-list', ...rangeArgs]).trim().split(/\s+/).filter(Boolean);
}

function upstreamRevisions() {
  docGit(['rev-parse', '--verify', '--quiet', 'refs/heads/main']);
  const branch = auditGit(repoRoot, ['symbolic-ref', '--quiet', 'HEAD'], undefined, true)?.toString().trim();
  const upstream = branch && docGit(['for-each-ref', '--format=%(upstream)', branch]).trim();
  if (!upstream) {
    const local = outgoingRevisions(['HEAD', '--not', '--remotes']);
    console.log('pre-push: no configured upstream; additional Markdown review of ' + local.length
      + ' HEAD commit(s) outside local tracking refs. No destination-specific range verified.');
    return { supplemental: new Set(local) };
  }
  const previous = docGit(['rev-parse', '--verify', '--end-of-options', upstream + '^{commit}']).trim();
  const commits = outgoingRevisions([previous + '..HEAD']);
  console.log('pre-push: ' + commits.length + ' commit(s) ahead of upstream');
  return { outgoing: new Set(commits) };
}

// Compare only the approved URL differences. Do not resolve paths, decode
// escapes, change credentials, or assume equivalent ports or protocols.
function normalizeRemoteUrl(url) {
  const stripSuffix = value => value.replace(/\/+$/, '').replace(/\.git$/, '').replace(/\/+$/, '');
  const absolute = /^([a-z][a-z0-9+.-]*):\/\/([^/?#]*)(.*)$/i.exec(url);
  if (absolute) {
    const [, scheme, authority, tail] = absolute;
    const at = authority.lastIndexOf('@') + 1;
    return scheme.toLowerCase() + '://' + authority.slice(0, at) + authority.slice(at).toLowerCase() + stripSuffix(tail);
  }
  // Git's SCP-style SSH URL has a host but no scheme. A drive path is local.
  const scp = !/^[a-z]:/i.test(url) && /^((?:[^@/\\:]+@)?)(\[[^\]]+\]|[^/\\:@]+):(?!:)(.*)$/.exec(url);
  if (scp) return scp[1] + scp[2].toLowerCase() + ':' + stripSuffix(scp[3]);
  return stripSuffix(url);
}

function requireNewRefRemote(remote, hookUrl) {
  if (!docGit(['remote']).split(/\r?\n/).includes(remote) || /[*?\[]/.test(remote)) {
    throw new AuditError('New ref requires a configured named remote, not a direct URL or pattern.');
  }
  const pushUrls = docGit(['remote', 'get-url', '--push', '--all', '--', remote]).replace(/\r?\n$/, '').split(/\r?\n/);
  if (pushUrls.length !== 1 || !pushUrls[0]) throw new AuditError('New ref requires exactly one configured push URL.');
  const pushUrl = normalizeRemoteUrl(pushUrls[0]);
  if (pushUrl !== normalizeRemoteUrl(hookUrl)) throw new AuditError('Configured push URL differs from Git hook push URL.');
  const fetchUrl = docGit(['remote', 'get-url', '--', remote]).replace(/\r?\n$/, '');
  if (!fetchUrl || normalizeRemoteUrl(fetchUrl) !== pushUrl) throw new AuditError('Fetch and push URLs differ.');
}

// Git supplies all updates, including tags and tips not named by a local ref.
// Keep the original object as well as the peeled commit for annotated tags.
function pushRange(remote, hookUrl) {
  const lines = fs.readFileSync(0, 'utf8').split(/\r?\n/);
  if (lines.at(-1) === '') lines.pop();
  const pushTips = new Set(), outgoing = new Set(), refNames = new Set();
  let verified = false;
  for (const [index, line] of lines.entries()) {
    const label = 'pre-push: record ' + (index + 1);
    const record = /^(\S+) ([0-9a-f]{40}|[0-9a-f]{64}) (\S+) ([0-9a-f]{40}|[0-9a-f]{64})$/.exec(line);
    if (!record || record[2].length !== record[4].length) throw new AuditError(label + ': invalid Git ref update record.');
    const [, , localSha, remoteRef, remoteSha] = record;
    if (/^0+$/.test(localSha)) {
      console.log(label + ': deletion; no outgoing commits');
      continue;
    }
    refNames.add(remoteRef);
    pushTips.add(localSha);
    const local = docGit(['rev-parse', '--verify', localSha + '^{commit}']).trim();
    let revisions;
    if (/^0+$/.test(remoteSha)) {
      if (!verified) requireNewRefRemote(remote, hookUrl);
      verified = true;
      revisions = outgoingRevisions([local, '--not', '--remotes=' + remote]);
    } else {
      const previous = docGit(['rev-parse', '--verify', remoteSha + '^{commit}']).trim();
      revisions = outgoingRevisions([previous + '..' + local]);
    }
    for (const rev of revisions) outgoing.add(rev);
    console.log(label + ': checking ' + revisions.length + ' outgoing commit(s)');
  }
  return { pushTips: [...pushTips], outgoing, refNames };
}

function readPolicy(staged) {
  const name = 'scripts/repo.config.json';
  const file = path.join(repoRoot, name);
  if (!staged && !fs.lstatSync(file).isFile()) throw new AuditError('Expected a regular policy file.');
  const bytes = staged ? auditGit(repoRoot, ['cat-file', 'blob', ':' + name]) : fs.readFileSync(file);
  const { privacy } = JSON.parse(bytes.toString('utf8'));
  validatePolicy(privacy);
  return privacy;
}

async function main(argv) {
  const { flags, positionals } = parseCliArgs(argv);
  const switches = ['full-history', 'pre-push', 'staged', 'git-hook', 'no-cache', 'show-paths'];
  const strings = ['candidate-list', 'push-remote', 'push-url'];
  if (positionals.length || argv.includes('--') || Object.entries(flags).some(([key, value]) =>
    !(switches.includes(key) && value === true) && !(strings.includes(key) && typeof value === 'string' && value.length))) {
    throw new AuditError('Unknown, repeated or invalid privacy audit option.');
  }
  const hook = flags['git-hook'], prePush = flags['pre-push'];
  const remote = hook ? process.env.US_PRIVACY_HOOK_REMOTE : flags['push-remote'];
  const url = hook ? process.env.US_PRIVACY_HOOK_URL : flags['push-url'];
  delete process.env.US_PRIVACY_HOOK_REMOTE;
  delete process.env.US_PRIVACY_HOOK_URL;
  if ((hook && (!remote || !url || flags['push-remote'] || flags['push-url'])) || Boolean(remote) !== Boolean(url)) {
    throw new AuditError('Git must provide both remote name and URL exactly once.');
  }
  if (flags['show-paths'] && (hook || process.env.GITHUB_ACTIONS === 'true' || process.env.TF_BUILD === 'True')) {
    throw new AuditError('--show-paths is only allowed in local interactive runs.');
  }
  if (remote && (prePush || flags.staged || flags['candidate-list'])) {
    throw new AuditError('Actual push records require a separate full-history review.');
  }
  if (remote && docGit(['rev-parse', '--is-shallow-repository']).trim() !== 'false') {
    throw new AuditError('pre-push: shallow clone cannot determine outgoing range; complete local history is required.');
  }
  const policy = readPolicy(flags.staged);
  const range = remote ? pushRange(remote, url) : prePush ? upstreamRevisions() : {};
  const result = await runPrivacyAudit({
    repoRoot, policy, publicDocRules, approvalSeal, historicalPolicyBlob, reviewedThrough, reviewedMetadata, validatePolicy, ...range,
    fullHistory: Boolean(flags['full-history'] || prePush || remote),
    prePush, staged: flags.staged, candidateList: flags['candidate-list'],
    noCache: Boolean(flags['no-cache']), showPaths: Boolean(flags['show-paths']),
    cacheInputs: [fileURLToPath(import.meta.url)],
  });
  console.log(result.ok ? 'PRIVACY AUDIT CLEAN' : 'PRIVACY AUDIT FAILED');
  if (!result.ok) process.exitCode = 1;
}

if (process.argv[1] && pathToFileURL(path.resolve(process.argv[1])).href === import.meta.url) {
  main(process.argv.slice(2)).catch(error => {
    const reason = error instanceof AuditError ? error.message : 'Cannot read or validate audit input.';
    console.error('[FAIL] ' + reason);
    console.error('PRIVACY AUDIT FAILED');
    process.exitCode = 1;
  });
}

// ASCII subset of WHATWG entities.json (semicolon-terminated names only).
// publicDocRules inspects ASCII link targets (file://, .., /, \, %xx, control bytes);
// non-ASCII entities (>= U+00A0) can never decode into any ASCII character.
function htmlNamedReferences() {
  const data = `
9=Tab a=NewLine 21=excl 22=QUOT,quot 23=num 24=dollar 25=percnt 26=AMP,amp 27=apos 28=lpar 29=rpar 2a=ast,midast
2b=plus 2c=comma 2e=period 2f=sol 3a=colon 3b=semi 3c=LT,lt 3d=equals 3e=GT,gt
3f=quest 40=commat 5b=lbrack,lsqb 5c=bsol 5d=rbrack,rsqb 5e=Hat 5f=UnderBar,lowbar 60=DiacriticalGrave,grave
66+6a=fjlig 7b=lbrace,lcub 7c=VerticalLine,verbar,vert 7d=rbrace,rcub
`;
  const names = new Map();
  for (const entry of data.trim().split(/\s+/)) {
    const [scalars, aliases] = entry.split('=');
    const value = String.fromCodePoint(...scalars.split('+').map(s => parseInt(s, 16)));
    for (const name of aliases.split(',')) names.set(name, value);
  }
  return names;
}
