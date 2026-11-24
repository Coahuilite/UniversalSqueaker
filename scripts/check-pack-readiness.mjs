import fs from 'node:fs';
import path from 'node:path';
import { buildIdentity, compareVersions, resolveCarrier } from './resolve-carrier.mjs';
import { payloadPath } from './stage-package.mjs';
import { args, cli, command, config, fileExists, files, repoRoot, scriptsDir, select, value, xml } from './us-script-support.mjs';

cli(import.meta.url, async (argv) => {
  const f = args(argv, ['project-root', 'ferritelib-artifact-path', 'payload-dll-path'], ['skip-verify', 'rimworld17', 'require-release-metadata']);
  const root = path.resolve(repoRoot, f['project-root'] || '.');
  const skip = f['skip-verify'];
  const rw17 = f.rimworld17;
  if (rw17 && !skip) throw new Error('The current full verifier is RW1.6; use --skip-verify for RW1.7.');
  const payload = path.resolve(root, f['payload-dll-path'] || payloadPath(root, 'Release', rw17 ? '1.7' : '1.6'));
  const present = fileExists(payload);
  const selected = resolveCarrier(root, f['ferritelib-artifact-path'], present ? payload : undefined);
  const identity = skip ? selected : buildIdentity(root);
  const about = xml(path.join(root, 'About/About.xml'));
  const modVersion = value(about, 'modVersion');
  const carrierId = 'coahuilite.ferritelib';
  const hasId = (...p) => select(about, ...p).some((e) => e.text.trim() === carrierId);
  let failures = 0;
  const check = (name, ok) => { console.log((ok ? '[ok] ' : '[FAIL] ') + name); if (!ok) failures++; };
  check('US Version and About.xml modVersion agree', Boolean(identity.version) && modVersion === identity.version);
  check('US package identity', about.name === 'ModMetaData' && value(about, 'packageId') === config.packageId);
  check('FerriteLib prerequisite and load order', hasId('modDependencies', 'li', 'packageId') && hasId('loadAfter', 'li'));
  check('Repository MPL-2.0 license', fileExists(path.join(root, 'LICENSE')) &&
    /Mozilla Public License Version 2\.0/.test(fs.readFileSync(path.join(root, 'LICENSE'), 'utf8')));
  if (f['require-release-metadata']) {
    const desc = value(about, 'description');
    check('Non-placeholder release description', desc && !/placeholder|TODO/i.test(desc));
    check('No dev suffix in About.xml modVersion', !/-dev/i.test(modVersion));
    const bootstrap = fs.readFileSync(path.join(root, 'Source/UniversalSqueaker/Game/GameBootstrap.cs'), 'utf8');
    const range = selected.rangeStamped
      ? /FerriteLibVersion\.Require\(UsBuildIdentity\.CarrierApiMinimum, UsBuildIdentity\.CarrierApiExclusiveMaximum,/
      : /FerriteLibVersion\.Require\(new Version\(0, 9, 0\), new Version\(0, 10, 0\)/;
    check('GameBootstrap enforces the configured carrier API range', present && range.test(bootstrap) &&
      compareVersions(selected.apiMinimum, identity.apiMinimum) === 0 &&
      compareVersions(selected.apiExclusiveMaximum, identity.apiExclusiveMaximum) === 0);
  }
  check('UniversalSqueaker.dll exists', present);
  check('No embedded FerriteLib carrier', !fileExists(path.join(path.dirname(payload), 'FerriteLib.UiKit.dll')));
  check('No Extras, built-in Sounds or Workshop publication identity',
    !['Extras', '1.6/Sounds', ...(rw17 ? ['1.7/Sounds'] : []), 'About/PublishedFileId.txt'].some((p) => fs.existsSync(path.join(root, p))));
  const quick = /[A-Za-z]:\\|\\\\|api[_-]?key|secret|password|PublishedFileId|\btoken\b/i;
  check('Packaged text roots pass privacy quick scan', !['About', '1.6', ...(rw17 && fs.existsSync(path.join(root, '1.7')) ? ['1.7'] : [])]
    .flatMap((p) => [...files(path.join(root, p))]).filter((p) => /\.(xml|txt|json|ya?ml)$/i.test(p))
    .some((p) => quick.test(fs.readFileSync(p, 'utf8'))));
  check('No SqueakyRatkin type references in Source', ![...files(path.join(root, 'Source'))].filter((p) => p.endsWith('.cs'))
    .some((p) => fs.readFileSync(p, 'utf8').includes('SqueakyRatkin')));
  if (!skip) {
    await command(root, process.execPath, [path.join(scriptsDir, 'verify-local.mjs'), '--project-root', root,
      '--ferritelib-artifact-path', selected.carrierPath], { log: console.log });
  }
  if (failures) throw new Error('Pack readiness failed (' + failures + ' checks).');
  console.log('[pack-readiness] all checks passed.');
});
