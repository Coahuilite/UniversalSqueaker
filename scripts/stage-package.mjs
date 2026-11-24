import fs from 'node:fs';
import path from 'node:path';
import { stageModPackage } from './engine/mod-pack.mjs';
import { assertDistChildPath, ExclusiveDraft } from './engine/dist-stage.mjs';
import { extractUniqueMetadataValue } from './engine/identity-bridge.mjs';
import { normalizeComparePath, runGitSync, sha256File, toPosixRel } from './engine/runtime.mjs';
import { resolveCarrier } from './resolve-carrier.mjs';
import { args, assertPlainPath, cli, config, fileExists, files, hosted, repoRoot, select, usRecoveryRoot, value, xml } from './us-script-support.mjs';

const defaultStamp = { dev: 'Dev', release: 'Release' };
export function archiveBase(flavor, version, commit) {
  return 'UniversalSqueaker-' + flavor + '-v' + version + '-' + commit;
}

export function payloadPath(root, configuration, rw) {
  return path.join(root, 'dist/build', configuration, rw === '1.7' ? 'RimWorld17' : '', 'UniversalSqueaker.dll');
}

export function packageStage(root, f) {
  const flavor = f['build-flavor'] || 'dev';
  const configuration = Object.hasOwn(defaultStamp, flavor) ? defaultStamp[flavor] : null;
  const version = f['version-label'];
  const commit = f['commit-label'] || 'unknown';
  if (!configuration || !f['stage-dir'] || !/^\d+\.\d+\.\d+$/.test(version) || !/^[A-Za-z0-9._-]+$/.test(commit)) {
    throw new Error('Staging requires --stage-dir, a numeric --version-label and a dev/release flavor.');
  }
  const deliveryDir = assertDistChildPath(root, path.resolve(root, f['stage-dir']));
  if ((!f['ferritelib17-artifact-path']) && (f['rimworld17-only'] || f['rimworld17-payload-dll-path'])) {
    throw new Error('RW1.7 requires the matching --ferritelib17-artifact-path.');
  }
  const versions = f['rimworld17-only'] ? ['1.7'] : f['ferritelib17-artifact-path'] ? ['1.6', '1.7'] : ['1.6'];
  const archive = f['archive-name'] || archiveBase(flavor, version, commit);
  if (!/^[A-Za-z0-9][A-Za-z0-9._-]*$/.test(archive)) throw new Error('Archive name must be a filename stem.');
  const zipTarget = path.join(path.dirname(deliveryDir), archive + '.zip');
  if (f['create-zip'] && normalizeComparePath(zipTarget) === normalizeComparePath(deliveryDir)) throw new Error('Archive overlaps delivery directory.');
  if (f['create-zip']) assertDistChildPath(root, zipTarget);
  assertPlainPath(deliveryDir);
  if (f['create-zip']) assertPlainPath(zipTarget);
  const projection = path.join(root, 'dist/ci-artifacts');
  const recovery = usRecoveryRoot(root, [deliveryDir, ...(f['create-zip'] ? [zipTarget] : [])]);

  const about = xml(path.join(root, 'About/About.xml'));
  if (about.name !== 'ModMetaData' || value(about, 'modVersion') !== version) {
    throw new Error('Package label must match About.xml modVersion.');
  }
  const folders = xml(path.join(root, 'LoadFolders.xml'));
  if (folders.name !== 'loadFolders') throw new Error('LoadFolders.xml must have a loadFolders root.');
  for (const rw of versions) {
    if (select(folders, 'v' + rw).length !== 1 ||
        select(folders, 'v' + rw, 'li').map((node) => node.text.trim()).join(',') !== '/,' + rw) {
      throw new Error('LoadFolders must select only root and the real RW' + rw + ' payload.');
    }
  }
  if (fs.existsSync(path.join(root, 'Extras'))) throw new Error('US must not ship Extras.');
  for (const rw of new Set(['1.6', ...versions])) {
    if (fs.existsSync(path.join(root, rw, 'Sounds'))) throw new Error('US must not ship built-in audio.');
    if (fileExists(path.join(root, rw, 'Assemblies/FerriteLib.UiKit.dll'))) throw new Error('US must not ship the FerriteLib payload.');
  }

  // Measure and package the same owned payload bytes, even if a build slot is reused.
  const inputs = new ExclusiveDraft(root, 'us-package-inputs', {
    repoStyle: 'us', allowDraftPrune: false, recoveryRoot: recovery,
  });
  try {
    const payloadFiles = [];
    const versionPairs = [];
    for (const rw of versions) {
      const is17 = rw === '1.7';
      const original = path.resolve(root, f[is17 ? 'rimworld17-payload-dll-path' : 'payload-dll-path'] || payloadPath(root, configuration, rw));
      if (!fileExists(original)) throw new Error('Missing packaging input: ' + original);
      const sourcePath = path.join(inputs.dir, 'UniversalSqueaker-' + rw + '.dll');
      const originalHash = sha256File(original);
      fs.copyFileSync(assertPlainPath(original), sourcePath, fs.constants.COPYFILE_EXCL);
      if (sha256File(sourcePath) !== originalHash || sha256File(original) !== originalHash) throw new Error('US payload changed during input snapshot.');
      const pair = resolveCarrier(root, f[is17 ? 'ferritelib17-artifact-path' : 'ferritelib-artifact-path'], sourcePath);
      const { carrier, carrierPath, payloadIdentity: payload } = pair;
      const tfm = is17 ? '.NETCoreApp,Version=v10.0' : '.NETFramework,Version=v4.7.2';
      if (payload.configuration !== configuration || pair.version !== version) throw new Error('Package label or channel differs from the built US payload.');
      if (payload.framework !== tfm || carrier.framework !== tfm) throw new Error('RW' + rw + ' requires two target-matched ' + tfm + ' assemblies.');
      const hash = sha256File(carrierPath).toUpperCase();
      const receipt = extractUniqueMetadataValue(payload.assemblyMetadata, 'FerriteLib.SHA256');
      if (receipt?.toUpperCase() !== hash) throw new Error('Selected carrier does not match the compiler reference: rebuild against the selected artifact.');
      if (f['require-release-identity'] &&
          (carrier.configuration !== 'Release' || !payload.productVersion || /-dev/i.test(payload.productVersion) ||
          payload.productVersion.split(/[-+]/)[0] !== version)) {
        throw new Error('Release requires the matching published version axis and a Release carrier.');
      }
      versionPairs.push({ rw, hash, carrierPath, stamp: carrier.configuration + ' ' + carrier.productVersion });
      payloadFiles.push({ sourcePath, relativePath: rw + '/Assemblies/UniversalSqueaker.dll' });
    }
    const content = path.join(root, '1.6');
    let trackedContentSet = null;
    if (fs.existsSync(path.join(root, '.git'))) {
      const lsRes = runGitSync(root, ['ls-files', '-z', '--', '1.6']);
      if (lsRes.exitCode !== 0) throw new Error('Cannot enumerate tracked 1.6/ content: ' + lsRes.stderr);
      trackedContentSet = new Set(String(lsRes.stdout).split('\0').filter(Boolean));
    }
    const extraContentCopies = [];
    for (const sourcePath of files(content, ['Assemblies'])) {
      const rel = toPosixRel(content, sourcePath);
      if (/\.(pdb|gitkeep)$/i.test(rel)) continue;
      if (trackedContentSet && !trackedContentSet.has('1.6/' + rel)) throw new Error('Refusing untracked or ignored content under 1.6/: 1.6/' + rel);
      if (/(^|\/)(Sounds|Extras)(\/|$)|\.dll$/i.test(rel)) throw new Error('Forbidden US package content: ' + rel);
      for (const rw of versions) extraContentCopies.push({ sourcePath, relativePath: rw + '/' + rel });
    }
    for (const pair of versionPairs) {
      if (sha256File(pair.carrierPath).toUpperCase() !== pair.hash) throw new Error('Selected carrier changed while staging.');
    }
    const sourceUrl = process.env.GITHUB_REPOSITORY
      ? (process.env.GITHUB_SERVER_URL || 'https://github.com') + '/' + process.env.GITHUB_REPOSITORY
      : 'https://github.com/' + config.repository;
    const versionTxtLines = ['UniversalSqueaker ' + version, 'build=' + flavor, 'commit=' + commit,
      'carrier=' + versionPairs[0].stamp, 'carrier-sha256=' + versionPairs[0].hash, 'source ' + sourceUrl];
    for (const pair of versionPairs) versionTxtLines.push('rw' + pair.rw + '-carrier=' + pair.stamp, 'rw' + pair.rw + '-carrier-sha256=' + pair.hash);

    const allCopies = [...payloadFiles, ...extraContentCopies];
    const expectedExactFiles = ['About/About.xml', 'LoadFolders.xml', 'LICENSE', 'version.txt', ...allCopies.map((x) => x.relativePath)];
    if (new Set(expectedExactFiles.map((x) => x.toLowerCase())).size !== expectedExactFiles.length) {
      throw new Error('Package paths must be case-insensitively unique.');
    }

    // US keeps its drafts for recovery. The shared engine handles directory+archive as one slot.
    process.env.SCRIPT_ENGINE_ALLOW_DRAFT_PRUNE = '0';
    return stageModPackage({
      repoRoot: root, repoStyle: 'us', slotName: toPosixRel(root, deliveryDir), deliveryDir,
      topLevelFolder: path.basename(deliveryDir), versions, payloadFiles, extraContentCopies, versionTxtLines,
      forbiddenTopDirs: ['Extras', ...versions.map((rw) => rw + '/Sounds')],
      forbiddenFileNames: ['codemap.md', 'PublishedFileId.txt', 'FerriteLib.UiKit.dll'], expectedExactFiles,
      createZip: Boolean(f['create-zip']), zipTargetPath: zipTarget, includeRootEntryInZip: true,
      excludeRecoveryInside: [projection], auditReleaseBytes: flavor === 'release',
    });
  } finally {
    inputs.dispose('Retain measured US packaging inputs');
  }
}

cli(import.meta.url, (argv) => {
  const f = args(argv, ['project-root', 'stage-dir', 'version-label', 'build-flavor', 'commit-label',
    'ferritelib-artifact-path', 'payload-dll-path', 'archive-name', 'ferritelib17-artifact-path',
    'rimworld17-payload-dll-path'], ['require-release-identity', 'create-zip', 'rimworld17-only']);
  const result = packageStage(path.resolve(repoRoot, f['project-root'] || '.'), f);
  console.log('[stage-package] staged ' + result.stagedFiles.length + ' files' + (hosted ? '' : ' -> ' + result.deliveryDir));
  if (result.zip) console.log('[stage-package] sha256=' + result.zip.sha256 + ' bytes=' + result.zip.bytes);
});
