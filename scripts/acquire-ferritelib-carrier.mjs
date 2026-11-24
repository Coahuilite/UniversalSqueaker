import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { readAndValidateZipBuffer } from './engine/archive.mjs';
import { assertDistChildPath, ExclusiveDraft } from './engine/dist-stage.mjs';
import { readFileIdentity } from './engine/identity-bridge.mjs';
import { parseFerriteLibVersionTxt } from './engine/mod-pack.mjs';
import { parseReleaseTag } from './engine/release-guard.mjs';
import { sha256Buffer } from './engine/runtime.mjs';
import { appendOutput, args, assertPlainPath, cli, containsPath, git, repoRoot, statOrMissing, usRecoveryRoot, value, xml } from './us-script-support.mjs';

const digestShape = /^sha256:[0-9a-f]{64}$/;
const framework16 = '.NETFramework,Version=v4.7.2';
const dllRelative = '1.6/Assemblies/FerriteLib.UiKit.dll';
const leaves = ['About/About.xml', 'LoadFolders.xml', 'LICENSE', 'version.txt', dllRelative];

const maxCarrierBytes = 64 * 1024 * 1024;
function readZipFile(file) {
  const stat = fs.statSync(file);
  if (!stat.isFile() || stat.size > maxCarrierBytes) throw new Error('The FerriteLib ZIP exceeds the carrier size limit or is not a regular file.');
  const bytes = fs.readFileSync(file);
  if (bytes.length > maxCarrierBytes) throw new Error('The FerriteLib ZIP exceeds the carrier size limit.');
  return bytes;
}

async function downloadZip(result) {
  const chunks = [];
  let total = 0;
  if (!result.body) throw new Error('Carrier download has no response body.');
  for await (const chunk of result.body) {
    total += chunk.length;
    if (total > maxCarrierBytes) throw new Error('The FerriteLib ZIP exceeds the carrier size limit.');
    chunks.push(chunk);
  }
  return Buffer.concat(chunks, total);
}

function siblingDestination(sibling, checkout) {
  assertPlainPath(sibling);
  if (containsPath(sibling, checkout) || containsPath(checkout, sibling) || containsPath(sibling, repoRoot)) {
    throw new Error('SiblingRoot overlaps a checkout.');
  }
  if (containsPath(repoRoot, sibling)) assertDistChildPath(repoRoot, sibling);
  for (let p = sibling; ; p = path.dirname(p)) {
    if (p !== repoRoot && statOrMissing(path.join(p, '.git'))) throw new Error('SiblingRoot belongs to a Git checkout.');
    if (p === path.dirname(p)) break;
  }
  return assertPlainPath(path.join(sibling, dllRelative));
}

function writeOrReuse(target, bytes) {
  assertPlainPath(target);
  fs.mkdirSync(path.dirname(target), { recursive: true });
  assertPlainPath(target);
  try { fs.writeFileSync(target, bytes, { flag: 'wx' }); } catch (error) {
    if (error.code !== 'EEXIST') throw error;
  }
  const stat = fs.lstatSync(assertPlainPath(target));
  if (!stat.isFile() || stat.size !== bytes.length || !fs.readFileSync(target).equals(bytes)) {
    throw new Error('Owned output contains different bytes; refusing overwrite: ' + target);
  }
}

async function response(url, headers, redirect = 'follow') {
  const result = await fetch(url, { headers, redirect, signal: AbortSignal.timeout(120_000) });
  if (!result.ok) throw new Error('FerriteLib release request failed (HTTP ' + result.status + ').');
  return result;
}

