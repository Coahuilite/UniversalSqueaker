import { verifyLicense } from './engine/license-core.mjs';
import { args, cli, config, repoRoot } from './us-script-support.mjs';

export function checkLicense(root) {
  return verifyLicense({ repoRoot: root, expectedSha256: config.licenseSha256 });
}

cli(import.meta.url, (argv) => {
  args(argv);
  const { sha256, bytes } = checkLicense(repoRoot);
  console.log('[license] MPL-2.0; ' + bytes + ' bytes; sha256=' + sha256);
});
