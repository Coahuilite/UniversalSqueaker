import fs from 'node:fs';
import path from 'node:path';
import { createExclusiveLogDirectory } from './engine/dist-stage.mjs';
import { findPwsh7, sha256File } from './engine/runtime.mjs';
import { formatEvidenceFooter, VerifyRunner } from './engine/verify-runner.mjs';
import { resolveCarrier } from './resolve-carrier.mjs';
import { checkLicense } from './verify-license.mjs';
import { packDev } from './pack-dev.mjs';
import { appendOutput, args, assertPlainPath, cli, command, config, dotnet, fileExists, git, hosted,
  repoRoot, scriptsDir, select, value, xml } from './us-script-support.mjs';

const historicalGate16 = 'scripts/verify-historical-inputs.ps1; not a current compiler/runtime input';
const allIds = Array.from({ length: 37 }, (_, i) => i + 1).filter((id) => id !== 16);
const tempGates = new Set([2, 3, 35]);
const activeNames = new Map([
  [1, 'Kernel tests and frozen corpus replay'],
  [2, 'Config-copy lifecycle'],
  [3, 'Settings migration and baseline'],
  [4, 'Release log protocol'],
  [5, 'Dev log protocol'],
  [6, 'Selected carrier configuration and source identity'],
  [7, 'Main assembly Dev build'],
  [8, 'Main assembly Release build'],
  [9, 'Single-carrier payload and artifact selection'],
  [10, 'MPL-2.0 license'],
  [11, 'Attributed Schema=2 manifests'],
  [12, 'UiLogic, Schema=2 and localization'],
  [13, 'KernelHost layout and diagnostic integration'],
  [14, 'UI boundary audit'],
  [15, 'Stub coverage of product and harness'],
  [17, 'S1 OneShot and author declarations'],
  [18, 'S2 native bindings and pool adapters'],
  [19, 'S2 partial observation fails closed'],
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
  [37, 'DLL-only external author examples'],
]);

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
        g.id !== allIds[seen.size] || activeNames.get(g.id) !== g.name ||
        !['PASS', 'FAIL', 'BLOCKED'].includes(g.status) || !['Dev', 'Release', 'n/a'].includes(g.configuration) || !integer(g.elapsed_ms) ||
        !(g.status === 'PASS' ? g.exit === 0 && g.error_class === null :
          g.status === 'BLOCKED' ? g.exit === null && g.error_class === null :
            Number.isSafeInteger(g.exit) && g.exit !== 0 && ['restore-error', 'build-error', 'privacy-error', 'identity-error', 'license-error', 'check-failed'].includes(g.error_class))) {
      throw new Error('Invalid gate record in CI projection.');
    }
    seen.add(g.id);
  }
  const expectedNotRun = allIds.filter((id) => !seen.has(id) || summary.groups.find((g) => g.id === id)?.status === 'BLOCKED');
  if (summary.failures !== summary.groups.filter((g) => g.status !== 'PASS').length ||
      !exactKeys(receipt, ['status', 'phase', 'exit', 'notRunGateIds', 'historicalGate16', 'carrier', 'runAttempt']) ||
      receipt.historicalGate16 !== historicalGate16 || !['PASS', 'FAIL'].includes(receipt.status) ||
      !['setup', 'gates', 'pack', 'complete'].includes(receipt.phase) ||
      !Number.isSafeInteger(receipt.exit) || (receipt.exit === 0) !== (receipt.status === 'PASS') ||
      (receipt.status === 'PASS' && (receipt.phase !== 'complete' || summary.failures || expectedNotRun.length)) ||
      !/^\d+$/.test(receipt.runAttempt) || receipt.runAttempt !== (process.env.GITHUB_RUN_ATTEMPT || '0') ||
      JSON.stringify(receipt.notRunGateIds) !== JSON.stringify(expectedNotRun)) throw new Error('Invalid US verification receipt.');
  if (receipt.carrier !== null) {
    const c = receipt.carrier;
    if (!exactKeys(c, ['configuration', 'framework', 'informationalVersion', 'sha256']) ||
        !['Dev', 'Release'].includes(c.configuration) || c.framework !== '.NETFramework,Version=v4.7.2' ||
        !/^\d+\.\d+\.\d+(?:-dev)?\+[0-9a-f]{40}$/.test(c.informationalVersion) ||
        !/^[0-9a-f]{64}$/.test(c.sha256)) throw new Error('Invalid projected carrier identity.');
  }
  if (process.env.GITHUB_STEP_SUMMARY) {
    const rows = summary.groups.map((g) => '| ' + g.id + ' | ' + g.name + ' | ' + g.status + ' | ' +
      (g.exit ?? '—') + ' | ' + (g.error_class ?? '—') + ' |');
    fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, [
      '### US verification', '', 'Status: ' + receipt.status + ' (' + receipt.phase + ', exit ' + receipt.exit + ').', '',
      '| Gate | Name | Status | Exit | Class |', '|---|---|---|---|---|', ...rows, '',
      'Not run: ' + (receipt.notRunGateIds.join(', ') || 'none') + '. Gate 16 is historical and separate.', '',
    ].join('\n') + '\n');
  }
  appendOutput('projection-verified', 'true');
  console.log('[projection] verified closed public receipt');
}

