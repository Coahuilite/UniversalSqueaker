import fs from 'node:fs';
import path from 'node:path';
import { createExclusiveLogDirectory } from './engine/dist-stage.mjs';
import { formatEvidenceFooter, VerifyRunner } from './engine/verify-runner.mjs';
import { checkLicense } from './verify-license.mjs';
import { bootstrapPath, checkExternalAuthor, entryPath, imagePath, manifestPath, packDev } from './pack-dev.mjs';
import { appendOutput, args, assertPlainPath, cli, command, dotnet, git, hosted,
  repoRoot, scriptsDir, value, xml } from './us-script-support.mjs';

const historicalGate16 = 'archived at 5377bc7:scripts/verify-historical-inputs.ps1; not a current compiler/runtime input';
const tempGates = new Set([3, 38, 39]);

// Functional-domain verification registry. Legacy Gate IDs are preserved through 0.8.x (retired 2, 19, 35).
const gateCatalog = [
  // Core (L1a Pure BCL)
  { id: 1, domain: 'core', configuration: 'Release', name: 'Kernel selection and ordinary corpus' },
  { id: 17, domain: 'core', configuration: 'Release', name: 'S1 OneShot and author declarations' },
  { id: 32, domain: 'core', configuration: 'Release', name: 'Whole production Core without platform references' },
  // Hosting & SDK (L1a Pure BCL)
  { id: 38, domain: 'hosting', configuration: 'Release', name: 'Hosting manifest, SHA-256 PE, election and SDK wire contract' },
  // Settings & Persistence (L1a/L1b)
  { id: 3, domain: 'settings', configuration: 'Release', name: 'Settings v2 baseline, persistence state machine and Scribe round-trip' },
  { id: 36, domain: 'settings', configuration: 'Release', name: 'Public template through production loader' },
  { id: 39, domain: 'settings', configuration: 'Release', name: 'Settings reset and persistence queue isolation' },
  // Observability & Localization (L1a Pure BCL)
  { id: 4, domain: 'observability', configuration: 'Release', name: 'Release log protocol (active fmt=1/2 and fmt=3)' },
  { id: 5, domain: 'observability', configuration: 'Dev', name: 'Dev log protocol (active fmt=1/2 and fmt=3)' },
  { id: 12, domain: 'observability', configuration: 'Release', name: 'ActionPresentations, Keyed localization and Icespar layout styles' },
  // Native Adapters & Fault Isolation (L1b Controlled Doubles + Missing-Target Builds)
  { id: 18, domain: 'adapters', configuration: 'Release', name: 'S2 native bindings, final objects and pool adapters' },
  { id: 20, domain: 'adapters', configuration: 'Release', name: 'D-A actual Select production chain' },
  { id: 21, domain: 'adapters', configuration: 'Release', name: 'D-C Select settings and accepted feedback' },
  { id: 22, domain: 'adapters', configuration: 'Release', name: 'D-A Select missing internal target' },
  { id: 23, domain: 'adapters', configuration: 'Release', name: 'D-A Select missing feedback target' },
  { id: 24, domain: 'adapters', configuration: 'Release', name: 'D-B native Eat owner and independent result' },
  { id: 25, domain: 'adapters', configuration: 'Release', name: 'D-B missing Chew isolates precision' },
  { id: 26, domain: 'adapters', configuration: 'Release', name: 'D-B fixed-contract result routing' },
  { id: 27, domain: 'adapters', configuration: 'Release', name: 'D-C fifteen native-shape production callers' },
  { id: 28, domain: 'adapters', configuration: 'Release', name: 'D-C Release unselected runtime gate' },
  { id: 29, domain: 'adapters', configuration: 'Release', name: 'D-C missing Wounded and melee marker' },
  { id: 30, domain: 'adapters', configuration: 'Release', name: 'Core Work processes and care lifecycles' },
  { id: 31, domain: 'adapters', configuration: 'Release', name: 'Core Work missing Sow isolates mechanism' },
  { id: 33, domain: 'adapters', configuration: 'Release', name: 'Canonical-domain GameRuntime adapter' },
  { id: 34, domain: 'adapters', configuration: 'Release', name: 'Select, Eat and Attack through-chain' },
  // Delivery & External ABI (L2)
  { id: 10, domain: 'delivery', configuration: 'n/a', name: 'MPL-2.0 license' },
  { id: 37, domain: 'delivery', configuration: 'Release', name: 'RimWorld 1.7 external Worker and Companion ABI', nativeOnly: true },
];

