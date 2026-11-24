import fs from 'node:fs';
import path from 'node:path';
import { ExclusiveDraft } from './engine/dist-stage.mjs';
import { sha256File, toPosixRel } from './engine/runtime.mjs';
import { buildIdentity, resolveCarrier } from './resolve-carrier.mjs';
import { packageStage, payloadPath } from './stage-package.mjs';
import { args, cli, files, repoRoot, usRecoveryRoot } from './us-script-support.mjs';

const treeIdentity = (root) => [...files(root)].map((file) => toPosixRel(root, file) + ':' + sha256File(file)).sort().join('\n');

export function verifySelection(root, selected) {
  const carrier = resolveCarrier(root, selected).carrierPath;
  const draft = new ExclusiveDraft(root, 'verify-artifact', { repoStyle: 'us', allowDraftPrune: false, recoveryRoot: usRecoveryRoot(root) });
  const stage = path.join(draft.dir, 'UniversalSqueaker');
  try {
    const carrierBefore = sha256File(carrier) + ':' + fs.statSync(carrier, { bigint: true }).mtimeNs;
    const f = { 'stage-dir': stage, 'build-flavor': 'dev', 'version-label': buildIdentity(root, { configuration: 'Dev' }).version,
      'commit-label': 'verification-fixture', 'ferritelib-artifact-path': carrier };
    packageStage(root, f);
    if (sha256File(payloadPath(root, 'Dev', '1.6')) !== sha256File(path.join(stage, '1.6/Assemblies/UniversalSqueaker.dll'))) {
      throw new Error('Staged DLL differs from the selected Dev build.');
    }
    const before = treeIdentity(stage);
    const mismatch = path.join(draft.dir, 'FerriteLib.UiKit.dll');
    fs.copyFileSync(carrier, mismatch, fs.constants.COPYFILE_EXCL);
    fs.appendFileSync(mismatch, Buffer.from([0]));
    let refused = false;
    try { packageStage(root, { ...f, 'ferritelib-artifact-path': mismatch }); }
    catch (error) {
      if (!error.message.startsWith('Selected carrier does not match the compiler reference:')) throw error;
      refused = true;
    }
    if (!refused || treeIdentity(stage) !== before) throw new Error('Different carrier was accepted or the rejected stage changed the previous package.');
    if (carrierBefore !== sha256File(carrier) + ':' + fs.statSync(carrier, { bigint: true }).mtimeNs) {
      throw new Error('US modified its selected carrier.');
    }
    console.log('[artifact-selection] matching carrier accepted; different hash refused; previous stage and carrier unchanged.');
  } finally {
    draft.dispose('Retain artifact-selection fixture');
  }
}

cli(import.meta.url, (argv) => {
  const f = args(argv, ['project-root', 'ferritelib-artifact-path']);
  verifySelection(path.resolve(repoRoot, f['project-root'] || '.'), f['ferritelib-artifact-path']);
});
