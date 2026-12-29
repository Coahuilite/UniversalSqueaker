import fs from 'node:fs';
import path from 'node:path';
import { parseReleaseTag, verifyGitHubRelease } from './engine/release-guard.mjs';
import { args, cli, config, repoRoot } from './us-script-support.mjs';

cli(import.meta.url, (argv) => {
  const f = args(argv, ['tag', 'repo', 'delivery-dir', 'asset-path', 'zip-local', 'asset-prefix']);
  const { tag } = parseReleaseTag(f.tag);
  const repo = f.repo || config.repository;
  const prefix = f['asset-prefix'] || config.release.assetPrefix;
  if (!/^[\w.-]+\/[\w.-]+$/.test(repo) || !/^[\w.-]+$/.test(prefix)) throw new Error('Invalid release coordinates.');
  if (f['asset-path'] && f['zip-local']) throw new Error('Select the exact local ZIP only once.');
  if (f['delivery-dir'] && (f['asset-path'] || f['zip-local'] || f['asset-prefix'])) {
    throw new Error('Select either a paired delivery directory or a single tagged asset.');
  }
  const asset = prefix + '-' + tag + '.zip';
  const expectedAssets = f['delivery-dir']
    ? (() => {
      const dir = path.resolve(repoRoot, f['delivery-dir']);
      const list = ['UniversalSqueaker.zip', 'UniversalSqueaker.Framework.zip'];
      if (fs.existsSync(path.join(dir, 'SHA256SUMS.txt'))) list.push('SHA256SUMS.txt');
      return list.map(name => ({ name, localPath: path.join(dir, name) }));
    })()
    : [{ name: asset, localPath: path.resolve(repoRoot, f['asset-path'] || f['zip-local'] || 'dist/github/' + asset) }];
  const result = verifyGitHubRelease({ tag, repo, expectedAssets });
  for (const line of result.passes) console.log('[PASS] ' + line);
  for (const line of result.failures) console.error('[FAIL] ' + line);
  if (!result.ok) process.exitCode = 1;
});