const domainOrder = ['core', 'hosting', 'settings', 'observability', 'adapters', 'delivery'];
const gateById = new Map(gateCatalog.map((entry) => [entry.id, entry]));
const offlineIds = gateCatalog.filter((entry) => !entry.nativeOnly).map((entry) => entry.id);
const nativeInputs = ['rimworld17-dir', 'harmony17-artifact-path', 'icespar-root', 'output-root', 'framework-version'];

function exactKeys(obj, keys) {
  return obj && typeof obj === 'object' && !Array.isArray(obj) &&
    Object.keys(obj).length === keys.length && keys.every((key) => Object.hasOwn(obj, key));
}

function parseDomains(raw) {
  if (!raw) return null;
  const requested = String(raw).split(',').map((s) => s.trim().toLowerCase()).filter(Boolean);
  if (!requested.length) throw new Error('--domain requires at least one domain name.');
  const unknown = requested.filter((d) => !domainOrder.includes(d));
  if (unknown.length) throw new Error('Unknown domain(s): ' + unknown.join(', ') + '. Valid: ' + domainOrder.join(', '));
  return new Set(requested);
}

function listDomains() {
  for (const domain of domainOrder) {
    const entries = gateCatalog.filter((g) => g.domain === domain);
    console.log(`${domain} (${entries.length}):`);
    for (const g of entries) {
      console.log(`  - gate ${g.id}: ${g.name}${g.nativeOnly ? ' [native --pack-dev]' : ''}`);
    }
  }
}

async function runPool(items, concurrency, workerFn) {
  const limit = Math.max(1, Math.min(concurrency, items.length || 1));
  let cursor = 0;
  let aborted = false;
  const workers = Array.from({ length: limit }, async () => {
    while (!aborted && cursor < items.length) {
      const index = cursor++;
      try {
        await workerFn(items[index]);
      } catch (error) {
        aborted = true;
        throw error;
      }
    }
  });
  const settled = await Promise.allSettled(workers);
  const rejected = settled.find((r) => r.status === 'rejected');
  if (rejected) throw rejected.reason;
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
    const meta = gateById.get(g.id);
    if (!exactKeys(g, ['id', 'domain', 'name', 'status', 'exit', 'error_class', 'configuration', 'elapsed_ms']) ||
        g.id !== offlineIds[seen.size] || !meta || meta.name !== g.name || meta.domain !== g.domain ||
        g.configuration !== meta.configuration ||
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
    const rows = summary.groups.map((g) => '| ' + g.id + ' | ' + g.domain + ' | ' + g.name + ' | ' + g.status + ' | ' +
      (g.exit ?? '—') + ' | ' + (g.error_class ?? '—') + ' |');
    fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, [
      '### US offline verification (excludes native packaging and Gate 37)', '', 'Status: ' + receipt.status + ' (' + receipt.phase + ', exit ' + receipt.exit + ').', '',
      '| Gate | Domain | Name | Status | Exit | Class |', '|---|---|---|---|---|---|', ...rows, '',
      'Not run: ' + (receipt.notRunGateIds.join(', ') || 'none') + '. Gate 16 is historical and separate.', '',
    ].join('\n') + '\n');
  }
  appendOutput('projection-verified', 'true');
  console.log('[projection] verified closed public receipt');
}

