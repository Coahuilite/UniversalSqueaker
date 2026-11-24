import path from 'node:path';
import { evaluateMsBuildProperties, extractMetadataPair, readFileIdentity } from './engine/identity-bridge.mjs';
import { args, cli, fileExists, repoRoot } from './us-script-support.mjs';

export function compareVersions(a, b) {
  const parts = (v) => {
    if (typeof v !== 'string' || !/^\d+(?:\.\d+){1,3}$/.test(v)) throw new Error('Invalid numeric version: ' + v);
    const items = v.split('.').map(Number);
    if (items.some((item) => item > 2147483647)) throw new Error('Numeric version component out of range: ' + v);
    return items;
  };
  const left = parts(a);
  const right = parts(b);
  for (let i = 0; i < 4; i++) {
    const order = (left[i] ?? -1) - (right[i] ?? -1);
    if (order) return Math.sign(order);
  }
  return 0;
}

function productIdentity(version, prefix, apiMinimum, apiExclusiveMaximum) {
  if (!/^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/.test(version) ||
      version !== prefix || compareVersions(apiMinimum, apiExclusiveMaximum) >= 0) {
    throw new Error('US Version must be numeric and equal to VersionPrefix, with an ordered carrier range.');
  }
  return { version, apiMinimum, apiExclusiveMaximum };
}

export function buildIdentity(root, { configuration = 'Release', rimWorld17 = false } = {}) {
  const p = evaluateMsBuildProperties(path.join(root, 'Source/UniversalSqueaker/UniversalSqueaker.csproj'),
    ['Version', 'VersionPrefix', 'UsCarrierApiMinimum', 'UsCarrierApiExclusiveMaximum'],
    { Configuration: configuration, UsRimWorldTarget: rimWorld17 ? 'RimWorld17' : '' });
  return productIdentity(p.Version, p.VersionPrefix, p.UsCarrierApiMinimum, p.UsCarrierApiExclusiveMaximum);
}

export function resolveCarrier(root, selected, payload) {
  if (!selected) throw new Error('No FerriteLib carrier selected. Pass --ferritelib-artifact-path; there is deliberately no default.');
  const carrierPath = path.resolve(root, selected);
  if (!fileExists(carrierPath)) throw new Error('Selected FerriteLib artifact is missing: ' + carrierPath);
  const carrier = readFileIdentity(carrierPath);
  let identity = { apiMinimum: '0.9.0', apiExclusiveMaximum: '0.10.0' };
  let payloadIdentity;
  let rangeStamped = false;
  if (payload) {
    payloadIdentity = readFileIdentity(path.resolve(root, payload));
    const metadata = payloadIdentity.assemblyMetadata;
    const pair = (a, b) => extractMetadataPair(metadata, 'UniversalSqueaker.' + a, 'UniversalSqueaker.' + b);
    const range = pair('CarrierApiMinimum', 'CarrierApiExclusiveMaximum');
    const versions = pair('Version', 'VersionPrefix');
    const legacyVersion = payloadIdentity.assemblyVersion?.split('.').slice(0, 3).join('.');
    rangeStamped = range !== null;
    identity = productIdentity(versions ? versions.first : legacyVersion, versions ? versions.second : legacyVersion,
      range ? range.first : identity.apiMinimum, range ? range.second : identity.apiExclusiveMaximum);
  }
  const base = carrier.productVersion?.split(/[-+]/)[0];
  if (!base || compareVersions(base, identity.apiMinimum) < 0 || compareVersions(base, identity.apiExclusiveMaximum) >= 0) {
    throw new Error('Selected carrier is outside US consumer range [' + identity.apiMinimum + ',' + identity.apiExclusiveMaximum + '); no fallback is used.');
  }
  return { ...identity, carrierPath, carrier, payloadIdentity, rangeStamped };
}

cli(import.meta.url, (argv) => {
  const f = args(argv, ['project-root', 'configuration', 'ferritelib-artifact-path', 'payload-dll-path'],
    ['build-identity', 'package-identity', 'rimworld17']);
  const root = path.resolve(repoRoot, f['project-root'] || '.');
  if (f['build-identity'] && f['package-identity']) throw new Error('Choose either --build-identity or --package-identity.');
  if (f['build-identity']) {
    console.log(JSON.stringify(buildIdentity(root, { configuration: f.configuration, rimWorld17: f.rimworld17 })));
  } else {
    if (f['package-identity'] && !f['payload-dll-path']) throw new Error('--package-identity requires --payload-dll-path.');
    const { carrier, payloadIdentity, ...selection } = resolveCarrier(root, f['ferritelib-artifact-path'],
      f['package-identity'] ? f['payload-dll-path'] : undefined);
    console.log(f['package-identity'] ? JSON.stringify(selection) : selection.carrierPath);
  }
});
