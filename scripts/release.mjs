import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { args, assertPlainPath, cli, config, files, git, hosted, repoRoot, xml } from './us-script-support.mjs';
import { assertDistChildPath } from './engine/dist-stage.mjs';
import { sha256File } from './engine/runtime.mjs';
import { auditPublicArchiveBytes, auditPublicDirectoryBytes } from './engine/software-pack.mjs';
import { scanBinaryBufferForPrivacy } from './engine/privacy-core.mjs';
import { readAndValidateZipBuffer } from './engine/archive.mjs';
import { writeWorkshop } from './workshop.mjs';
import { bootstrapPath, checkReleaseImages, entryPath, frameworkManifest, imagePath, manifestPath,
  packageVersions, productFiles, sdkFiles, verifiedCandidate } from './pack-dev.mjs';

const repo = config.repository;
const names = ['UniversalSqueaker.zip', 'UniversalSqueaker.Framework.zip'];
const checksumFile = 'SHA256SUMS.txt';
const read = file => fs.readFileSync(file, 'utf8');
const save = (file, text) => fs.writeFileSync(file, text, { flag: 'wx' });
const run = (exe, argv, capture = false) => execFileSync(exe, argv, {
  cwd: repoRoot, windowsHide: true, encoding: 'utf8', stdio: capture ? ['ignore', 'pipe', 'inherit'] : 'inherit',
});
const node = (script, ...argv) => run(process.execPath, ['scripts/' + script + '.mjs', ...argv]);
const gh = (...argv) => run('gh', [...argv, '-R', repo], true).trim();
const rev = ref => git(repoRoot, ['rev-parse', '--verify', ref]);
const underDist = dir => assertPlainPath(assertDistChildPath(repoRoot, path.resolve(repoRoot, dir)));
const normalize = s => s.replaceAll('\r\n', '\n').trim();

function auditNotes(root, notes) {
  // Use a transient, ignored Markdown candidate. dist/ is private by policy.
  const file = '.release-draft-' + randomUUID() + '.md';
  const list = path.join(root, file + '.txt');
  save(list, file + '\n');
  save(path.join(repoRoot, file), notes);
  try { node('privacy-audit', '--candidate-list', list); }
  finally { fs.unlinkSync(path.join(repoRoot, file)); fs.unlinkSync(list); }
}

function checkPackages(dir, version, commit) {
  const steam = path.join(dir, 'Steam/UniversalSqueaker');
  const warnings = auditPublicDirectoryBytes(steam, 'Steam').violations;
  const common = [bootstrapPath, imagePath, manifestPath];
  const source = productFiles(repoRoot);
  const sdk = sdkFiles(repoRoot);
  const playerFiles = [...source, ...common, entryPath, 'version.txt'];
  const paths = [...files(steam)].map(file => path.relative(steam, file).replaceAll('\\', '/'));
  if (JSON.stringify(paths.sort()) !== JSON.stringify(playerFiles.sort()))
    throw new Error('Steam contents differ from the reviewed player file list.');
  for (const p of source) {
    if (sha256File(path.join(steam, p)) !== sha256File(path.join(repoRoot, p)))
      throw new Error('Steam source content mismatch: ' + p);
  }

  const versions = packageVersions(repoRoot);
  if (versions.version !== version) throw new Error('Release version differs from checkout.');
  const images = checkReleaseImages(steam, version, versions.frameworkVersion, rev(commit + '^{commit}'));
  const manifest = path.join(steam, manifestPath);
  const candidate = xml(manifest).children.find(node => node.name === 'Candidate');
  if (!candidate) throw new Error('Missing release candidate.');
  const record = verifiedCandidate(candidate.attributes, versions.frameworkVersion, images.framework.hash);
  if (read(manifest) !== frameworkManifest(record, true)) throw new Error('Wrong official Framework manifest.');

  for (const name of names) {
    const bytes = fs.readFileSync(path.join(dir, 'GitHub', name));
    const player = name === names[0];
    const expected = player ? playerFiles : [...common, ...sdk.keys()];
    const prefix = name.slice(0, -4) + '/';
    warnings.push(...auditPublicArchiveBytes(bytes, { label: name, expectedExactFiles: expected.map(p => prefix + p) }).violations,
      ...scanBinaryBufferForPrivacy(bytes, name, false));
    const entries = readAndValidateZipBuffer(bytes).filter(e => !e.isDirectory);
    if (entries.length !== expected.length) throw new Error('Unexpected payload in ' + name);
    const contents = new Map(entries.map(e => [e.name, e.data]));
    for (const p of expected) {
      const data = contents.get(prefix + p);
      if (!data) throw new Error('Missing ' + p);
      if (!player && p === manifestPath) {
        if (!data.equals(Buffer.from(frameworkManifest(record, false)))) throw new Error('Wrong embedded Framework manifest.');
        continue;
      }
      const original = fs.readFileSync(sdk.get(p) || path.join(steam, p));
      if (p === 'version.txt') {
        const label = 'UniversalSqueaker ' + version + '\nbuild=steam\ncommit=' + commit + '\n';
        if (!original.toString().startsWith(label) || data.toString() !== original.toString().replace('build=steam', 'build=github'))
          throw new Error('Wrong release label or build revision.');
      } else if (!original.equals(data)) throw new Error('Payload mismatch: ' + p);
    }
  }
  return { warnings, images };
}

