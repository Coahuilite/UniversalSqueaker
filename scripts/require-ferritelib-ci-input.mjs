import { parseReleaseTag } from './engine/release-guard.mjs';
import { buildIdentity, compareVersions } from './resolve-carrier.mjs';
import { args, cli, repoRoot } from './us-script-support.mjs';

cli(import.meta.url, (argv) => {
  const f = args(argv, ['repository', 'tag', 'commit']);
  const repository = f.repository || process.env.FL_CARRIER_REPOSITORY || '';
  const tag = f.tag || process.env.FL_CARRIER_TAG || '';
  const commit = f.commit || process.env.FL_CARRIER_COMMIT || '';
  if (!/^[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+$/.test(repository) || !/^[0-9a-f]{40}$/.test(commit) || !tag) {
    throw new Error('FerriteLib CI input pending: set FERRITELIB_CARRIER_REPOSITORY, FERRITELIB_CARRIER_TAG and FERRITELIB_CARRIER_COMMIT. No moving-ref fallback.');
  }
  const { base } = parseReleaseTag(tag);
  const { apiMinimum, apiExclusiveMaximum } = buildIdentity(repoRoot);
  if (compareVersions(base, apiMinimum) < 0 || compareVersions(base, apiExclusiveMaximum) >= 0) {
    throw new Error('The approved published carrier tag is outside the evaluated US range.');
  }
  console.log('FerriteLib CI selection: ' + repository + ' ' + tag + ' ' + commit);
});