cli(import.meta.url, async (argv) => {
  const f = args(argv, ['expected-digest', 'asset-zip-path', 'repo', 'tag', 'source-checkout',
    'sibling-root', 'download-cache-directory', 'work-dir']);
  const repo = f.repo || 'Coahuilite/FerriteLib';
  if (!/^[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+$/.test(repo)) throw new Error('Invalid FerriteLib repository coordinates.');
  const releaseTag = parseReleaseTag(f.tag);
  const { tag, base } = releaseTag;
  if (tag !== f.tag) throw new Error('Use an exact release tag.');
  const assetName = 'FerriteLib-' + tag + '.zip';
  const expectedDigest = f['expected-digest'];
  if (expectedDigest && !digestShape.test(expectedDigest)) throw new Error('--expected-digest must be sha256:<64 lowercase hex>.');

  const local = (p) => {
    if (/^(?:\\\\|\/\/)|^[A-Za-z]:(?![\\/])/.test(p)) throw new Error('Use a canonical local filesystem path.');
    return assertPlainPath(path.resolve(repoRoot, p));
  };
  const checkout = local(f['source-checkout'] || 'ci-ferritelib');
  if (!statOrMissing(path.join(checkout, '.git'))) throw new Error('A pinned carrier source checkout is required.');
  const head = git(checkout, ['rev-parse', 'HEAD^{commit}']);
  const sibling = local(f['sibling-root'] || '../ferritelib');
  siblingDestination(sibling, checkout);
  const cache = f['download-cache-directory'] && local(path.join(f['download-cache-directory'], assetName));

  if (cache && containsPath(checkout, cache)) throw new Error('The cache must stay outside the pinned checkout.');
  let draft;
  let work;
  if (f['work-dir']) {
    const parent = local(f['work-dir']);
    if (containsPath(checkout, parent)) throw new Error('WorkDir must stay outside the pinned checkout.');
    fs.mkdirSync(parent, { recursive: true });
    work = path.join(parent, 'us-carrier-' + crypto.randomUUID());
    fs.mkdirSync(work);
  } else {
    draft = new ExclusiveDraft(repoRoot, 'acquire', { repoStyle: 'us', allowDraftPrune: false, recoveryRoot: usRecoveryRoot(repoRoot, [checkout, sibling]) });
    work = draft.dir;
  }
  try {
    let bytes;
    let apiDigest;
    if (f['asset-zip-path']) {
      bytes = readZipFile(local(f['asset-zip-path']));
    } else {
      const headers = { Accept: 'application/vnd.github+json', 'User-Agent': 'us-acquire-ferritelib-carrier' };
      if (process.env.GH_TOKEN) headers.Authorization = 'Bearer ' + process.env.GH_TOKEN;
      const release = await (await response('https://api.github.com/repos/' + repo + '/releases/tags/' + tag, headers, 'error')).json();
      if (release.draft !== false || release.prerelease !== releaseTag.isPrerelease) throw new Error('Published carrier release flags do not match the tag.');
      const assets = release.assets.filter((a) => a.name === assetName);
      const expectedUrl = 'https://github.com/' + repo + '/releases/download/' + tag + '/' + assetName;
      if (assets.length !== 1 || assets[0].browser_download_url !== expectedUrl) throw new Error('Expected one asset on the exact FerriteLib release route.');
      apiDigest = assets[0].digest;
      if (apiDigest && !digestShape.test(apiDigest)) throw new Error('Invalid published asset digest.');
      bytes = cache && statOrMissing(cache) ? readZipFile(assertPlainPath(cache)) :
        await downloadZip(await response(expectedUrl, { 'User-Agent': headers['User-Agent'] }));
    }
    const zipHash = sha256Buffer(bytes);
    for (const digest of [apiDigest, expectedDigest]) {
      if (digest && digest !== 'sha256:' + zipHash) throw new Error('FerriteLib asset digest mismatch.');
    }
    const digestSource = [apiDigest && 'api', expectedDigest && 'expected'].filter(Boolean).join('+') || 'local hash only';

    const entries = readAndValidateZipBuffer(bytes, { maxEntries: 24, maxTotalBytes: maxCarrierBytes });
    const allowedFiles = new Set(leaves.map((leaf) => 'FerriteLib/' + leaf));
    const allowedDirectories = new Set(['FerriteLib/', 'FerriteLib/About/', 'FerriteLib/1.6/', 'FerriteLib/1.6/Assemblies/']);
    for (const entry of entries) {
      if (!(entry.isDirectory ? allowedDirectories : allowedFiles).has(entry.name)) throw new Error('Unexpected FerriteLib ZIP entry.');
      if (!entry.isDirectory) allowedFiles.delete(entry.name);
    }
    if (allowedFiles.size) throw new Error('FerriteLib release ZIP is missing required entries.');
    const extract = path.join(work, 'extract');
    for (const entry of entries.filter((item) => !item.isDirectory)) {
      const output = path.join(extract, entry.name);
      fs.mkdirSync(path.dirname(output), { recursive: true });
      fs.writeFileSync(output, entry.data, { flag: 'wx' });
    }
    const payloadRoot = path.join(extract, 'FerriteLib');
    const meta = parseFerriteLibVersionTxt(fs.readFileSync(path.join(payloadRoot, 'version.txt'), 'utf8'), tag);
    if (meta.source !== 'https://github.com/' + repo) throw new Error('Carrier version.txt names a different source.');
    const about = xml(path.join(payloadRoot, 'About/About.xml'));
    if (about.name !== 'ModMetaData' || value(about, 'packageId') !== 'coahuilite.ferritelib' || value(about, 'modVersion') !== base) {
      throw new Error('Carrier About.xml package or version differs.');
    }
    const dll = path.join(payloadRoot, dllRelative);
    const dllBytes = fs.readFileSync(dll);
    const dllHash = sha256Buffer(dllBytes);
    if (dllHash !== meta.payloadSha256) throw new Error('Carrier DLL digest does not match version.txt.');
    const actual = readFileIdentity(dll);
    const match = /^(\d+\.\d+\.\d+)\+([0-9a-f]{40})$/.exec(actual.informationalVersion || '');
    if (actual.configuration !== 'Release' || !match || match[1] !== base || match[2] !== head || !head.startsWith(meta.commit)) {
      throw new Error('Carrier DLL must be Release-configured and paired with the pinned source HEAD.');
    }
    if (meta.target16 && (actual.framework !== framework16 || meta.target16.framework !== actual.framework ||
        meta.target16.mvid !== actual.mvid?.toLowerCase() || meta.target16.identity !== actual.informationalVersion)) {
      throw new Error('RimWorld16 framework, MVID or identity conflicts with the DLL.');
    }
    writeOrReuse(siblingDestination(sibling, checkout), dllBytes);
    if (cache && !f['asset-zip-path']) writeOrReuse(cache, bytes);

    const receipt = { 'fl-tag': tag, 'fl-commit': head, 'fl-dll-sha256': dllHash, 'fl-asset-sha256': zipHash };
    for (const [key, val] of Object.entries(receipt)) appendOutput(key, val);
    if (process.env.GITHUB_STEP_SUMMARY) {
      fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, [
        '### FerriteLib carrier (dependency pinning)', '', '| Field | Value |', '|---|---|',
        '| Dependency | ' + repo + ' ' + tag + ' |', '| Asset | ' + assetName + ' |',
        '| ZIP SHA-256 | ' + zipHash + ' (' + digestSource + ') |', '| DLL SHA-256 | ' + dllHash + ' |',
        '| Source commit | ' + head + ' |', '| Release flags | ' + (f['asset-zip-path'] ? 'not observed (offline asset)' : 'verified via API') + ' |', '',
      ].join('\n') + '\n');
    }
    console.log('[carrier] ' + repo + ' ' + tag + ' ' + meta.format + ' commit=' + head + ' asset-sha256=' + zipHash + ' dll-sha256=' + dllHash + ' digest-source=' + digestSource);
  } finally {
    if (draft) draft.dispose('Retain carrier acquisition draft');
  }
});