function* descendants(node, name) {
  for (const child of node.children) {
    if (child.name === name) yield child;
    yield* descendants(child, name);
  }
}

async function verify(f) {
  const root = path.resolve(repoRoot, f['project-root'] || '.');
  const ciMode = Boolean(f['ci-mode'] || hosted);
  const projection = f['ci-projection-dir'] && assertPlainPath(path.resolve(root, f['ci-projection-dir']));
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
  const host = f['development-carrier'] ? 'Dev' : 'Release';
  const rootFile = (rel) => path.join(root, rel);
  const source = f['ferritelib-source-root'] ? path.resolve(root, f['ferritelib-source-root']) :
    fs.existsSync(rootFile('ci-ferritelib/.git')) ? rootFile('ci-ferritelib') : rootFile('../ferritelib');
  const project = rootFile('Source/UniversalSqueaker/UniversalSqueaker.csproj');
  let phase = 'setup';
  let exit = 1;
  let carrier;
  let publicCarrier = null;
  let taskTempDir;
  const fmt = (error) => error?.stack || error?.message || String(error);
  const notRun = () => allIds.filter((id) => !runner.groups.some((group) => group.id === id && group.status !== 'BLOCKED'));

  try {
    const selection = resolveCarrier(root, f['ferritelib-artifact-path']);
    carrier = selection.carrierPath;
    const identity = selection.carrier;
    runner.meta = { commit: runner.sourceHead, sourceDirty: runner.sourceChanges.length > 0,
      sourceChanges: runner.sourceChanges, carrier, carrierIdentity: identity.informationalVersion, carrierSource: source,
      sdkContract: 'SDK10 + runtime8 (net8 tools); net472 on Windows', noRestore: Boolean(f['no-restore']), historicalGate16 };
    if (['Dev', 'Release'].includes(identity.configuration) && identity.framework === '.NETFramework,Version=v4.7.2' &&
        /^\d+\.\d+\.\d+(?:-dev)?\+[0-9a-f]{40}$/.test(identity.informationalVersion)) {
      publicCarrier = { configuration: identity.configuration, framework: identity.framework,
        informationalVersion: identity.informationalVersion, sha256: sha256File(carrier) };
    }
    if (f['task-temp-dir'] && !f['skip-temp-fixture-gates']) {
      taskTempDir = createExclusiveLogDirectory(root, assertPlainPath(path.resolve(root, f['task-temp-dir'])));
    }
    const flProperty = '-p:FerriteLibArtifactPath=' + carrier;
    const buildArgs = [flProperty, '--no-restore', '--disable-build-servers'];
    const setup = (argv, log) => command(root, dotnet, argv, { log: localLog(log) });
    await setup(['--info'], 'dotnet-info.log');
    if (!f['no-restore']) {
      const projects = [project];
      for (const dir of fs.readdirSync(rootFile('tools'), { withFileTypes: true }).filter((d) => d.isDirectory())) {
        const parent = rootFile('tools/' + dir.name);
        projects.push(...fs.readdirSync(parent).filter((name) => name.endsWith('.csproj')).map((name) => path.join(parent, name)));
      }
      projects.push(...['VerseStub', 'UnityEngineInputLegacyModuleStub'].map((s) => rootFile('tools/FerriteLib08.Stubs/Stubs/' + s + '/' + s + '.csproj')));
      for (const p of projects) await setup(['restore', p, '--nologo', flProperty], 'restore.log');
    }
    phase = 'gates';
    const builds = new Set();
    const gate = (id, retryHint, action, configuration = 'n/a') => runner.runCheck({
      id, name: activeNames.get(id), retryHint, configuration, actionDescription: retryHint, continueAfterFailure: id === 15,
      ready: !(tempGates.has(id) && f['skip-temp-fixture-gates']),
      async fn({ writeLog }) {
        const run = (exe, argv, env) => command(root, exe, argv, { log: writeLog, env });
        try { await action(run, writeLog); }
        catch (error) { return { exitCode: error.exitCode || 1, message: fmt(error) }; }
      },
    });

    const tool = (id, name, configuration = 'Release', flags = []) => gate(id,
      'dotnet run --project tools/' + name + ' -c ' + configuration + (flags.length ? ' -- ' + flags.join(' ') : ''),
      async (run, log) => {
        const p = rootFile('tools/' + name + '/' + name + '.csproj');
        const key = name + '/' + configuration;
        if (!builds.has(key)) {
          const extra = name === 'UniversalSqueakerKernelHostTests' ? ['-p:UsProductAlreadyBuilt=true', '-p:UsVerificationNoRestore=true',
            '-p:UsProductArtifactPath=' + rootFile('dist/build/' + configuration + '/UniversalSqueaker.dll')] : [];
          await run(dotnet, ['build', p, '-c', configuration, '--nologo', ...buildArgs, ...extra]);
          builds.add(key);
        } else log('Reusing this invocation build: ' + key);
        const info = xml(p);
        const framework = value(info, 'PropertyGroup', 'TargetFramework');
        if (!framework) throw new Error('Tool needs one explicit TargetFramework: ' + name);
        const file = path.join(path.dirname(p), 'bin', configuration, framework, value(info, 'PropertyGroup', 'AssemblyName') || name);
        const env = tempGates.has(id) && taskTempDir ? { ...process.env, TEMP: taskTempDir, TMP: taskTempDir, TMPDIR: taskTempDir } : undefined;
        if (framework === 'net472') await run(file + '.exe', flags, env);
        else await run(dotnet, [file + '.dll', ...flags], env);
      }, configuration);
    const audioName = 'UniversalSqueakerAudioBindingTests';
    const settings = 'UniversalSqueakerSettingsMigrationTests';
    const audio = (id, flag, configuration) => tool(id, audioName, configuration, [flag]);
    const variant = (id, family, property, target, arg) => gate(id, 'Build ' + audioName + ' with -p:' + property + '=' + target + ' and isolated output/obj; run ' + arg, async (run) => {
      const out = path.join(logs, 'variants', family, target);
      const obj = path.join(logs, 'variants/obj', family, target);
      await run(dotnet, ['build', rootFile('tools/' + audioName), '-c', 'Release', '--no-restore', '-m:1',
        '-p:' + property + '=' + target, '-p:OutputPath=' + out + '/', '-p:IntermediateOutputPath=' + obj + '/']);
      await run(path.join(out, audioName + '.exe'), [arg]);
    }, 'Release');

    await tool(1, 'UniversalSqueakerKernelTests');
    await tool(2, 'UniversalSqueakerConfigCopyTests');
    await tool(3, settings);
    await tool(4, 'UniversalSqueakerLogTests');
    await tool(5, 'UniversalSqueakerLogTests', 'Dev');
    await gate(6, 'Select the explicit read-only FL artifact that produced this paired build.', (_run, log) => {
      if (identity.framework !== '.NETFramework,Version=v4.7.2') throw new Error('The current verifier consumes only an RW1.6/net472 carrier.');
      if (identity.configuration !== host) throw new Error('Expected a ' + host + ' carrier.');
      if (f['development-carrier']) { log('Development carrier; does not establish release evidence.'); return; }
      if (!fs.existsSync(path.join(source, '.git'))) throw new Error('Selected fixed carrier source checkout is required.');
      const head = git(source, ['rev-parse', 'HEAD']);
      if (git(source, ['status', '--porcelain']) || identity.informationalVersion?.split('+')[1]?.trim() !== head) {
        throw new Error('Release verification requires a clean carrier checkout matching the DLL source commit.');
      }
    }, host);
    for (const [id, c] of [[7, 'Dev'], [8, 'Release']]) {
      await gate(id, 'dotnet build Source/UniversalSqueaker/UniversalSqueaker.csproj -c ' + c + ' with the selected carrier',
        (run) => run(dotnet, ['build', project, '-c', c, ...buildArgs]), c);
    }
    await gate(9, 'Run verify-artifact-selection.mjs with the carrier used to build Dev and Release.', async (run) => {
      if (!fileExists(rootFile('dist/build/Release/UniversalSqueaker.dll')) || fileExists(rootFile('dist/build/Release/FerriteLib.UiKit.dll'))) {
        throw new Error('The build must contain the US payload and no embedded FerriteLib carrier.');
      }
      await run(process.execPath, [path.join(scriptsDir, 'verify-artifact-selection.mjs'), '--project-root', root, '--ferritelib-artifact-path', carrier]);
    }, 'Release');
    await gate(10, 'node scripts/verify-license.mjs --ferritelib-source-root <checkout>',
      () => checkLicense(root, fileExists(path.join(source, 'LICENSE')) ? source : undefined));
    await gate(11, 'Check the three embedded Schema=2 manifests.', () => {
      for (const part of ['Layout.Schema2.xml', 'Layout.Overlay.Schema2.xml', 'Layout.RemixConfirm.Schema2.xml']) {
        const page = xml(rootFile('Source/UniversalSqueaker/UI/' + part));
        if (page.name !== 'UiPage' || page.attributes.Schema !== '2' || page.attributes.Source !== config.packageId ||
            descendants(page, 'Widget').next().done) throw new Error('Missing attributed Schema=2 widgets: ' + part);
      }
    });
    await tool(12, 'UniversalSqueakerUiLogicTests');
    await tool(13, 'UniversalSqueakerKernelHostTests', host);
    await gate(14, 'node scripts/ui-boundary-audit.mjs',
      (run) => run(process.execPath, [path.join(scriptsDir, 'ui-boundary-audit.mjs'), '--project-root', root]));
    await gate(15, 'Run the selected FL stub-coverage scan with both assemblies and the existing US exemption ledger.', async (run) => {
      const scanner = path.join(source, 'scripts/stub-coverage-scan.ps1');
      if (!fileExists(scanner)) throw new Error('The pinned carrier checkout is missing stub-coverage-scan.ps1.');
      const q = (s) => "'" + s.replaceAll("'", "''") + "'";
      const targets = [rootFile('dist/build/Release/UniversalSqueaker.dll'),
        rootFile('tools/UniversalSqueakerKernelHostTests/bin/' + host + '/net472/UniversalSqueakerKernelHostTests.exe')];
      await run(findPwsh7(), ['-NoProfile', '-NonInteractive', '-Command', '& ' + q(scanner) + ' -Path ' + q(root) +
        ' -Assembly @(' + targets.map(q).join(',') + ') -StubsDir ' + q(rootFile('dist/fl08-migration-a001/stubs/' + host)) +
        ' -Exemptions ' + q(rootFile('scripts/stub-coverage-exemptions.txt')) + '; exit $LASTEXITCODE']);
    }, host);

    // Gate 16 is historical only. It stays outside current Gate 17–37 dispatch.
    await tool(17, 'UniversalSqueakerOneShotTests');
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
    await gate(28, 'Run the Release unselected and Dev Equip modes in separate processes.', async (run) => {
      for (const [c, flag] of [['Release', '--dc-unselected'], ['Dev', '--equip-dev-entry']]) {
        if (!builds.has(audioName + '/' + c)) {
          await run(dotnet, ['build', rootFile('tools/' + audioName + '/' + audioName + '.csproj'), '-c', c, '--nologo', ...buildArgs]);
          builds.add(audioName + '/' + c);
        }
        await run(rootFile('tools/' + audioName + '/bin/' + c + '/net472/' + audioName + '.exe'), [flag]);
      }
    });
    await variant(29, 'dc', 'DcFixtureTarget', 'MissingWoundedAndMeleeMarker', '--dc-missing');
    await audio(30, '--work-core');
    await variant(31, 'work', 'WorkFixtureTarget', 'MissingSow', '--work-missing');
    await tool(32, 'UniversalSqueakerRefactorCoreTests');
    await tool(33, 'UniversalSqueakerDomainAdapterTests');
    await audio(34, '--refactor-through');
    await tool(35, settings, 'Release', ['--commit-contract']);
    await tool(36, settings, 'Release', ['--public-template']);
    await gate(37, 'Build the monolith author examples against the Gate 8 Release DLL.',
      (run) => run(dotnet, ['build', rootFile('tools/UniversalSqueakerExternalAuthorTests'), '-c', 'Release', '--no-restore',
        '--nologo', '-p:UsExpectedAuthorAssembly=UniversalSqueaker',
        '-p:UniversalSqueakerArtifactPath=' + rootFile('dist/build/Release/UniversalSqueaker.dll')]), 'Release');
    if (runner.failed) throw new Error('Verification failed or was incomplete; independent groups ran, see summary.json.');
    if (f['pack-dev']) {
      phase = 'pack';
      await packDev(root, { 'ferritelib-artifact-path': carrier });
    }
    phase = 'complete';
    exit = 0;
  } catch (error) {
    exit = error.exitCode || runner.groups.find((g) => g.status === 'FAIL')?.exit || 1;
    localLog('verification-error.log')(fmt(error));
    if (!ciMode) console.error(error.message + ' Logs: ' + logs);
  } finally {
    runner.writeSummary({ results: runner.groups.map((g) => ({ id: g.id, name: g.name, exit: g.exit, seconds: g.elapsed_ms / 1000, log: g.log })),
      notRunGateIds: notRun(), historicalGate16, verificationExit: exit, taskTempDir, phase });
    if (f['evidence-footer']) {
      fs.writeFileSync(path.join(logs, 'evidence-footer.txt'), formatEvidenceFooter({
        repoRoot: root, generatorPath: path.join(scriptsDir, 'verify-local.mjs'), configuration: host, subject: 'US current verification',
        command: [process.execPath, ...process.argv.slice(1)].join(' '), exitCode: exit, gates: runner.gateResults,
        artifactPaths: ['dist/build/' + host + '/UniversalSqueaker.dll'], carrierPaths: carrier ? [path.relative(root, carrier)] : [],
      }) + '\n', { flag: 'wx' });
    }
    if (projection) {
      runner.writeCiProjection(projection, { 'verification.json': { status: exit ? 'FAIL' : 'PASS', phase, exit,
        notRunGateIds: notRun(), historicalGate16, carrier: publicCarrier, runAttempt: process.env.GITHUB_RUN_ATTEMPT || '0' } });
    }
  }
  console.log('[verify] status=' + (exit ? 'FAIL' : 'PASS') + ' phase=' + phase + ' exit=' + exit +
    (f['development-carrier'] ? ' (development carrier)' : ''));
  if (exit) process.exitCode = exit > 0 ? exit : 1;
}

cli(import.meta.url, (argv) => verify(args(argv, ['project-root', 'ferritelib-artifact-path', 'ferritelib-source-root',
  'log-directory', 'task-temp-dir', 'ci-projection-dir'], ['pack-dev', 'development-carrier', 'no-restore',
  'skip-temp-fixture-gates', 'ci-mode', 'check-ci-projection', 'evidence-footer'])));