function hashes(dir) {
  return Object.fromEntries([...files(dir)].filter(f => f !== path.join(dir, 'Delivery.json'))
    .map(f => [path.relative(dir, f).replaceAll('\\', '/'), sha256File(f)]).sort(([a], [b]) => a.localeCompare(b, 'en')));
}

function verifyPublished(tag, dir) {
  const source = path.join(dir, 'GitHub');
  const expected = [...names, ...(fs.existsSync(path.join(source, checksumFile)) ? [checksumFile] : [])];
  node('verify-release', '--tag', tag, '--delivery-dir', source);
  const downloaded = fs.mkdtempSync(path.join(path.dirname(dir), 'download-'));
  gh('release', 'download', tag, '--dir', downloaded);
  for (const name of expected) {
    if (sha256File(path.join(source, name)) !== sha256File(path.join(downloaded, name))) throw new Error('Download differs: ' + name);
  }
  console.log('[PASS] All ' + expected.length + ' public release asset(s) match the local release.');
}

function cleanHead() {
  if (git(repoRoot, ['status', '--porcelain'])) throw new Error('Commit changes before preparing or publishing.');
  return rev('HEAD');
}

function prepare(f, version, replay) {
  const tag = 'v' + version;
  const head = replay ? rev(tag + '^{commit}') : cleanHead();
  const root = underDist('dist/' + (replay ? 'replay-' : 'release-') + version + '-' + randomUUID().slice(0, 8));
  const dir = path.join(root, 'Delivery');
  const notes = replay ? JSON.parse(gh('release', 'view', tag, '--json', 'body')).body : read(f.notes);
  if (!notes.split('\n')[0].split(/\s+/).includes(version))
    throw new Error('Use the exact version in the release title.');
  fs.mkdirSync(path.join(dir, 'GitHub'), { recursive: true });
  console.log('[local] ' + root);
  auditNotes(root, notes);
  save(path.join(dir, 'Release.md'), notes);
  writeWorkshop(path.join(dir, 'Workshop'), notes, version);
  const build = replay ? assertPlainPath(path.resolve(f['delivery-dir'])) : path.join(root, 'build');
  if (!replay) {
    node('privacy-audit', '--full-history');
    node('verify-local', '--pack-dev', '--steam', '--zip', '--rimworld17-dir', path.resolve(f['rimworld17-dir']),
      '--output-root', build, '--log-directory', path.join(root, 'logs'), '--task-temp-dir', path.join(root, 'fixtures'));
    if (cleanHead() !== head) throw new Error('Source changed during preparation.');
  }
  const staged = assertPlainPath(path.join(build, 'steam/UniversalSqueaker'));
  if ([...files(staged)].some(file => path.basename(file).toLowerCase() === 'publishedfileid.txt'))
    throw new Error('Use clean Steam staging, not an upload copy.');
  const commit = /^commit=([a-f0-9]{7,40})$/m.exec(read(path.join(staged, 'version.txt')))?.[1];
  if (!commit || (!replay && rev(commit) !== head)) throw new Error('Expected a clean release build.');
  git(repoRoot, ['merge-base', '--is-ancestor', rev(commit), head]);
  for (const name of names) fs.copyFileSync(path.join(build, name), path.join(dir, 'GitHub', name), fs.constants.COPYFILE_EXCL);
  fs.cpSync(staged, path.join(dir, 'Steam/UniversalSqueaker'), { recursive: true });
  const { warnings, images } = checkPackages(dir, version, commit);
  for (const message of warnings) console.warn('[review] ' + message);
  const componentChecksums = {
    [bootstrapPath]: images.bootstrap.hash,
    [imagePath]: images.framework.hash,
    [entryPath]: images.entry.hash,
  };
  const checksumPath = path.join(dir, replay ? checksumFile : path.join('GitHub', checksumFile));
  save(checksumPath, [
    ...Object.entries(componentChecksums).map(([file, digest]) => digest + '  ' + file),
    ...names.map(name => sha256File(path.join(dir, 'GitHub', name)) + '  ' + name),
    '',
  ].join('\n'));
  if (replay) verifyPublished(tag, dir);
  const receipt = { tag, head, build: rev(commit), replay, warnings, componentChecksums, files: hashes(dir) };
  save(path.join(dir, 'Delivery.json'), JSON.stringify(receipt, null, 2) + '\n');
  console.log((replay ? '[READ ONLY]' : warnings.length ? '[REVIEW]' : '[PREPARED]') + ' ' + dir);
}

