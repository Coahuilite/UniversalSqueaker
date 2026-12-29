import fs from 'node:fs';
import path from 'node:path';
import { createExclusiveLogDirectory } from './engine/dist-stage.mjs';
import { formatEvidenceFooter, VerifyRunner } from './engine/verify-runner.mjs';
import { checkFrozenInputs, historicalRestorePath, playbackBase, removePlaybackBase,
  replayGates, stagePlaybackBase } from './engine/playback-history.mjs';
import { checkLicense } from './verify-license.mjs';
import { bootstrapPath, checkExternalAuthor, entryPath, imagePath, manifestPath, packDev } from './pack-dev.mjs';
import { appendOutput, args, assertPlainPath, cli, command, dotnet, git, hosted,
  repoRoot, scriptsDir, value, xml } from './us-script-support.mjs';

const historicalGate16 = 'archived at 5377bc7:scripts/verify-historical-inputs.ps1; not a current compiler/runtime input';
const tempGates = new Set([2, 3, 35]);
const activeNames = new Map([
  [1, 'Kernel selection and frozen corpus'],
  [2, 'Historical VF1 config-copy lifecycle only'],
  [3, 'Settings migration and baseline'],
  [4, 'Release log protocol'],
  [5, 'Dev log protocol'],
  [10, 'MPL-2.0 license'],
  [12, 'UI logic and localization'],
  [17, 'S1 OneShot and author declarations'],
  [18, 'S2 native bindings and pool adapters'],
  [19, 'S2 final sound binding after partial XML observation'],
  [20, 'D-A actual Select production chain'],
  [21, 'D-C Select settings and accepted feedback'],
  [22, 'D-A Select missing internal target'],
  [23, 'D-A Select missing feedback target'],
  [24, 'D-B native Eat owner and independent result'],
  [25, 'D-B missing Chew isolates precision'],
  [26, 'D-B fixed-contract result routing'],
  [27, 'D-C fifteen native-shape production callers'],
  [28, 'D-C inactive runtime and Dev Equip entry'],
  [29, 'D-C missing Wounded and melee marker'],
  [30, 'Core Work processes and care lifecycles'],
  [31, 'Core Work missing Sow isolates mechanism'],
  [32, 'Whole production Core without platform references'],
  [33, 'Canonical-domain GameRuntime adapter'],
  [34, 'Select, Eat and Attack through-chain'],
  [35, 'Queued edits and physical atomic save'],
  [36, 'Public template through production loader'],
  [37, 'RimWorld 1.7 external author and host examples'],
]);
for (const id of replayGates) {
  activeNames.set(id, activeNames.get(id) + (id === 2 ? ' at ' : ' + historical replay at ') + playbackBase.slice(0, 7));
}

const offlineIds = [...activeNames.keys()].filter(id => id !== 37);
const nativeInputs = ['rimworld17-dir', 'harmony17-artifact-path', 'icespar-root', 'output-root', 'framework-version'];

function exactKeys(obj, keys) {
  return obj && typeof obj === 'object' && !Array.isArray(obj) &&
    Object.keys(obj).length === keys.length && keys.every((key) => Object.hasOwn(obj, key));
}

