import fs from 'node:fs';
import path from 'node:path';
import { assertPlainPath, cli, command, repoRoot } from '../us-script-support.mjs';
import { assertDistChildPath } from './dist-stage.mjs';
import { resolveGitExe } from './runtime.mjs';

export const playbackBase = '68dbd5c309330e261d076a8851b9932b27606277';
export const replayGates = new Set([1, 2, 3, 4, 5, 12, 17, 18, 30]);

const inputs = [
  'Directory.Build.props', 'Source', 'Common/Languages', 'docs/examples',
  ...['Kernel', 'ConfigCopy', 'SettingsMigration', 'Log', 'UiLogic', 'AudioBinding']
    .map(name => 'tools/UniversalSqueaker' + name + 'Tests'),
];
const frozen = new Map([
  [1, ['tools/UniversalSqueakerKernelTests/fixtures/corpus/us-corpus-0.1.0.txt']],
  [17, ['tools/UniversalSqueakerKernelTests/fixtures/us-s2-golden.txt',
    'tools/UniversalSqueakerKernelTests/fixtures/us-s2-requests-golden.txt']],
  [30, ['tools/UniversalSqueakerAudioBindingTests/fixtures/WorkCoreExpected.tsv']],
]);

// A short, exclusive directory keeps the old project paths independent of the
// caller's checkout, build outputs and choice of log directory.
export async function stagePlaybackBase(root, log, paths = inputs) {
  const prefix = assertDistChildPath(root, path.join(root, 'dist', 'replay-'));
  fs.mkdirSync(path.dirname(prefix), { recursive: true });
  const dir = fs.mkdtempSync(prefix);
  const archive = path.join(dir, 'inputs.tar');
  try {
    await command(root, resolveGitExe(), ['--no-replace-objects', 'archive', '--format=tar',
      '--output=' + archive, playbackBase, '--', ...paths],
    { log, env: { ...process.env, GIT_NO_LAZY_FETCH: '1' } });
    await command(dir, 'tar', ['-xf', 'inputs.tar'], { log });
    fs.unlinkSync(archive);
    return dir;
  } catch (error) {
    removePlaybackBase(root, dir);
    throw new Error('Unable to extract playback history. Require local commit ' + playbackBase +
      ' and tar. ' + error.message);
  }
}

export function removePlaybackBase(root, dir) {
  const safe = assertDistChildPath(root, dir);
  if (path.dirname(safe) !== path.join(root, 'dist') || !/^replay-[a-zA-Z0-9]{6}$/.test(path.basename(safe)))
    throw new Error('Unexpected playback replay directory.');
  fs.rmSync(safe, { recursive: true, maxRetries: 3 });
}

export function checkFrozenInputs(root, dir, id, log) {
  for (const file of frozen.get(id) || []) {
    if (!fs.readFileSync(path.join(root, file)).equals(fs.readFileSync(path.join(dir, file))))
      throw new Error('Frozen input differs from ' + playbackBase + ': ' + file);
    log('Byte-identical frozen input: ' + file);
  }
}

// Only restore metadata survives across invocations. Each build and execution
// still uses the newly extracted sources, its own intermediate files and cwd.
export function historicalRestorePath(root, name) {
  return assertPlainPath(assertDistChildPath(root, path.join(root, 'dist', 'nuget', playbackBase, name)));
}

// The original ConfigCopyTests command compiles the same historical sources.
cli(import.meta.url, async argv => {
  if (argv.length === 2 && argv[0] === '--remove-config-source') return removePlaybackBase(repoRoot, argv[1]);
  if (argv.length !== 1 || argv[0] !== '--config-source') throw new Error('Expected --config-source.');
  console.log(await stagePlaybackBase(repoRoot, () => {}, [
    'Source/UniversalSqueaker/Core', 'Source/UniversalSqueaker/Fallback',
  ]));
});
