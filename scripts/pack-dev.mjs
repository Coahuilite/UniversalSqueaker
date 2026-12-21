import fs from 'node:fs';
import path from 'node:path';
import { assertDistChildPath } from './engine/dist-stage.mjs';
import { checkLicense } from './verify-license.mjs';
import { createDeterministicZipFromDirectory } from './engine/archive.mjs';
import { extractUniqueMetadataValue, readFileIdentity } from './engine/identity-bridge.mjs';
import { args, assertPlainPath, cli, command, config, dotnet, files, git, hosted, repoRoot, select, statOrMissing, value, xml } from './us-script-support.mjs';
import { sha256File, toPosixRel } from './engine/runtime.mjs';

const authoring = 'UniversalSqueaker.Authoring';
export const gameVersion = '1.7';
const target = 'RimWorld17';
const framework = '.NETCoreApp,Version=v10.0';

const kernelComposition = 'UniversalSqueaker.KernelComposition';

// MethodDef signatures use ECMA-335 compressed integers and TypeDefOrRef tokens.
// The metadata bridge supplies facts only; the official pairing policy lives here.
function requireAttach(shape) {
  const methods = shape.types.filter(type => type.name === kernelComposition)
    .flatMap(type => type.methods).filter(method => method.name === 'Attach');
  if (methods.length !== 1) throw new Error('Exactly one Attach MethodDef is required.');
  const method = methods[0];
  if (!(method.attributes & 0x10) || (method.attributes & 0x07) !== 0x03) {
    throw new Error('Attach is not the exact internal static entry.');
  }
  const bytes = Buffer.from(method.signature, 'base64');
  let at = 0;
  const read = () => {
    if (at >= bytes.length) throw new Error('Truncated Attach signature.');
    return bytes[at++];
  };
  const expect = (expected) => {
    if (read() !== expected) throw new Error('Attach signature differs.');
  };
  const compressed = () => {
    const first = read();
    if ((first & 0x80) === 0) return first;
    if ((first & 0xc0) === 0x80) return ((first & 0x3f) << 8) | read();
    if ((first & 0xe0) === 0xc0) return ((first & 0x1f) << 24) | (read() << 16) | (read() << 8) | read();
    throw new Error('Invalid compressed integer in Attach signature.');
  };
  const reference = (namespace, name, assemblies) => {
    expect(0x12); // ELEMENT_TYPE_CLASS
    const coded = compressed();
    const tr = (coded & 3) === 1 && shape.typeReferences.find(row => row.row === (coded >>> 2));
    if (!tr || tr.namespace !== namespace || tr.name !== name || !assemblies.includes(tr.assembly)) {
      throw new Error('Attach external TypeRef differs: ' + namespace + '.' + name);
    }
  };
  expect(0); // default calling convention, not generic or instance
  if (compressed() !== 2) throw new Error('Attach arity differs.');
  reference('UniversalSqueaker', 'INativeKernel', [authoring]);
  const bcl = ['System.Runtime'];
  reference('System.Reflection', 'Assembly', bcl);
  expect(0x15); // GENERICINST: Action<int, string>
  reference('System', 'Action`2', bcl);
  if (compressed() !== 2) throw new Error('Attach logger arity differs.');
  expect(0x08); expect(0x0e);
  if (at !== bytes.length) throw new Error('Attach signature has trailing bytes.');
}

function readShape(file, simple, version, allowed, required, stamps) {
  const identity = readFileIdentity(file, {
    includeShape: true, shapeType: simple === 'UniversalSqueaker.Kernel' ? kernelComposition : '',
  });
  const shape = identity.peShape;
  if (!shape.hasMetadata || !['I386', 'Amd64'].includes(shape.machine)
      || !(shape.corFlags & 1) || (shape.corFlags & 2)) throw new Error('Invalid PE architecture: ' + simple);
  if (identity.simpleName !== simple || identity.assemblyVersion !== version || identity.configuration !== 'Release') throw new Error('Assembly identity mismatch: ' + simple);
  for (const ref of identity.references) {
    if (!allowed.includes(ref)) throw new Error('Unexpected AssemblyRef on ' + simple + ': ' + ref);
  }
  if (identity.framework !== framework) throw new Error('Wrong framework on ' + simple + ': ' + identity.framework);
  for (const ref of required) {
    if (!identity.references.includes(ref)) throw new Error('Missing AssemblyRef on ' + simple + ': ' + ref);
  }
  for (const [key, expected] of Object.entries(stamps)) {
    if (extractUniqueMetadataValue(identity.assemblyMetadata, 'US.' + key) !== expected) {
      throw new Error('Trust metadata mismatch on ' + simple + ': ' + key);
    }
  }
  const mods = shape.types.filter(type => type.base === 'Verse.Mod');
  const isEntry = simple === 'UniversalSqueaker';
  if (mods.length !== (isEntry ? 1 : 0) || (isEntry && mods[0].name !== 'UniversalSqueaker.UniversalSqueakerMod')) {
    throw new Error('Unexpected Mod entry: ' + simple);
  }
  if (simple === 'UniversalSqueaker.Kernel') {
    const discoveryType = shape.types.find(type => ['Verse.Mod', 'Verse.Def', 'Verse.ThingComp', 'Verse.GameComponent', 'Verse.Window'].includes(type.base));
    if (discoveryType) throw new Error('Discovery type leaked into Kernel: ' + discoveryType.name);
    requireAttach(shape);
  }
  return { hash: sha256File(file), mvid: identity.mvid, refs: identity.references };
}

