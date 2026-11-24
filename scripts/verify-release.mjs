import path from 'node:path';
import { parseReleaseTag, verifyGitHubRelease } from './engine/release-guard.mjs';
import { args, cli, config, repoRoot } from './us-script-support.mjs';

cli(import.meta.url, (argv) => {
  const f = args(argv, ['tag', 'repo', 'asset-path', 'zip-local', 'asset-prefix']);
  const { tag } = parseReleaseTag(f.tag);
  const repo = f.repo || config.repository;
  const prefix = f['asset-prefix'] || config.release.assetPrefix;
  if (!/^[\w.-]+\/[\w.-]+$/.test(repo) || !/^[\w.-]+$/.test(prefix)) throw new Error('Invalid release coordinates.');
  if (f['asset-path'] && f['zip-local']) throw new Error('Select the exact local ZIP only once.');
  const asset = prefix + '-' + tag + '.zip';
  const result = verifyGitHubRelease({
    tag, repo, expectedAssets: [{ name: asset, localPath: path.resolve(repoRoot, f['asset-path'] || f['zip-local'] || 'dist/github/' + asset) }],
  });
  for (const line of result.passes) console.log('[PASS] ' + line);
  for (const line of result.failures) console.error('[FAIL] ' + line);
  if (!result.ok) process.exitCode = 1;
});