async function verify(f) {
  if (f['list-domains']) {
    const incompatible = ['domain', 'ci-mode', 'ci-projection-dir', 'check-ci-projection', 'pack-dev',
      'zip', 'release', 'steam', 'evidence-footer', 'skip-temp-fixture-gates', ...nativeInputs].filter((key) => Boolean(f[key]));
    if (incompatible.length) {
      throw new Error('--list-domains cannot be combined with execution, projection, or packaging options: ' + incompatible.join(', '));
    }
    listDomains();
    return;
  }
  const root = path.resolve(repoRoot, f['project-root'] || '.');
  const ciMode = Boolean(f['ci-mode'] || hosted);
  const projection = f['ci-projection-dir'] && assertPlainPath(path.resolve(root, f['ci-projection-dir']));
  const native = Boolean(f['pack-dev']);
  const selectedDomains = parseDomains(f.domain);
  const concurrency = f.concurrency ? Math.max(1, Math.min(8, Number.parseInt(String(f.concurrency), 10) || 4)) : 4;

  if (selectedDomains && (ciMode || projection || native)) {
    throw new Error('--domain is for local targeted runs only; CI, CI projection and --pack-dev require the complete scope.');
  }
  if (native && (ciMode || projection || f['no-restore'])) {
    throw new Error('Native packaging and Gate 37 require local verification with restore and no CI projection.');
  }
  const releaseFlag = Boolean(f.release || f.steam);
  if (native && !f['rimworld17-dir']) throw new Error('--pack-dev requires --rimworld17-dir.');
  if (!native && (f.zip || releaseFlag || nativeInputs.some(key => f[key]))) throw new Error('Native build inputs, --release/--steam and --zip require --pack-dev.');
  if (releaseFlag && f['icespar-root']) throw new Error('Release builds require the native player window.');
  if (f['check-ci-projection']) {
    if (!projection) throw new Error('--check-ci-projection requires --ci-projection-dir.');
    checkCiProjection(root, projection);
    return;
  }
  if (f['evidence-footer'] && ciMode) throw new Error('Evidence footer is local-only.');

  const scope = native ? 'offline+native1.7'
    : selectedDomains ? 'domains:' + [...selectedDomains].join(',')
      : 'offline';
  const activeCatalog = gateCatalog.filter((g) => (!g.nativeOnly || native) && (!selectedDomains || selectedDomains.has(g.domain)));
  const gateIds = activeCatalog.map((g) => g.id);
  const orderIndex = new Map(gateIds.map((id, idx) => [id, idx]));

  assertPlainPath(path.resolve(root, f['log-directory'] || 'dist/verify'));
  const runner = new VerifyRunner({ repoRoot: root, style: 'us', ciMode, logDirectory: f['log-directory'] });
  const logs = runner.logsDir;
  const localLog = (name) => (line) => fs.appendFileSync(path.join(logs, name), line + '\n');
  const rootFile = (rel) => path.join(root, rel);
  const artifactPaths = [];
  let phase = 'setup';
  let exit = 1;
  let taskTempDir;
  const fmt = (error) => error?.stack || error?.message || String(error);
  const notRun = () => gateIds.filter((id) => !runner.groups.some((group) => group.id === id && group.status !== 'BLOCKED'));

  try {
    runner.meta = { scope, concurrency, noRestore: Boolean(f['no-restore']), historicalGate16 };
    console.log('[verify] scope=' + scope + ' concurrency=' + concurrency + (native ? '' : ' (excludes RimWorld 1.7 packaging and Gate 37)'));
    if (f['task-temp-dir'] && !f['skip-temp-fixture-gates']) {
      taskTempDir = createExclusiveLogDirectory(root, assertPlainPath(path.resolve(root, f['task-temp-dir'])));
    }
    const buildArgs = ['--no-restore', '--disable-build-servers'];
    const setup = (argv, log) => command(root, dotnet, argv, { log: localLog(log) });
    await setup(['--info'], 'dotnet-info.log');
    phase = 'gates';

    const audioName = 'UniversalSqueakerAudioBindingTests';
    const settingsName = 'UniversalSqueakerSettingsMigrationTests';
    const kernelName = 'UniversalSqueakerKernelTests';
    const hostingName = 'UniversalSqueakerHostingTests';
    const logName = 'UniversalSqueakerLogTests';
    const uiName = 'UniversalSqueakerUiLogicTests';
    const refactorName = 'UniversalSqueakerRefactorCoreTests';
    const domainAdapterName = 'UniversalSqueakerDomainAdapterTests';

    // Define executable offline tasks indexed by Gate ID.
    const toolSpec = (id, name, configuration = 'Release', flags = []) => ({
      id, kind: 'tool', name, configuration, flags,
      retryHint: 'dotnet run --project tools/' + name + ' -c ' + configuration + (flags.length ? ' -- ' + flags.join(' ') : ''),
    });
    const variantSpec = (id, family, property, target, arg) => ({
      id, kind: 'variant', name: audioName, configuration: 'Release', family, property, target, arg,
      retryHint: 'Build ' + audioName + ' with -p:' + property + '=' + target + ' and isolated output/obj; run ' + arg,
    });

    const allOfflineSpecs = [
      toolSpec(1, kernelName),
      toolSpec(17, kernelName, 'Release', ['--oneshot']),
      toolSpec(32, refactorName),
      toolSpec(38, hostingName),
      toolSpec(3, settingsName),
      toolSpec(36, settingsName, 'Release', ['--public-template']),
      toolSpec(39, settingsName, 'Release', ['--reset']),
      { ...toolSpec(4, logName, 'Release'), releaseVariant: true },
      toolSpec(5, logName, 'Dev'),
      toolSpec(12, uiName),
      toolSpec(18, audioName),
      toolSpec(20, audioName, 'Release', ['--da-select']),
      toolSpec(21, audioName, 'Release', ['--dc-select-settings']),
      variantSpec(22, 'select', 'SelectFixtureTarget', 'MissingInternal', '--da-select-missing-internal'),
      variantSpec(23, 'select', 'SelectFixtureTarget', 'MissingFeedback', '--da-select-missing-feedback'),
      toolSpec(24, audioName, 'Release', ['--db-eat']),
      variantSpec(25, 'eat', 'EatFixtureTarget', 'MissingChew', '--db-eat-missing'),
      toolSpec(26, audioName, 'Release', ['--db-result-routing']),
      toolSpec(27, audioName, 'Release', ['--dc-native']),
      toolSpec(28, audioName, 'Release', ['--dc-unselected']),
      variantSpec(29, 'dc', 'DcFixtureTarget', 'MissingWoundedAndMeleeMarker', '--dc-missing'),
      toolSpec(30, audioName, 'Release', ['--work-core']),
      variantSpec(31, 'work', 'WorkFixtureTarget', 'MissingSow', '--work-missing'),
      toolSpec(33, domainAdapterName),
      toolSpec(34, audioName, 'Release', ['--refactor-through']),
      { id: 10, kind: 'license', configuration: 'n/a', retryHint: 'node scripts/verify-license.mjs' },
    ];
    // Bidirectional registry integrity check BEFORE any domain filter: prevents silent omissions in either direction.
    if (gateById.size !== gateCatalog.length) throw new Error('Duplicate Gate ID in gateCatalog.');
    for (const domain of domainOrder) {
      if (!gateCatalog.some((g) => g.domain === domain)) throw new Error('Empty verification domain: ' + domain);
    }
    const gate37 = gateById.get(37);
    if (!gate37?.nativeOnly) throw new Error('Gate 37 must be declared nativeOnly in gateCatalog.');
    const specIds = allOfflineSpecs.map((s) => s.id);
    if (new Set(specIds).size !== specIds.length) throw new Error('Duplicate Gate ID in offlineSpecs.');
    const missingFromSpecs = offlineIds.filter((id) => !specIds.includes(id));
    const missingFromCatalog = specIds.filter((id) => !offlineIds.includes(id));
    if (missingFromSpecs.length || missingFromCatalog.length) {
      throw new Error('Registry mismatch: missingFromSpecs=[' + missingFromSpecs + '] missingFromCatalog=[' + missingFromCatalog + ']');
    }
    for (const spec of allOfflineSpecs) {
      const meta = gateById.get(spec.id);
      if (meta.configuration !== spec.configuration) {
        throw new Error('Gate ' + spec.id + ' configuration mismatch: catalog=' + meta.configuration + ' spec=' + spec.configuration);
      }
    }
    const offlineSpecs = allOfflineSpecs.filter((spec) => orderIndex.has(spec.id));
    if (!offlineSpecs.length && !native) throw new Error('Selected verification scope resolved to zero executable gates.');

    // Phase A: Pre-restore & pre-build each distinct project once (parallel across distinct projects,
    // serialized across configs of the same project to avoid obj/ lock contention).
    const buildsByProject = new Map();
    for (const spec of offlineSpecs) {
      if (spec.kind !== 'tool' && spec.kind !== 'variant') continue;
      if (!buildsByProject.has(spec.name)) buildsByProject.set(spec.name, new Set());
      if (spec.kind === 'tool') buildsByProject.get(spec.name).add(spec.configuration);
      else buildsByProject.get(spec.name).add('__restore_only__');
    }

    const buildResults = new Map(); // key = name + '/' + config -> { ok, dll?, error? }
    const restoreErrors = new Map(); // name -> error
    await runPool([...buildsByProject.entries()], concurrency, async ([name, configs]) => {
      const p = path.join(root, 'tools', name, name + '.csproj');
      const buildLog = localLog('build-' + name + '.log');
      if (!f['no-restore']) {
        try {
          await command(root, dotnet, ['restore', p, '--nologo'], { log: buildLog });
        } catch (error) {
          restoreErrors.set(name, error);
          for (const cfg of configs) if (cfg !== '__restore_only__') buildResults.set(name + '/' + cfg, { ok: false, error });
          return;
        }
      }
      const info = xml(p);
      const tfm = value(info, 'PropertyGroup', 'TargetFramework');
      const asmName = value(info, 'PropertyGroup', 'AssemblyName') || name;
      for (const cfg of configs) {
        if (cfg === '__restore_only__') continue;
        try {
          await command(root, dotnet, ['build', p, '-c', cfg, '--nologo', ...buildArgs], { log: buildLog });
          if (!tfm) throw new Error('Tool needs one explicit TargetFramework: ' + name);
          const dll = path.join(path.dirname(p), 'bin', cfg, tfm, asmName + '.dll');
          buildResults.set(name + '/' + cfg, { ok: true, dll });
        } catch (error) {
          buildResults.set(name + '/' + cfg, { ok: false, error });
        }
      }
    });

    // Phase B: Run all independent gates and isolated missing-target variants concurrently.
    const runGate = (id, retryHint, action, configuration = 'n/a') => {
      const meta = gateById.get(id);
      return runner.runCheck({
        id, domain: meta.domain, name: meta.name, retryHint, configuration, actionDescription: retryHint,
        continueAfterFailure: true,
        ready: !(tempGates.has(id) && f['skip-temp-fixture-gates']),
        async fn({ writeLog }) {
          const run = (exe, argv, env, cwd = root) => command(cwd, exe, argv, { log: writeLog, env });
          try { await action(run, writeLog); }
          catch (error) { return { exitCode: error.exitCode || 1, message: fmt(error) }; }
        },
      });
    };

    await runPool(offlineSpecs, concurrency, async (spec) => {
      if (spec.kind === 'license') {
        await runGate(spec.id, spec.retryHint, () => checkLicense(root), 'n/a');
        return;
      }
      if (spec.kind === 'tool') {
        await runGate(spec.id, spec.retryHint, async (run, log) => {
          const built = buildResults.get(spec.name + '/' + spec.configuration);
          if (!built?.ok) throw built?.error || new Error('Missing pre-build result for ' + spec.name + '/' + spec.configuration);
          log('Using pre-built binary: ' + built.dll);
          const env = tempGates.has(spec.id) && taskTempDir
            ? { ...process.env, TEMP: taskTempDir, TMP: taskTempDir, TMPDIR: taskTempDir } : undefined;
          await run(dotnet, [built.dll, ...spec.flags], env);
          if (spec.releaseVariant) {
            const out = path.join(logs, 'variants', 'log', 'us-release');
            const obj = path.join(logs, 'variants/obj', 'log', 'us-release');
            await run(dotnet, ['build', rootFile('tools/' + spec.name), '-c', 'Release', '--no-restore', '-m:1',
              '--disable-build-servers', '-p:UsReleasePackage=true',
              '-p:OutputPath=' + out + '/', '-p:IntermediateOutputPath=' + obj + '/']);
            await run(dotnet, [path.join(out, spec.name + '.dll')], env);
          }
        }, spec.configuration);
        return;
      }
      if (spec.kind === 'variant') {
        await runGate(spec.id, spec.retryHint, async (run) => {
          if (restoreErrors.has(spec.name)) throw restoreErrors.get(spec.name);
          const out = path.join(logs, 'variants', spec.family, spec.target);
          const obj = path.join(logs, 'variants/obj', spec.family, spec.target);
          await run(dotnet, ['build', rootFile('tools/' + spec.name), '-c', 'Release', '--no-restore', '-m:1',
            '--disable-build-servers', '-p:' + spec.property + '=' + spec.target,
            '-p:OutputPath=' + out + '/', '-p:IntermediateOutputPath=' + obj + '/']);
          await run(dotnet, [path.join(out, spec.name + '.dll'), spec.arg]);
        }, 'Release');
      }
    });

    runner.groups.sort((a, b) => (orderIndex.get(a.id) ?? 999) - (orderIndex.get(b.id) ?? 999));

    if (runner.failed || notRun().some(id => id !== 37)) throw new Error('Offline verification failed or was incomplete.');
    if (native) {
      phase = 'pack';
      const inputs = Object.fromEntries(nativeInputs.filter(key => f[key]).map(key => [key, f[key]]));
      const delivery = await packDev(root, { ...inputs, zip: f.zip, release: releaseFlag });
      const bootstrapDll = path.join(delivery.framework.deliveryDir, bootstrapPath);
      const record = file => artifactPaths.push(path.relative(root, file));
      for (const p of [entryPath, bootstrapPath, imagePath, manifestPath])
        record(path.join(delivery.deliveryDir, p));
      for (const p of delivery.framework.stagedFiles) record(path.join(delivery.framework.deliveryDir, p));
      for (const item of [delivery, delivery.framework]) if (item.zip) record(item.zip.zipPath);
      phase = 'gates';
      await runGate(37, 'Compile external Worker and Companion authors against staged Bootstrap and SDK for RimWorld 1.7.',
        async (run, log) => {
          const project = rootFile('tools/UniversalSqueakerExternalAuthorTests');
          const commonArgs = [
            'build', project, '-c', 'Release', '-f', 'net10.0', '--no-incremental', '--nologo', '--disable-build-servers',
            '-p:RimWorld17Dir=' + path.resolve(root, f['rimworld17-dir']),
            ...(f['harmony17-artifact-path'] ? ['-p:Harmony17ArtifactPath=' + path.resolve(root, f['harmony17-artifact-path'])] : []),
            '-p:UniversalSqueakerArtifactPath=' + bootstrapDll,
          ];
          await run(dotnet, [...commonArgs, '-p:UsExternalExample=Worker']);
          delivery.verifyConsumerInputs();
          const worker = path.join(project, 'bin/Release/net10.0/Example.Worker.dll');
          const workerImage = checkExternalAuthor(worker, 'Example.Worker');
          record(worker);
          log('Example.Worker ' + workerImage.version + ' sha256=' + workerImage.hash + ' references=' + workerImage.refs.join(', '));

          const compOut = path.join(logs, 'external', 'companion');
          const compObj = path.join(logs, 'external', 'companion-obj');
          await run(dotnet, [...commonArgs, '-p:UsExternalExample=Companion',
            '-p:OutputPath=' + compOut + '/', '-p:IntermediateOutputPath=' + compObj + '/']);
          delivery.verifyConsumerInputs();
          const companion = path.join(compOut, 'Example.Companion.dll');
          const companionImage = checkExternalAuthor(companion, 'Example.Companion');
          record(companion);
          log('Example.Companion ' + companionImage.version + ' sha256=' + companionImage.hash + ' references=' + companionImage.refs.join(', '));
        }, 'Release');
      runner.groups.sort((a, b) => (orderIndex.get(a.id) ?? 999) - (orderIndex.get(b.id) ?? 999));
      if (runner.failed || notRun().length) throw new Error('External author verification failed or was incomplete.');
    }
    phase = 'complete';
    exit = 0;
  } catch (error) {
    exit = error.exitCode || runner.groups.find((g) => g.status === 'FAIL')?.exit || 1;
    localLog('verification-error.log')(fmt(error));
    if (!ciMode) console.error(error.message + ' Logs: ' + logs);
  } finally {
    runner.groups.sort((a, b) => (orderIndex.get(a.id) ?? 999) - (orderIndex.get(b.id) ?? 999));
    runner.writeSummary({ results: runner.groups.map((g) => ({ id: g.id, domain: g.domain, name: g.name, exit: g.exit, seconds: g.elapsed_ms / 1000, log: g.log })),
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
  'log-directory', 'task-temp-dir', 'ci-projection-dir', 'domain', 'concurrency'], ['pack-dev', 'zip', 'release', 'steam', 'no-restore',
  'skip-temp-fixture-gates', 'ci-mode', 'check-ci-projection', 'evidence-footer', 'list-domains'])));
