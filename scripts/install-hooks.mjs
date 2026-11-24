import { installGitHooks } from './engine/hooks.mjs';
import { args, cli, git, repoRoot } from './us-script-support.mjs';

cli(import.meta.url, (argv) => {
  args(argv);
  if (!git(repoRoot, ['ls-files', '-s', '--', 'scripts/githooks/pre-push']).startsWith('100755 ')) {
    throw new Error('The index must carry an executable pre-push hook (100755).');
  }
  const { actions } = installGitHooks({ repoRoot, writeHooksPath: false, writeRuntimeKey: true });
  for (const action of actions) console.log(action);
});