function checkCiProjection(root, dir) {
  const keys = ['ci-summary.json', 'verification.json'];
  const entries = fs.readdirSync(dir, { withFileTypes: true });
  if (entries.length !== keys.length || entries.some((e) => !e.isFile() || !keys.includes(e.name))) {
    throw new Error('CI projection is not the two-file closed set.');
  }
  const load = (file) => JSON.parse(fs.readFileSync(path.join(dir, file), 'utf8'));
  const summary = load(keys[0]);
  const receipt = load(keys[1]);
  const integer = (v) => Number.isSafeInteger(v) && v >= 0;
  if (!exactKeys(summary, ['source_head', 'source_dirty', 'runtime', 'elapsed_ms', 'failures', 'groups']) ||
      summary.source_head !== git(root, ['rev-parse', 'HEAD']) || !/^[0-9a-f]{40}$/.test(summary.source_head) ||
      typeof summary.source_dirty !== 'boolean' || !/^node v\d+\.\d+\.\d+$/.test(summary.runtime) ||
      !integer(summary.elapsed_ms) || !integer(summary.failures) || !Array.isArray(summary.groups)) {
    throw new Error('CI projection summary violates its public schema.');
  }
  const seen = new Set();
  for (const g of summary.groups) {
    if (!exactKeys(g, ['id', 'name', 'status', 'exit', 'error_class', 'configuration', 'elapsed_ms']) ||
        g.id !== offlineIds[seen.size] || activeNames.get(g.id) !== g.name ||
        !['PASS', 'FAIL', 'BLOCKED'].includes(g.status) || !['Dev', 'Release', 'n/a'].includes(g.configuration) || !integer(g.elapsed_ms) ||
        !(g.status === 'PASS' ? g.exit === 0 && g.error_class === null :
          g.status === 'BLOCKED' ? g.exit === null && g.error_class === null :
            Number.isSafeInteger(g.exit) && g.exit !== 0 && ['restore-error', 'build-error', 'privacy-error', 'identity-error', 'license-error', 'check-failed'].includes(g.error_class))) {
      throw new Error('Invalid gate record in CI projection.');
    }
    seen.add(g.id);
  }
  const expectedNotRun = offlineIds.filter((id) => !seen.has(id) || summary.groups.find((g) => g.id === id)?.status === 'BLOCKED');
  if (summary.failures !== summary.groups.filter((g) => g.status !== 'PASS').length ||
      !exactKeys(receipt, ['status', 'phase', 'exit', 'notRunGateIds', 'historicalGate16', 'scope', 'runAttempt']) ||
      receipt.scope !== 'offline' || receipt.historicalGate16 !== historicalGate16 || !['PASS', 'FAIL'].includes(receipt.status) ||
      !['setup', 'gates', 'complete'].includes(receipt.phase) ||
      !Number.isSafeInteger(receipt.exit) || (receipt.exit === 0) !== (receipt.status === 'PASS') ||
      (receipt.status === 'PASS' && (receipt.phase !== 'complete' || summary.failures || expectedNotRun.length)) ||
      !/^\d+$/.test(receipt.runAttempt) || receipt.runAttempt !== (process.env.GITHUB_RUN_ATTEMPT || '0') ||
      JSON.stringify(receipt.notRunGateIds) !== JSON.stringify(expectedNotRun)) throw new Error('Invalid US verification receipt.');
  if (process.env.GITHUB_STEP_SUMMARY) {
    const rows = summary.groups.map((g) => '| ' + g.id + ' | ' + g.name + ' | ' + g.status + ' | ' +
      (g.exit ?? '—') + ' | ' + (g.error_class ?? '—') + ' |');
    fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, [
      '### US offline verification (excludes native packaging and Gate 37)', '', 'Status: ' + receipt.status + ' (' + receipt.phase + ', exit ' + receipt.exit + ').', '',
      '| Gate | Name | Status | Exit | Class |', '|---|---|---|---|---|', ...rows, '',
      'Not run: ' + (receipt.notRunGateIds.join(', ') || 'none') + '. Gate 16 is historical and separate.', '',
    ].join('\n') + '\n');
  }
  appendOutput('projection-verified', 'true');
  console.log('[projection] verified closed public receipt');
}

