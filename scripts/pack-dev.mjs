import fs from 'node:fs';
import path from 'node:path';
import { assertDistChildPath, assertUsOutputRootSlotsFree, retainItemSameVolume } from './engine/dist-stage.mjs';
import { buildIdentity, resolveCarrier } from './resolve-carrier.mjs';
import { archiveBase, packageStage } from './stage-package.mjs';
import { args, assertPlainPath, cli, command, dotnet, fileExists, git, hosted, repoRoot, usRecoveryRoot } from './us-script-support.mjs';
import { findPwsh7 } from './engine/runtime.mjs';

export async function packDev(root, f) {
  if (!f['ferritelib-artifact-path']) {
    if (f['ferritelib17-artifact-path']) throw new Error('The legacy dual carrier route requires its explicit RW1.6 carrier.');
    const out = path.resolve(root, f['output-root'] || 'dist/degraded-release-candidate');
    const parameters = ['-NoProfile', '-File', path.join(root, 'scripts/pack-degraded.ps1'),
      '-ProjectRoot', root, '-OutputRoot', out];
    if (f['rimworld17-dir']) parameters.push('-RimWorld17Dir', f['rimworld17-dir']);
    if (f['harmony17-artifact-path']) parameters.push('-Harmony17ArtifactPath', f['harmony17-artifact-path']);
    if (f.zip) parameters.push('-Zip');
    await command(root, findPwsh7(), parameters, { log: hosted ? () => {} : console.log });
    const deliveryDir = path.join(out, 'UniversalSqueaker');
    const stagedFiles = fs.readdirSync(deliveryDir, { recursive: true, withFileTypes: true }).filter(entry => entry.isFile());
    return { deliveryDir, stagedFiles, zip: f.zip };
  }
  const carrier = resolveCarrier(root, f['ferritelib-artifact-path']).carrierPath;
  const carrier17 = f['ferritelib17-artifact-path'] && resolveCarrier(root, f['ferritelib17-artifact-path']).carrierPath;
  if (carrier17 && f['harmony17-artifact-path'] && !fileExists(path.resolve(root, f['harmony17-artifact-path']))) {
    throw new Error('The explicitly selected Harmony17 artifact is not a file.');
  }
  const out = path.resolve(root, f['output-root'] || 'dist/dev');
  const stage = path.join(out, 'UniversalSqueaker');
  const commit = git(root, ['rev-parse', '--short', 'HEAD']) +
    (git(root, ['status', '--porcelain', '--untracked-files=normal']) ? '-dirty' : '');
  const { version } = buildIdentity(root, { configuration: 'Dev' });
  const archive = archiveBase('dev', version, commit);
  const zipPath = f.zip ? path.join(out, archive + '.zip') : null;
  if (f['output-root']) {
    for (const leaf of [stage, path.join(out, 'build'), path.join(out, 'obj'), path.join(out, '.staging-UniversalSqueaker'),
      ...(carrier17 ? [path.join(out, 'obj17')] : []), ...(zipPath ? [zipPath] : [])]) assertPlainPath(assertDistChildPath(root, leaf));
    assertUsOutputRootSlotsFree(root, out, { rimWorld17: Boolean(carrier17), zipPath });
  }
  const project = path.join(root, 'Source/UniversalSqueaker/UniversalSqueaker.csproj');
  const compile = async (dll, is17) => {
    const properties = ['-p:FerriteLibArtifactPath=' + dll];
    if (is17) properties.push('-p:UsRimWorldTarget=RimWorld17', '-p:RimWorld17Dir=' + (f['rimworld17-dir'] || ''),
      '-p:Harmony17ArtifactPath=' + (f['harmony17-artifact-path'] || ''));
    if (f['output-root']) properties.push('-p:BaseIntermediateOutputPath=' + path.join(out, is17 ? 'obj17' : 'obj') + '/',
      '-p:OutputPath=' + path.join(out, 'build', is17 ? 'RimWorld17' : '') + '/');
    await command(root, dotnet, ['build', project, '-c', 'Dev', '--no-incremental', '--nologo', '-v', 'minimal', ...properties],
      { log: hosted ? () => {} : console.log });
  };
  await compile(carrier, false);
  if (carrier17) await compile(carrier17, true);
  const result = packageStage(root, {
    'stage-dir': stage, 'version-label': version, 'commit-label': commit, 'build-flavor': 'dev',
    'archive-name': archive, 'create-zip': f.zip, 'ferritelib-artifact-path': carrier, 'ferritelib17-artifact-path': carrier17,
    'payload-dll-path': f['output-root'] && path.join(out, 'build/UniversalSqueaker.dll'),
    'rimworld17-payload-dll-path': f['output-root'] && carrier17 && path.join(out, 'build/RimWorld17/UniversalSqueaker.dll'),
  });
  if (!f['output-root']) {
    const recoveryRoot = usRecoveryRoot(root, [stage]);
    for (const entry of fs.readdirSync(out, { withFileTypes: true })) {
      if (entry.isSymbolicLink() && /^UniversalSqueaker-dev-v.*\.txt$/i.test(entry.name)) throw new Error('Refusing linked legacy marker.');
      if (!entry.isFile() || !/^UniversalSqueaker-dev-v.*\.txt$/i.test(entry.name)) continue;
      retainItemSameVolume({ repoRoot: root, sourcePath: assertDistChildPath(root, path.join(out, entry.name)),
        manifestStyle: 'us', recoveryRoot, excludeInside: [stage, path.join(root, 'dist/ci-artifacts')],
        reason: 'Retain superseded dev identity marker' });
    }
  }
  return result;
}

cli(import.meta.url, async (argv) => {
  const f = args(argv, ['project-root', 'ferritelib-artifact-path', 'output-root', 'ferritelib17-artifact-path',
    'rimworld17-dir', 'harmony17-artifact-path'], ['zip']);
  const result = await packDev(path.resolve(repoRoot, f['project-root'] || '.'), f);
  console.log('[pack-dev] staged ' + result.stagedFiles.length + ' files' + (result.zip ? ' and ZIP' : '') +
    (hosted ? '' : ' -> ' + result.deliveryDir));
});
