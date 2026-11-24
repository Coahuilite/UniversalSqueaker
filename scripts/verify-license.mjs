import fs from 'node:fs';
import path from 'node:path';
import { verifyLicense } from './engine/license-core.mjs';
import { args, cli, config, repoRoot } from './us-script-support.mjs';

export function checkLicense(root, sourceRoot) {
  return verifyLicense({
    repoRoot: root, expectedSha256: config.licenseSha256,
    compareAgainstFile: sourceRoot ? path.join(sourceRoot, 'LICENSE') : null,
  });
}

cli(import.meta.url, (argv) => {
  const f = args(argv, ['ferritelib-source-root']);
  const root = f['ferritelib-source-root'];
  const candidate = path.join(repoRoot, 'ci-ferritelib');
  const peer = root ? path.resolve(repoRoot, root) : (fs.existsSync(path.join(candidate, '.git')) ? candidate : undefined);
  const { sha256, bytes } = checkLicense(repoRoot, peer);
  console.log('[license] MPL-2.0; ' + bytes + ' bytes; sha256=' + sha256 + (peer ? '; paired copy matches' : ''));
});
