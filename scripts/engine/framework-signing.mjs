import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createPrivateKey, createPublicKey, generateKeyPairSync, sign, verify } from 'node:crypto';
import { assertPlainPath, config, repoRoot, statOrMissing, xml } from '../us-script-support.mjs';
import { isChildPath, normalizeComparePath } from './runtime.mjs';

export const target = 'RimWorld17';
export const protocol = '1';
const roles = ['primary', 'backup'];
const fields = ['target', 'protocol', 'version', 'buildTimeUtc', 'keyId', 'sha256'];

function spki(publicKey) {
  if (publicKey.asymmetricKeyType !== 'ec' || publicKey.asymmetricKeyDetails?.namedCurve !== 'prime256v1')
    throw new Error('Framework signing requires P-256.');
  return publicKey.export({ type: 'spki', format: 'der' }).toString('base64');
}

function trust(channel, publicKeys) {
  const PrimarySpki = spki(publicKeys.primary);
  const BackupSpki = spki(publicKeys.backup);
  if (PrimarySpki === BackupSpki) throw new Error('Framework signing keys must be distinct.');
  return { publicKeys, stamps: { TrustChannel: channel, PrimarySpki, BackupSpki } };
}

// Only reviewed SPKI values are release roots. Neither a package nor an
// environment variable can confer trust. The release host never loads a private key.
export function releaseTrust() {
  const publicKeys = {};
  for (const role of roles) {
    const value = config.release.frameworkKeys?.[role];
    if (!value) throw new Error('Release blocked: both reviewed Framework public keys are required.');
    publicKeys[role] = createPublicKey({ key: Buffer.from(value, 'base64'), type: 'spki', format: 'der' });
    if (spki(publicKeys[role]) !== value) throw new Error('Invalid release public key encoding.');
  }
  return trust('release', publicKeys);
}

function externalPath(root, file) {
  if (!file || !path.isAbsolute(file)) throw new Error('An absolute external signing path is required.');
  const resolved = assertPlainPath(path.resolve(file));
  if ([root, repoRoot].some(repo => normalizeComparePath(resolved) === normalizeComparePath(repo) || isChildPath(repo, resolved)))
    throw new Error('Keep signing material outside the source and delivery trees.');
  return resolved;
}

function developmentTrust(root) {
  const local = process.platform === 'win32' ? process.env.LOCALAPPDATA : path.join(os.homedir(), '.local', 'share');
  if (!local) throw new Error('Development signing needs a local user profile.');
  const dir = externalPath(root, path.join(local, 'UniversalSqueaker', 'Signing', 'development-v1'));
  fs.mkdirSync(dir, { recursive: true, mode: 0o700 });
  const publicKeys = {};
  let primary;
  for (const role of roles) {
    const file = assertPlainPath(path.join(dir, role + '.pem'));
    if (!statOrMissing(file)) {
      const { privateKey } = generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
      fs.writeFileSync(file, privateKey.export({ type: 'pkcs8', format: 'pem' }), { flag: 'wx', mode: 0o600 });
    }
    const key = createPrivateKey(fs.readFileSync(file));
    publicKeys[role] = createPublicKey(key);
    if (role === 'primary') primary = key;
  }
  return { ...trust('development', publicKeys), primary };
}

function signingBytes(record) {
  return Buffer.from(['UniversalSqueaker.Framework/1', ...fields.map(key => record[key]), ''].join('\n'), 'utf8');
}

function seconds(date) { return date.toISOString().replace(/\.\d{3}Z$/, 'Z'); }

export function verifiedCandidate(record, version, sha256, trust) {
  const { keyId, buildTimeUtc, signature } = record;
  if (Object.keys(record).length !== fields.length + 1 ||
      record.target !== target || record.protocol !== protocol || record.version !== version ||
      !roles.includes(keyId) || record.sha256 !== sha256 || !/^[a-f0-9]{64}$/.test(sha256) ||
      !/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/.test(buildTimeUtc) ||
      !Number.isFinite(Date.parse(buildTimeUtc)) || seconds(new Date(buildTimeUtc)) !== buildTimeUtc ||
      !signature || Buffer.from(signature, 'base64').length !== 64 || Buffer.from(signature, 'base64').toString('base64') !== signature ||
      !verify('sha256', signingBytes(record), { key: trust.publicKeys[keyId], dsaEncoding: 'ieee-p1363' },
        Buffer.from(signature, 'base64'))) throw new Error('Framework signed record does not match the final image.');
  return record;
}

export function signingAuthority(root, release) {
  if (release) {
    const authority = releaseTrust();
    if (!process.env.US_RELEASE_FRAMEWORK_MANIFEST)
      throw new Error('Release blocked: provide an independently signed US_RELEASE_FRAMEWORK_MANIFEST.');
    const source = xml(externalPath(root, process.env.US_RELEASE_FRAMEWORK_MANIFEST));
    const [candidate] = source.children;
    if (source.name !== 'UsFramework' || Object.keys(source.attributes).length || source.text.trim() ||
        source.children.length !== 1 || candidate.name !== 'Candidate' || candidate.children.length || candidate.text.trim())
      throw new Error('Expected a candidate-only signed Framework manifest.');
    return { stamps: authority.stamps,
      candidate: (version, hash) => verifiedCandidate(candidate.attributes, version, hash, authority) };
  }
  const authority = developmentTrust(root);
  return {
    stamps: authority.stamps,
    candidate(version, sha256) {
      const record = { target, protocol, version, buildTimeUtc: seconds(new Date()), keyId: 'primary', sha256 };
      record.signature = sign('sha256', signingBytes(record),
        { key: authority.primary, dsaEncoding: 'ieee-p1363' }).toString('base64');
      return verifiedCandidate(record, version, sha256, authority);
    },
  };
}

export function frameworkManifest(record, official) {
  return [
    '<UsFramework>',
    ...(official ? ['  <Requirement packageId="' + config.packageId + '" target="' + target +
      '" protocol="' + protocol + '" min="0.8.3" maxExclusive="1.0.0"/>'] : []),
    '  <Candidate ' + [...fields, 'signature'].map(key => key + '="' + record[key] + '"').join(' ') + '/>',
    '</UsFramework>', '',
  ].join('\n');
}