const requiredRange = [
  '  <acceptedMin>0.8.0</acceptedMin>',
  '  <acceptedMaxExclusive>1.0.0</acceptedMaxExclusive>',
];

function kernelManifest(official, epoch, release, kernel) {
  return [
    '<UsKernelManifest>',
    ...(official ? ['  <packageId>' + config.packageId + '</packageId>'] : []),
    '  <providerKind>' + (official ? 'OfficialStandalone' : 'EmbeddedCarrier') + '</providerKind>',
    '  <locatorProtocol>1</locatorProtocol>',
    '  <rimWorldVersion>' + gameVersion + '</rimWorldVersion>',
    '  <targetFramework>net10.0</targetFramework>',
    '  <apiEpoch>' + epoch + '</apiEpoch>',
    '  <kernelVersion>' + release + '</kernelVersion>',
    '  <kernelFile>UniversalSqueaker.Kernel.dll</kernelFile>',
    '  <kernelSha256>' + kernel.hash + '</kernelSha256>',
    ...(official ? [] : requiredRange),
    '</UsKernelManifest>', '',
  ].join('\n');
}

const options = ['project-root', 'output-root', 'rimworld17-dir', 'harmony17-artifact-path', 'icespar-root'];

export async function packDev(root, f) {
  for (const key of Object.keys(f)) {
    if (!options.includes(key) && key !== 'zip' && key !== 'steam') throw new Error('Unsupported pack-dev option: --' + key);
  }
  const steam = f.steam;
  if (!f['rimworld17-dir']) throw new Error('Specify --rimworld17-dir for RimWorld 1.7 / net10.0.');
  const sdk = f['icespar-root'] && assertPlainPath(path.resolve(root, f['icespar-root']));
  const out = assertPlainPath(assertDistChildPath(root, path.resolve(root, f['output-root'] || (steam ? 'dist/delivery' : 'dist/dev'))));
  if (statOrMissing(out)) throw new Error('Choose a fresh output root inside dist/. Existing deliveries are never replaced.');
  const props = xml(assertPlainPath(path.join(root, 'Directory.Build.props')));
  const version = value(props, 'PropertyGroup', 'UsVersion');
  const epoch = value(props, 'PropertyGroup', 'UsApiEpoch');
  const release = version + '.0';
  const about = xml(assertPlainPath(path.join(root, 'About/About.xml')));
  if (epoch !== '0.8' || value(props, 'PropertyGroup', 'UsAuthoringAssembly') !== authoring || !/^\d+\.\d+\.\d+$/.test(version)
      || about.name !== 'ModMetaData' || value(about, 'modVersion') !== version || value(about, 'packageId') !== config.packageId
      || select(about, 'supportedVersions').length !== 1 || value(about, 'supportedVersions', 'li') !== gameVersion) {
    throw new Error('Expected matching product metadata, Authoring 0.8 and only RimWorld 1.7.');
  }
  checkLicense(root);
  const content = git(root, ['ls-files', '-z', '--', gameVersion, 'Common']).split('\0').filter(Boolean);
  for (const relative of content) {
    const valid = relative.startsWith(gameVersion + '/')
      ? /^(Defs|Patches)\/.+\.xml$/.test(relative.slice(gameVersion.length + 1))
      : /^Common\/(?:Languages\/.+\.xml|Textures\/.+\.png)$/.test(relative);
    if (!valid) throw new Error('Unexpected package content: ' + relative);
  }
  const commit = git(root, ['rev-parse', '--short', 'HEAD']) +
    (git(root, ['status', '--porcelain', '--untracked-files=normal']) ? '-dirty' : '');
  if (steam && (sdk || commit.endsWith('-dirty'))) throw new Error('Steam requires a clean native build.');
  const stage = path.join(out, 'UniversalSqueaker');
  const payload = path.join(out, 'UniversalSqueaker.Framework');
  fs.mkdirSync(path.dirname(out), { recursive: true });
  fs.mkdirSync(out);
  const copy = (source, destination) => {
    fs.mkdirSync(path.dirname(destination), { recursive: true });
    fs.copyFileSync(assertPlainPath(source), destination, fs.constants.COPYFILE_EXCL);
  };
  for (const relative of ['LICENSE', 'About/About.xml', 'About/Preview.png', 'About/ModIcon.png', ...content]) copy(path.join(root, relative), path.join(stage, relative));

  if (sdk) {
    const adapter = path.join(root, 'Source', 'UniversalSqueaker.UI.Icespar');
    for (const relative of ['Defs/US_SettingsStyles.xml', 'Layouts/US_Settings.xml', 'Icespar.Validation.json']) {
      copy(path.join(adapter, relative), path.join(stage, gameVersion, relative));
    }
  }

  const log = hosted ? () => {} : console.log;
  const build = (project, properties) => command(root, dotnet, [
    'build', path.join(root, 'Source', project), '-c', 'Release', '--disable-build-servers', ...properties,
  ], { log });
  const properties = ['-p:UsRimWorldTarget=' + target, '-p:RimWorld17Dir=' + path.resolve(root, f['rimworld17-dir'])];
  if (f['harmony17-artifact-path']) properties.push('-p:Harmony17ArtifactPath=' + path.resolve(root, f['harmony17-artifact-path']));
  if (process.env.NUGET_PACKAGES) properties.push('-p:RestoreSources=' + process.env.NUGET_PACKAGES);
  const bcl = ['System.Runtime', 'System.Collections', 'System.Linq', 'System.Xml.ReaderWriter', 'System.Memory', 'System.Security.Cryptography',
    'System.Threading', 'System.Runtime.Loader', 'System.Text.RegularExpressions', 'System.Linq.Expressions', 'System.Xml.XDocument',
    'System.Threading.Thread', 'System.Reflection.Primitives', 'System.Reflection.Emit.ILGeneration'];
  const native = ['Assembly-CSharp', 'UnityStubs', 'RimWorld', 'Waylith'];
  const game = [...bcl, ...native];
  const checked = [];
  const shared = new Set([authoring, 'UniversalSqueaker.Hosting', 'UniversalSqueaker.Kernel']);
  const builtImage = (slot, simple) => path.join(root, 'dist/build', slot, 'Release', target, simple + '.dll');
  const stageImage = (slot, simple, folder, allowed, { required = [], version = release, stamps = {} } = {}) => {
    const relative = path.join(gameVersion, folder, simple + '.dll');
    const file = path.join(stage, relative);
    copy(builtImage(slot, simple), file);
    const image = readShape(file, simple, version, [...allowed, ...required], required, stamps);
    checked.push({ file, ...image });
    if (shared.has(simple)) {
      const embedded = path.join(payload, relative);
      copy(file, embedded);
      checked.push({ file: embedded, ...image });
    }
    log(simple + ': ' + image.refs.join(', '));
    return image;
  };

  // Keep the domain independently compilable against the BCL. Ship its code only in Kernel.
  await build('UniversalSqueaker.Core', properties);
  readShape(builtImage('core', 'UniversalSqueaker.Core'), 'UniversalSqueaker.Core', release, bcl, [], {});
  await build('UniversalSqueaker.Kernel', [...properties, '-p:UsReleasePackage=' + Boolean(steam)]);
  const author = stageImage('authoring', authoring, 'Assemblies', game, { version: epoch + '.0.0' });
  const kernel = stageImage('kernel', 'UniversalSqueaker.Kernel', 'UsKernel', game,
    { required: [authoring, '0Harmony'] });
  const trust = { TrustedRelease: release };
  for (const [key, image] of Object.entries({ Kernel: kernel, Authoring: author })) {
    trust['Trusted' + key] = image.hash;
    trust['Trusted' + key + 'Mvid'] = image.mvid;
  }
  const stamped = stamps => Object.entries(stamps).map(([key, value]) => '-p:Us' + key + '=' + value);
  const reuse = [...properties, '-p:BuildProjectReferences=false'];
  await build('UniversalSqueaker.Hosting', [...reuse, ...stamped(trust)]);
  const metadata = [...game, 'System.Reflection.Metadata', 'System.Collections.Immutable'];
  stageImage('hosting', 'UniversalSqueaker.Hosting', 'Assemblies', metadata,
    { version: '1.0.0.0', stamps: { ...trust, ApiEpoch: epoch } });

  // Validate one SDK pair for compilation. Pin only the US-owned adapter in the Mod.
  const uiTrust = {};
  if (sdk) {
    const provider = (simple) => {
      const file = assertPlainPath(path.join(sdk, gameVersion, 'Assemblies', simple + '.dll'));
      const id = readFileIdentity(file);
      if (id.simpleName !== simple || id.framework !== framework || id.configuration !== 'Release') {
        throw new Error('Expected an Icespar 1.7 Release reference: ' + simple);
      }
      return id;
    };
    const api = provider('Icespar.Core');
    const host = provider('Icespar.RimWorld');
    if (api.productVersion !== host.productVersion || api.assemblyVersion !== host.assemblyVersion) {
      throw new Error('Icespar provider DLLs must come from the same build.');
    }
    // Build the management API before compiling its optional consumer. Only metadata changes
    // on the final pass: the official Mod pins the actual adapter, never the external SDK.
    await build('UniversalSqueaker.RimWorld.Entry', reuse);
    await build('UniversalSqueaker.UI.Icespar', [...reuse, '-p:IcesparSdkRoot=' + sdk]);
    const ui = stageImage('ui', 'UniversalSqueaker.UI.Icespar', 'UsUI',
      [...game, 'System.Collections.Immutable', 'System.Numerics.Vectors'],
      { required: [authoring, 'UniversalSqueaker', api.simpleName, host.simpleName] });
    uiTrust.TrustedUi = ui.hash;
    uiTrust.TrustedUiMvid = ui.mvid;
  }
  await build('UniversalSqueaker.RimWorld.Entry', [...reuse, ...stamped(uiTrust)]);
  stageImage('entry', 'UniversalSqueaker', 'Assemblies',
    [...metadata, '0Harmony'],
    { required: [authoring, 'UniversalSqueaker.Hosting'], stamps: uiTrust });

  for (const item of checked) {
    if (sha256File(item.file) !== item.hash) throw new Error('Delivered image differs from the checked PE: ' + item.file);
  }
  for (const dir of [stage, payload]) {
    fs.writeFileSync(path.join(dir, gameVersion, 'UsKernel/UsKernelManifest.xml'),
      kernelManifest(dir === stage, epoch, release, kernel), { flag: 'wx' });
  }
  // The manager can use an embedded carrier without offering its own Kernel.
  fs.writeFileSync(path.join(stage, gameVersion, 'UsKernel/UsKernelRequirement.xml'), [
    '<UsKernelRequirement>',
    '  <packageId>' + config.packageId + '</packageId>',
    '  <apiEpoch>' + epoch + '</apiEpoch>',
    ...requiredRange,
    '</UsKernelRequirement>', '',
  ].join('\n'), { flag: 'wx' });
  const label = channel => [
    'UniversalSqueaker ' + version, 'build=' + channel, 'commit=' + commit,
    'source https://github.com/' + config.repository, '',
  ].join('\n');
  if (steam) {
    if (git(root, ['rev-parse', '--short', 'HEAD']) !== commit ||
        git(root, ['status', '--porcelain', '--untracked-files=normal'])) {
      throw new Error('Source changed during the Steam build.');
    }
    const steamMod = path.join(out, 'steam', 'UniversalSqueaker');
    fs.cpSync(stage, steamMod, { recursive: true, force: false, errorOnExist: true });
    fs.writeFileSync(path.join(steamMod, 'version.txt'), label('steam'), { flag: 'wx' });
    console.log('[pack-steam] Staged player Mod' + (hosted ? '' : ' -> ' + steamMod));
  }
  fs.writeFileSync(path.join(stage, 'version.txt'),
    label(steam ? 'github' : sdk ? 'development-icespar' : 'development-native'), { flag: 'wx' });
  const timestamp = f.zip && git(root, ['log', '-1', '--format=%aI']);
  const delivery = deliveryDir => {
    const name = path.basename(deliveryDir);
    const stagedFiles = [...files(deliveryDir)].map(file => toPosixRel(deliveryDir, file)).sort();
    const zip = f.zip ? createDeterministicZipFromDirectory({
      sourceDir: deliveryDir, zipPath: path.join(out, name + '.zip'), topLevelFolder: name, utcTimestamp: timestamp,
    }) : null;
    return { deliveryDir, stagedFiles, zip };
  };
  return { ...delivery(stage), framework: delivery(payload) };
}

cli(import.meta.url, async (argv) => {
  const f = args(argv, options, ['zip', 'steam']);
  const result = await packDev(path.resolve(repoRoot, f['project-root'] || '.'), f);
  for (const item of [result, result.framework]) {
    console.log('[pack-dev] staged ' + item.stagedFiles.length + ' files' + (item.zip ? ' and ZIP' : '') +
      (hosted ? '' : ' -> ' + item.deliveryDir));
  }
});