// Only this subcommand may write remotely. Retry by inspecting GitHub, never
// by overwriting a tag, an existing attachment or a mismatched draft.
function publish(dir, version) {
  const ticket = JSON.parse(read(path.join(dir, 'Delivery.json')));
  const tag = 'v' + version;
  const head = cleanHead();
  const branch = version.split('.').slice(0, 2).join('.') + '.x';
  const gitHere = (...argv) => git(repoRoot, argv);
  const notes = path.join(dir, 'Release.md');
  const payload = path.join(dir, 'GitHub');
  if (ticket.replay !== false || ticket.tag !== tag || ticket.head !== head || ticket.build !== head ||
      gitHere('branch', '--show-current') !== branch) throw new Error('Expected a prepared delivery on its original version branch.');
  const check = () => {
    if (JSON.stringify(ticket.files) !== JSON.stringify(hashes(dir))) throw new Error('Delivery changed since preparation.');
  };
  check();
  if (ticket.warnings.length || checkPackages(dir, version, gitHere('rev-parse', '--short', 'HEAD')).warnings.length)
    throw new Error('Unresolved package audit findings. Review this batch before manual release.');
  node('privacy-audit', '--full-history', '--pre-push');
  const target = JSON.parse(run('gh', ['repo', 'view', repo, '--json', 'url,sshUrl'], true));
  const remote = gitHere('remote', 'get-url', '--push', '--all', 'origin');
  if (remote !== gitHere('remote', 'get-url', '--all', 'origin') ||
      ![target.url, target.url + '.git', target.sshUrl].includes(remote)) throw new Error('Unexpected push destination.');
  const refs = gitHere('ls-remote', 'origin', 'refs/tags/' + tag);
  if (refs) {
    if (refs.split(/\s/)[0] !== head) throw new Error('Tag already belongs to a different revision.');
    return verifyPublished(tag, dir);
  }
  const release = () => JSON.parse(gh('release', 'list', '--limit', '100', '--json', 'tagName,isDraft'))
    .find(r => r.tagName === tag);
  const draft = release();
  if (draft && !draft.isDraft) throw new Error('Release already exists. Use replay.');
  const mainMatches = () => {
    gitHere('fetch', '--no-tags', 'origin', 'main');
    return rev('FETCH_HEAD^{tree}') === rev(head + '^{tree}');
  };
  if (!mainMatches()) {
    if (draft) throw new Error('Existing draft no longer matches main.');
    const prs = JSON.parse(gh('pr', 'list', '--head', branch, '--base', 'main', '--json', 'number,headRefOid'));
    if (prs.length && prs[0].headRefOid !== head) throw new Error('Review the existing PR before updating it.');
    gitHere('push', 'origin', head + ':refs/heads/' + branch);
    const pr = prs.length ? String(prs[0].number) : gh('pr', 'create', '--head', branch, '--base', 'main',
      '--title', 'Release Universal Squeaker ' + version, '--body-file', notes);
    console.log('[PR] ' + pr);
    run('gh', ['pr', 'checks', pr, '-R', repo, '--required', '--watch', '--fail-fast']);
    gh('pr', 'merge', pr, '--match-head-commit', head, '--squash');
    if (!mainMatches()) throw new Error('Merged tree differs from the reviewed version branch.');
  }
  check();
  const releaseAssets = [...names, checksumFile];
  if (!draft) gh('release', 'create', tag, '--draft', '--target', head, '--title', 'Universal Squeaker ' + version +
    ' · RimWorld 1.7', '--notes-file', notes, ...releaseAssets.map(name => path.join(payload, name)));
  const data = JSON.parse(gh('release', 'view', tag, '--json', 'isDraft,isPrerelease,targetCommitish,body,assets'));
  if (!data.isDraft || data.isPrerelease || data.targetCommitish !== head || normalize(data.body) !== normalize(read(notes)) ||
      data.assets.length !== releaseAssets.length || !releaseAssets.every(name => data.assets.some(a => a.name === name &&
        a.state === 'uploaded' && a.digest === 'sha256:' + ticket.files['GitHub/' + name])))
    throw new Error('Draft differs from the reviewed delivery. No attachments were replaced.');
  gh('release', 'edit', tag, '--draft=false', '--latest');
  verifyPublished(tag, dir);
}

cli(import.meta.url, ([action, ...argv]) => {
  if (hosted) throw new Error('Use a local checkout for release operations.');
  const options = { prepare: ['notes', 'rimworld17-dir'], replay: ['delivery-dir'], publish: ['from'] };
  if (!Object.hasOwn(options, action)) throw new Error('Choose prepare, replay or publish.');
  const f = args(argv, ['version', ...options[action]]);
  if (!/^\d+\.\d+\.\d+$/.test(f.version) || options[action].some(k => !f[k]))
    throw new Error('Expected --version X.Y.Z and --' + options[action].join(' --'));
  if (action === 'replay' && packageVersions(repoRoot).version !== f.version)
    throw new Error('Use the matching source checkout and verifier for historical deliveries.');
  if (action === 'publish') return publish(underDist(f.from), f.version);
  prepare(f, f.version, action === 'replay');
});