async function verify(f) {
  const root = path.resolve(repoRoot, f['project-root'] || '.');
  const ciMode = Boolean(f['ci-mode'] || hosted);
  const projection = f['ci-projection-dir'] && assertPlainPath(path.resolve(root, f['ci-projection-dir']));
  const native = Boolean(f['pack-dev']);
  if (native && (ciMode || projection || f['no-restore'])) {
    throw new Error('Native packaging and Gate 37 require local verification with restore and no CI projection.');
  }
  if (native && !f['rimworld17-dir']) throw new Error('--pack-dev requires --rimworld17-dir.');
  if (!native && (f.zip || f.steam || nativeInputs.some(key => f[key]))) throw new Error('Native build inputs, --steam and --zip require --pack-dev.');
  if (f.steam && f['icespar-root']) throw new Error('Steam requires the native player window.');
  const scope = native ? 'offline+native1.7' : 'offline';
  const gateIds = native ? [...activeNames.keys()] : offlineIds;
  if (f['check-ci-projection']) {
    if (!projection) throw new Error('--check-ci-projection requires --ci-projection-dir.');
    checkCiProjection(root, projection);
    return;
  }
  if (f['evidence-footer'] && ciMode) throw new Error('Evidence footer is local-only.');
  assertPlainPath(path.resolve(root, f['log-directory'] || 'dist/verify'));
  const runner = new VerifyRunner({ repoRoot: root, style: 'us', ciMode, logDirectory: f['log-directory'] });
  const logs = runner.logsDir;
  const localLog = (name) => (line) => fs.appendFileSync(path.join(logs, name), line + '\n');
  const rootFile = (rel) => path.join(root, rel);
  const artifactPaths = [];
  let phase = 'setup';
  let exit = 1;
  let taskTempDir;
  let history;
  const fmt = (error) => error?.stack || error?.message || String(error);
  const notRun = () => gateIds.filter((id) => !runner.groups.some((group) => group.id === id && group.status !== 'BLOCKED'));

  try {
    runner.meta = { scope, noRestore: Boolean(f['no-restore']), historicalGate16, playbackBase };
    console.log('[verify] scope=' + scope + (native ? '' : ' (excludes RimWorld 1.7 packaging and Gate 37)'));
    if (f['task-temp-dir'] && !f['skip-temp-fixture-gates']) {
      taskTempDir = createExclusiveLogDirectory(root, assertPlainPath(path.resolve(root, f['task-temp-dir'])));
    }
    const buildArgs = ['--no-restore', '--disable-build-servers'];
    const setup = (argv, log) => command(root, dotnet, argv, { log: localLog(log) });
    await setup(['--info'], 'dotnet-info.log');
    history = await stagePlaybackBase(root, localLog('playback-history.log'));
    phase = 'gates';
    const builds = new Set();
    const restored = new Set();
    const gate = (id, retryHint, action, configuration = 'n/a') => runner.runCheck({
      id, name: activeNames.get(id), retryHint, configuration, actionDescription: retryHint, continueAfterFailure: true,
      ready: !(tempGates.has(id) && f['skip-temp-fixture-gates']),
      async fn({ writeLog }) {
        const run = (exe, argv, env, cwd = root) => command(cwd, exe, argv, { log: writeLog, env });
        try { await action(run, writeLog); }
        catch (error) { return { exitCode: error.exitCode || 1, message: fmt(error) }; }
      },
    });

    const runTool = async (run, log, id, name, configuration, flags, cwd = root) => {
      const p = path.join(cwd, 'tools', name, name + '.csproj');
      const key = p + '/' + configuration;
      const invoke = (argv, env) => run(dotnet, argv, env, cwd);
      const restoreArgs = cwd === history ? ['-p:MSBuildProjectExtensionsPath=' + historicalRestorePath(root, name) + '/'] : [];
      if (!builds.has(key)) {
        if (!f['no-restore'] && !restored.has(p)) {
          await invoke(['restore', p, '--nologo', ...restoreArgs]);
          restored.add(p);
        }
        await invoke(['build', p, '-c', configuration, '--nologo', ...buildArgs, ...restoreArgs]);
        builds.add(key);
      } else log('Reusing this invocation build: ' + key);
      const info = xml(p);
      const framework = value(info, 'PropertyGroup', 'TargetFramework');
      if (!framework) throw new Error('Tool needs one explicit TargetFramework: ' + name);
      const file = path.join(path.dirname(p), 'bin', configuration, framework, value(info, 'PropertyGroup', 'AssemblyName') || name);
      const env = tempGates.has(id) && taskTempDir ? { ...process.env, TEMP: taskTempDir, TMP: taskTempDir, TMPDIR: taskTempDir } : undefined;
      await invoke([file + '.dll', ...flags], env);
    };
    const tool = (id, name, configuration = 'Release', flags = []) => gate(id,
      (replayGates.has(id) ? 'Run node scripts/verify-local.mjs with local commit ' + playbackBase + '. ' : '') +
        (id === 2 ? '' : 'dotnet run --project tools/' + name + ' -c ' + configuration + (flags.length ? ' -- ' + flags.join(' ') : '')),
      async (run, log) => {
        let failure;
        for (const cwd of id === 2 ? [history] : replayGates.has(id) ? [root, history] : [root]) {
          const label = cwd === history ? 'historical ' + playbackBase : 'candidate';
          log('[' + label + '] cwd=' + cwd);
          try {
            if (cwd === history) checkFrozenInputs(root, history, id, log);
            await runTool(run, log, id, name, configuration, flags, cwd);
            log('[' + label + '] PASS');
          } catch (error) {
            log('[' + label + '] FAIL ' + fmt(error));
            failure ??= error;
          }
        }
        if (failure) throw failure;
      }, configuration);
    const audioName = 'UniversalSqueakerAudioBindingTests';
    const settings = 'UniversalSqueakerSettingsMigrationTests';
    const kernel = 'UniversalSqueakerKernelTests';
    const audio = (id, flag, configuration) => tool(id, audioName, configuration, [flag]);
    const variant = (id, family, property, target, arg) => gate(id, 'Build ' + audioName + ' with -p:' + property + '=' + target + ' and isolated output/obj; run ' + arg, async (run) => {
      const out = path.join(logs, 'variants', family, target);
      const obj = path.join(logs, 'variants/obj', family, target);
      await run(dotnet, ['build', rootFile('tools/' + audioName), '-c', 'Release', '--no-restore', '-m:1',
        '-p:' + property + '=' + target, '-p:OutputPath=' + out + '/', '-p:IntermediateOutputPath=' + obj + '/']);
      await run(dotnet, [path.join(out, audioName + '.dll'), arg]);
    }, 'Release');

    await tool(1, kernel);
    await tool(2, 'UniversalSqueakerConfigCopyTests');
    await tool(3, settings);
    await tool(4, 'UniversalSqueakerLogTests');
    await tool(5, 'UniversalSqueakerLogTests', 'Dev');
    await gate(10, 'node scripts/verify-license.mjs', () => checkLicense(root));
    await tool(12, 'UniversalSqueakerUiLogicTests');
    // Gate 16 is historical only. It stays outside current Gate 17–37 dispatch.
    await tool(17, kernel, 'Release', ['--oneshot']);
    await tool(18, audioName);
    await audio(19, '--partial-observation');
    await audio(20, '--da-select');
    await audio(21, '--dc-select-settings');
    await variant(22, 'select', 'SelectFixtureTarget', 'MissingInternal', '--da-select-missing-target');
    await variant(23, 'select', 'SelectFixtureTarget', 'MissingFeedback', '--da-select-missing-target');
    await audio(24, '--db-eat');
    await variant(25, 'eat', 'EatFixtureTarget', 'MissingChew', '--db-eat-missing');
    await audio(26, '--db-result-routing');
    await audio(27, '--dc-native');
    await gate(28, 'Run the Release unselected and Dev Equip modes in separate processes.', async (run, log) => {
      await runTool(run, log, 28, audioName, 'Release', ['--dc-unselected']);
      await runTool(run, log, 28, audioName, 'Dev', ['--equip-dev-entry']);
    });
    await variant(29, 'dc', 'DcFixtureTarget', 'MissingWoundedAndMeleeMarker', '--dc-missing');
    await audio(30, '--work-core');
    await variant(31, 'work', 'WorkFixtureTarget', 'MissingSow', '--work-missing');
    await tool(32, 'UniversalSqueakerRefactorCoreTests');
    await tool(33, 'UniversalSqueakerDomainAdapterTests');
    await audio(34, '--refactor-through');
    await tool(35, settings, 'Release', ['--commit-contract']);
    await tool(36, settings, 'Release', ['--public-template']);
    if (runner.failed || notRun().some(id => id !== 37)) throw new Error('Offline verification failed or was incomplete.');
    removePlaybackBase(root, history);
    history = undefined;
    if (native) {
      phase = 'pack';
      const inputs = Object.fromEntries(nativeInputs.filter(key => f[key]).map(key => [key, f[key]]));
      const delivery = await packDev(root, { ...inputs, zip: f.zip, steam: f.steam });
      const bootstrapDll = path.join(delivery.framework.deliveryDir, bootstrapPath);
      const record = file => artifactPaths.push(path.relative(root, file));
      for (const p of [entryPath, bootstrapPath, imagePath, manifestPath])
        record(path.join(delivery.deliveryDir, p));
      for (const p of delivery.framework.stagedFiles) record(path.join(delivery.framework.deliveryDir, p));
      for (const item of [delivery, delivery.framework]) if (item.zip) record(item.zip.zipPath);
      phase = 'gates';
      await gate(37, 'Compile external authors against the staged Bootstrap and SDK for RimWorld 1.7.',
        async (run, log) => {
          const project = rootFile('tools/UniversalSqueakerExternalAuthorTests');
          await run(dotnet, ['build', project, '-c', 'Release', '-f', 'net10.0', '--no-incremental', '--nologo',
            '--disable-build-servers', '-p:RimWorld17Dir=' + path.resolve(root, f['rimworld17-dir']),
            ...(f['harmony17-artifact-path'] ? ['-p:Harmony17ArtifactPath=' + path.resolve(root, f['harmony17-artifact-path'])] : []),
            '-p:UniversalSqueakerArtifactPath=' + bootstrapDll]);
          delivery.verifyConsumerInputs();
          const worker = path.join(project, 'bin/Release/net10.0/Example.Worker.dll');
          const image = checkExternalAuthor(worker);
          record(worker);
          log('Example.Worker ' + image.version + ' sha256=' + image.hash + ' references=' + image.refs.join(', '));
        }, 'Release');
      if (runner.failed || notRun().length) throw new Error('External author verification failed or was incomplete.');
    }
    phase = 'complete';
    exit = 0;
  } catch (error) {
    exit = error.exitCode || runner.groups.find((g) => g.status === 'FAIL')?.exit || 1;
    localLog('verification-error.log')(fmt(error));
    if (!ciMode) console.error(error.message + ' Logs: ' + logs);
  } finally {
    if (history) {
      try { removePlaybackBase(root, history); }
      catch (error) { localLog('verification-error.log')(fmt(error)); }
    }
    runner.writeSummary({ results: runner.groups.map((g) => ({ id: g.id, name: g.name, exit: g.exit, seconds: g.elapsed_ms / 1000, log: g.log })),
      notRunGateIds: notRun(), historicalGate16, verificationExit: exit, taskTempDir, phase });
    if (f['evidence-footer']) {
      fs.writeFileSync(path.join(logs, 'evidence-footer.txt'), formatEvidenceFooter({
        repoRoot: root, generatorPath: path.join(scriptsDir, 'verify-local.mjs'), configuration: 'Release + Dev', subject: 'US verification ' + scope,
        command: [process.execPath, ...process.argv.slice(1)].join(' '), exitCode: exit, gates: runner.gateResults,
        artifactPaths,
      }) + '\n', { flag: 'wx' });
    }
    if (projection) {
      runner.writeCiProjection(projection, { 'verification.json': { status: exit ? 'FAIL' : 'PASS', phase, exit,
        notRunGateIds: notRun(), historicalGate16, scope, runAttempt: process.env.GITHUB_RUN_ATTEMPT || '0' } });
    }
  }
  console.log('[verify] scope=' + scope + ' status=' + (exit ? 'FAIL' : 'PASS') + ' phase=' + phase + ' exit=' + exit);
  if (exit) process.exitCode = exit > 0 ? exit : 1;
}

cli(import.meta.url, (argv) => verify(args(argv, ['project-root', ...nativeInputs,
  'log-directory', 'task-temp-dir', 'ci-projection-dir'], ['pack-dev', 'zip', 'steam', 'no-restore',
  'skip-temp-fixture-gates', 'ci-mode', 'check-ci-projection', 'evidence-footer'])));
