import fs from 'node:fs';
import path from 'node:path';
import { assertDistChildPath } from './engine/dist-stage.mjs';
import { checkLicense } from './verify-license.mjs';
import { createDeterministicZipFromDirectory, readAndValidateZipBuffer } from './engine/archive.mjs';
import { extractUniqueMetadataValue, readFileIdentity } from './engine/identity-bridge.mjs';
import { args, assertPlainPath, cli, command, config, dotnet, files, git, hosted, repoRoot, select, statOrMissing, value, xml } from './us-script-support.mjs';
import { sha256Buffer, sha256File, toPosixRel } from './engine/runtime.mjs';

export const target = 'RimWorld17';
export const protocol = '1';
const candidateFields = ['target', 'protocol', 'version', 'buildTimeUtc', 'sha256'];
const utcSeconds = date => date.toISOString().replace(/\.\d{3}Z$/, 'Z');

export function verifiedCandidate(record, version, sha256) {
  const { buildTimeUtc } = record;
  if (Object.keys(record).length !== candidateFields.length ||
      record.target !== target || record.protocol !== protocol || record.version !== version ||
      record.sha256 !== sha256 || !/^[a-f0-9]{64}$/.test(sha256) ||
      !/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/.test(buildTimeUtc) ||
      !Number.isFinite(Date.parse(buildTimeUtc)) || utcSeconds(new Date(buildTimeUtc)) !== buildTimeUtc) {
    throw new Error('Framework manifest candidate does not match the final image.');
  }
  return record;
}

export function frameworkManifest(record, official) {
  return [
    '<UsFramework>',
    ...(official ? ['  <Requirement packageId="' + config.packageId + '" target="' + target +
      '" protocol="' + protocol + '" min="0.8.3" maxExclusive="1.0.0"/>'] : []),
    '  <Candidate ' + candidateFields.map(key => key + '="' + record[key] + '"').join(' ') + '/>',
    '</UsFramework>', '',
  ].join('\n');
}

export const bootstrap = 'UniversalSqueaker.Bootstrap';
export const frameworkImage = 'UniversalSqueaker.Framework';
export const frozenBootstrapSha256 = '6e88a1ca259543d422b9767e4d39cd3e71b09d803410996ff6d4fbd5ba8fe4bc';
const bootstrapVersion = '1.0.0.0';
export const gameVersion = '1.7';
export const manifestPath = gameVersion + '/UsFramework/Manifest.xml';
export const bootstrapPath = gameVersion + '/Assemblies/' + bootstrap + '.dll';
export const imagePath = gameVersion + '/UsFramework/' + frameworkImage + '.dll';
export const entryPath = gameVersion + '/Assemblies/UniversalSqueaker.dll';
const framework = '.NETCoreApp,Version=v10.0';
const frameworkEntry = 'UniversalSqueaker.FrameworkEntry';
const bcl = ['System.Runtime', 'System.Collections', 'System.Linq', 'System.Xml.ReaderWriter', 'System.Memory', 'System.Security.Cryptography',
  'System.Threading', 'System.Runtime.Loader', 'System.Text.RegularExpressions', 'System.Linq.Expressions', 'System.Xml.XDocument',
  'System.Threading.Thread', 'System.Reflection.Primitives', 'System.Reflection.Emit.ILGeneration'];
const game = [...bcl, 'Assembly-CSharp', 'UnityStubs', 'RimWorld', 'Waylith'];
const metadata = [...game, 'System.Reflection.Metadata', 'System.Collections.Immutable'];
const serviceRefs = [...game, 'System.Text.Json'];
const entryRefs = [...metadata, 'System.Text.Json', '0Harmony'];
const entry = 'UniversalSqueaker';
const adapter = 'UniversalSqueaker.UI.Icespar';
const worker = 'Example.Worker';
const companion = 'Example.Companion';

// PatchAll discovers these in the elected assembly. Management patches belong to the product.
const servicePatches = [
  'WorldSelection', 'WorldSelectionFeedback', 'WorldObjectRemoval', 'RetiredSessionMarker',
  'NativeGameLoaded', 'NativeGameStarted', 'NativeObjectMaintenance', 'NativeSessionEnd', 'NativeWorldCleared',
  'Patch_Verb_Attack', 'Patch_Melee_Attack', 'Patch_Melee_Attack_Executed', 'Patch_Selector_Select',
  'Patch_Selector_Feedback', 'Patch_Pawn_PostApplyDamage', 'Patch_Pawn_Kill', 'Patch_Pawn_EquipmentAdded',
  'Patch_DraftGizmo_Toggle', 'Patch_Pawn_DeSpawn_PeriodicPopulation', 'Patch_Map_Deinit_PeriodicPopulation',
  'Patch_MentalBreak', 'Patch_Ingestion_Setup', 'Patch_Ingestion_Cleanup', 'Patch_Ingestion_Chew',
  'Patch_Ingestion_Result', 'UsLateSustainedSamplePatch', 'UsSampleVolumePatch', 'UsSampleDistancePatch',
  'UsSampleCleanupPatch', 'UsSustainerCapturePatch', 'UsSustainerAuxiliaryPatch', 'UsSustainerCleanupPatch',
];
const productPatches = [
  'Patch_USMainMenuEntry', 'Patch_USOptionsEntry', 'Patch_RedirectModSettingsWindow',
  'Patch_BasicSettingsShellClose', 'Patch_DebugTabMenu_Actions', 'Patch_Root_SettingsMaintenance',
];
const productTypes = [
  'GameSettings', 'GameSettingsPersistence', 'GameSettingsMaintenance', 'BehaviorPresetImporter',
  'OfficialProduct', 'SettingsWindow', 'SettingsWindowOwner', 'NativeSettingsPage', 'AboutWindow',
  'SqueakAudioPoolNotificationService', 'Sdk.UsClient',
];
const serviceTypes = ['FrameworkEntry', 'SqueakerRuntime', 'GameBootstrap', 'UsInstanceOutput', 'KernelComposition'];

function checkRole(simple, shape) {
  const exact = (kind, actual, expected) => {
    if (JSON.stringify([...actual].sort()) !== JSON.stringify([...expected].sort()))
      throw new Error(simple + ' ' + kind + ': expected [' + expected + '], found [' + actual + '].');
  };
  exact('resources', shape.resources, simple === entry ? ['UniversalSqueaker.Themes.Palettes.xml']
    : simple === adapter ? ['UniversalSqueaker.svg', 'Horizon.png'] : []);
  exact('friends', shape.friends, simple === entry ? [adapter] : simple === bootstrap ? [frameworkImage] : []);
  const shells = [
    'UsVoicePackDef', 'UsActionDef', 'UsNotificationDef', 'UsBehaviorSourceDef', 'UsProviderDef',
    'UsBehaviorPresetDef', 'CompSqueaker', 'CompProperties_Squeaker',
  ];
  const discovery = shape.types.filter(t => ['Verse.Def', 'Verse.ThingComp', 'Verse.GameComponent',
    'Verse.CompProperties', 'Verse.Window'].includes(t.base));
  const nativeTypes = simple === bootstrap ? shells : simple === entry ? ['SettingsWindow', 'AboutWindow'] : [];
  exact('native types', discovery.map(t => t.name), nativeTypes.map(name => entry + '.' + name));
  const allowed = simple === frameworkImage ? servicePatches : simple === entry ? productPatches : [];
  exact('patch types', shape.patchTypes, allowed.map(name => entry + '.' + name));
  const disallowed = new Set([
    'Authoring.ControlledExampleProvider',
    ...(simple === entry ? [] : productTypes),
    ...(simple === frameworkImage ? [] : serviceTypes),
  ].map(name => entry + '.' + name));
  for (const type of shape.types) {
    if (disallowed.has(type.name) || (simple === bootstrap && type.name.startsWith('UniversalSqueaker.Sdk.')))
      throw new Error('Type in wrong assembly ' + simple + ': ' + type.name);
  }
  if (simple === frameworkImage || simple === bootstrap) {
    const view = shape.typeReferences.find(t => ['Verse', 'RimWorld'].includes(t.namespace) &&
      ['Window', 'WindowStack', 'Widgets', 'DebugTabMenu_Actions', 'Dialog_Options', 'MainMenuDrawer',
        'Dialog_ModSettings', 'ModSettings', 'Scribe_Values', 'Scribe_Collections'].includes(t.name));
    if (view) throw new Error('Product reference in ' + simple + ': ' + view.namespace + '.' + view.name);
    // Bootstrap reports admission failures. Framework never owns a player-facing notice.
    const member = shape.memberReferences.find(m => m === 'Verse.Find::get_WindowStack' ||
      (simple === frameworkImage && m === 'Verse.Messages::Message'));
    if (member) throw new Error('Product call in ' + simple + ': ' + member);
  }
}

// MethodDef signatures use ECMA-335 compressed integers and TypeDefOrRef tokens.
// The metadata bridge supplies facts only; require the exact Bootstrap contract.
function requireBind(shape) {
  const methods = shape.types.filter(type => type.name === frameworkEntry)
    .flatMap(type => type.methods).filter(method => method.name === 'Bind');
  if (methods.length !== 1) throw new Error('Exactly one Bind MethodDef is required.');
  const method = methods[0];
  if (!(method.attributes & 0x10) || (method.attributes & 0x07) !== 0x03) {
    throw new Error('Bind is not the exact internal static entry.');
  }
  const bytes = Buffer.from(method.signature, 'base64');
  let at = 0;
  const read = () => {
    if (at >= bytes.length) throw new Error('Truncated Bind signature.');
    return bytes[at++];
  };
  const expect = (expected) => {
    if (read() !== expected) throw new Error('Bind signature differs.');
  };
  const compressed = () => {
    const first = read();
    if ((first & 0x80) === 0) return first;
    if ((first & 0xc0) === 0x80) return ((first & 0x3f) << 8) | read();
    if ((first & 0xe0) === 0xc0) return ((first & 0x1f) << 24) | (read() << 16) | (read() << 8) | read();
    throw new Error('Invalid compressed integer in Bind signature.');
  };
  const reference = (namespace, name, assemblies) => {
    expect(0x12); // ELEMENT_TYPE_CLASS
    const coded = compressed();
    const tr = (coded & 3) === 1 && shape.typeReferences.find(row => row.row === (coded >>> 2));
    if (!tr || tr.namespace !== namespace || tr.name !== name || !assemblies.includes(tr.assembly)) {
      throw new Error('Bind external TypeRef differs: ' + namespace + '.' + name);
    }
  };
  expect(0); // default calling convention, not generic or instance
  if (compressed() !== 1) throw new Error('Bind arity differs.');
  reference('UniversalSqueaker.Hosting', 'IFrameworkService', [bootstrap]);
  reference('UniversalSqueaker.Hosting', 'IBootstrapContext', [bootstrap]);
  if (at !== bytes.length) throw new Error('Bind signature has trailing bytes.');
}

function requireHostModCtor(shape, modName) {
  const type = shape.types.find(t => t.name === modName);
  if (!type) throw new Error('Missing Mod type metadata: ' + modName);
  if ((type.attributes & 0x80) !== 0 || type.genericParameters !== 0) {
    throw new Error('Mod host entry must be non-abstract and non-generic: ' + modName);
  }
  const hasPublicModContentPackCtor = type.methods.some(method => {
    if (method.name !== '.ctor') return false;
    if ((method.attributes & 0x07) !== 0x06 || (method.attributes & 0x10) !== 0) return false; // public instance
    const bytes = Buffer.from(method.signature, 'base64');
    if (bytes.length < 5 || bytes[0] !== 0x20 || bytes[1] !== 1 || bytes[2] !== 0x01 || bytes[3] !== 0x12) return false;
    let at = 4;
    const first = bytes[at++];
    let coded;
    if ((first & 0x80) === 0) coded = first;
    else if ((first & 0xc0) === 0x80 && at < bytes.length) coded = ((first & 0x3f) << 8) | bytes[at++];
    else if ((first & 0xe0) === 0xc0 && at + 2 < bytes.length) coded = ((first & 0x1f) << 24) | (bytes[at++] << 16) | (bytes[at++] << 8) | bytes[at++];
    else return false;
    if (at !== bytes.length || (coded & 3) !== 1) return false;
    const tr = shape.typeReferences.find(row => row.row === (coded >>> 2));
    return Boolean(tr && tr.namespace === 'Verse' && tr.name === 'ModContentPack' && tr.assembly === 'Assembly-CSharp');
  });
  if (!hasPublicModContentPackCtor) {
    throw new Error('Mod host entry lacks public .ctor(Verse.ModContentPack) required by BootstrapContext.HasHostEntry: ' + modName);
  }
}

function readShape(file, simple, version, allowed, required, stamps) {
  const hash = sha256File(file);
  const expectedMod = simple === entry ? 'UniversalSqueaker.UniversalSqueakerMod'
    : simple === worker ? 'Example.Worker.WorkerMod'
      : simple === companion ? 'Example.Companion.CompanionMod' : null;
  const identity = readFileIdentity(file, {
    includeShape: true, shapeType: simple === frameworkImage ? frameworkEntry : (expectedMod || ''),
  });
  const shape = identity.peShape;
  if (!shape.hasMetadata || !['I386', 'Amd64'].includes(shape.machine)
      || !(shape.corFlags & 1) || (shape.corFlags & 2)) throw new Error('Invalid PE architecture: ' + simple);
  if (identity.simpleName !== simple || (version != null && identity.assemblyVersion !== version) ||
      identity.configuration !== 'Release') throw new Error('Assembly identity mismatch: ' + simple);
  for (const ref of identity.references) {
    if (!allowed.includes(ref) && !required.includes(ref)) throw new Error('Unexpected AssemblyRef on ' + simple + ': ' + ref);
  }
  if (identity.framework !== framework) throw new Error('Wrong framework on ' + simple + ': ' + identity.framework);
  for (const ref of required) {
    if (!identity.references.includes(ref)) throw new Error('Missing AssemblyRef on ' + simple + ': ' + ref);
  }
  if (required.includes(bootstrap)) {
    const refs = shape.assemblyReferences.filter(ref => ref.name === bootstrap);
    if (refs.length !== 1 || refs[0].version !== bootstrapVersion)
      throw new Error('Bootstrap reference identity mismatch on ' + simple);
  }
  for (const [key, expected] of Object.entries(stamps)) {
    if (extractUniqueMetadataValue(identity.assemblyMetadata, 'US.' + key) !== expected) {
      throw new Error('Trust metadata mismatch on ' + simple + ': ' + key);
    }
  }
  const mods = shape.types.filter(type => type.base === 'Verse.Mod');
  if (mods.length !== (expectedMod ? 1 : 0) || (expectedMod && mods[0].name !== expectedMod)) {
    throw new Error('Unexpected Mod entry: ' + simple);
  }
  if (expectedMod) {
    requireHostModCtor(shape, expectedMod);
    const client = shape.types.find(t => t.name === 'UniversalSqueaker.Sdk.UsClient');
    const resolves = client ? client.methods.filter(m => m.name === 'Resolve') : [];
    if (resolves.length !== 1 || !(resolves[0].implAttributes & 0x0008)) {
      throw new Error('UsClient.Resolve must carry MethodImplAttributes.NoInlining in ' + simple);
    }
  }
  if ([bootstrap, frameworkImage, entry, adapter].includes(simple)) checkRole(simple, shape);
  if (simple === frameworkImage) requireBind(shape);
  if (sha256File(file) !== hash) throw new Error('Image changed while reading metadata: ' + simple);
  return { hash, mvid: identity.mvid, refs: identity.references, version: identity.assemblyVersion,
    informationalVersion: identity.informationalVersion };
}

export function checkExternalAuthor(file, expectedName = worker) {
  return readShape(file, expectedName, null, serviceRefs, [bootstrap, '0Harmony'], {});
}

function checkRevision(product, version, commit) {
  if (product.informationalVersion !== version + '+' + commit)
    throw new Error('Release entry does not identify the reviewed product revision.');
}

export function checkReleaseImages(dir, version, frameworkVersion, commit) {
  const boot = readShape(path.join(dir, bootstrapPath), bootstrap, bootstrapVersion, metadata, [], {});
  if (boot.hash !== frozenBootstrapSha256)
    throw new Error('Frozen Bootstrap 1.0.0.0 SHA-256 mismatch: expected ' + frozenBootstrapSha256 + ', got ' + boot.hash);
  const product = readShape(path.join(dir, entryPath), entry, version + '.0', entryRefs, [bootstrap], {});
  checkRevision(product, version, commit);
  const image = readShape(path.join(dir, imagePath), frameworkImage, frameworkVersion + '.0', serviceRefs, [bootstrap, '0Harmony'], {});
  return { bootstrap: boot, entry: product, framework: image };
}

const options = ['project-root', 'output-root', 'rimworld17-dir', 'harmony17-artifact-path', 'icespar-root', 'framework-version'];

export function packageVersions(root, override) {
  const props = xml(assertPlainPath(path.join(root, 'Directory.Build.props')));
  const version = value(props, 'PropertyGroup', 'UsVersion');
  const configured = value(props, 'PropertyGroup', 'UsFrameworkVersion');
  const frameworkVersion = override ?? (configured === '$(UsVersion)' ? version : configured);
  const valid = v => /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/.test(v) &&
    v.split('.').every(part => Number(part) <= 65534);
  const about = xml(assertPlainPath(path.join(root, 'About/About.xml')));
  if (!valid(version) || !valid(frameworkVersion) || value(props, 'PropertyGroup', 'UsBootstrapProtocol') !== protocol ||
      about.name !== 'ModMetaData' || value(about, 'modVersion') !== version || value(about, 'packageId') !== config.packageId ||
      select(about, 'supportedVersions').length !== 1 || value(about, 'supportedVersions', 'li') !== gameVersion)
    throw new Error('Expected valid product and Framework versions, Bootstrap protocol 1 and RimWorld 1.7.');
  return { version, frameworkVersion };
}

export function productFiles(root) {
  const content = git(root, ['ls-files', '-z', '--', gameVersion, 'Common']).split('\0').filter(Boolean);
  for (const relative of content) {
    const valid = relative.startsWith(gameVersion + '/')
      ? /^(Defs|Patches)\/.+\.xml$/.test(relative.slice(gameVersion.length + 1))
      : /^Common\/(?:Languages\/.+\.xml|Textures\/.+\.png)$/.test(relative);
    if (!valid) throw new Error('Unexpected package content: ' + relative);
  }
  return ['LICENSE', 'About/About.xml', 'About/Preview.png', 'About/ModIcon.png', ...content];
}

export function sdkFiles(root) {
  const source = assertPlainPath(path.join(root, 'Source', 'UniversalSqueaker.SDK'));
  const code = ['Configuration.cs', 'Observations.cs', 'UsClient.cs'];
  const sources = fs.readdirSync(source, { withFileTypes: true }).filter(f => /\.cs$/i.test(f.name));
  for (const f of sources) {
    if (!f.isFile() || !code.includes(f.name)) throw new Error('Unexpected consumer SDK source: ' + f.name);
  }
  for (const name of code) {
    if (!sources.some(f => f.name === name)) throw new Error('Missing consumer SDK source: ' + name);
  }
  return new Map([
    ['LICENSE', path.join(root, 'LICENSE')],
    ['framework-sdk-zh.md', path.join(root, 'docs', 'framework-sdk-zh.md')],
    ...code.map(name => ['SDK/' + name, path.join(source, name)]),
  ]);
}

export async function packDev(root, f) {
  for (const key of Object.keys(f)) {
    if (!options.includes(key) && key !== 'zip' && key !== 'release' && key !== 'steam') throw new Error('Unsupported pack-dev option: --' + key);
  }
  const isRelease = Boolean(f.release || f.steam);
  if (!f['rimworld17-dir']) throw new Error('Specify --rimworld17-dir for RimWorld 1.7 / net10.0.');
  const sdk = f['icespar-root'] && assertPlainPath(path.resolve(root, f['icespar-root']));
  const out = assertPlainPath(assertDistChildPath(root, path.resolve(root, f['output-root'] || (isRelease ? 'dist/delivery' : 'dist/dev'))));
  if (statOrMissing(out)) throw new Error('Choose a fresh output root inside dist/. Existing deliveries are never replaced.');
  if (isRelease && f['framework-version']) throw new Error('Release builds use the reviewed Framework version.');
  const { version, frameworkVersion } = packageVersions(root, f['framework-version']);
  const release = version + '.0';
  checkLicense(root);
  const content = productFiles(root);
  const commit = git(root, ['rev-parse', '--short', 'HEAD']) +
    (git(root, ['status', '--porcelain', '--untracked-files=normal']) ? '-dirty' : '');
  if (isRelease && (sdk || commit.endsWith('-dirty'))) throw new Error('Release builds require a clean native build.');
  const stage = path.join(out, 'UniversalSqueaker');
  const payload = path.join(out, 'UniversalSqueaker.Framework');
  fs.mkdirSync(path.dirname(out), { recursive: true });
  fs.mkdirSync(out);
  // All later copies, including the archive entries, must match the original
  // source bytes, metadata-checked PE or generated manifest and label.
  const reviewed = new Map();
  const copy = (source, destination) => {
    assertPlainPath(source);
    reviewed.set(destination, reviewed.get(source) ?? sha256File(source));
    fs.mkdirSync(path.dirname(destination), { recursive: true });
    fs.copyFileSync(source, destination, fs.constants.COPYFILE_EXCL);
  };
  const write = (file, text) => {
    reviewed.set(file, sha256Buffer(text));
    fs.writeFileSync(file, text, { flag: 'wx' });
  };
  for (const relative of content) copy(path.join(root, relative), path.join(stage, relative));
  const sdkInputs = sdkFiles(root);
  for (const [relative, source] of sdkInputs) copy(source, path.join(payload, relative));

  const uiFiles = ['Defs/US_SettingsStyles.xml', 'Layouts/US_Settings.xml', 'Icespar.Validation.json'];
  if (sdk) {
    const adapter = path.join(root, 'Source', 'UniversalSqueaker.UI.Icespar');
    for (const relative of uiFiles) {
      copy(path.join(adapter, relative), path.join(stage, gameVersion, relative));
    }
  }

  const log = hosted ? () => {} : line => console.log(line);
  const build = (project, properties) => command(root, dotnet, [
    'build', path.join(root, 'Source', project), '-c', 'Release', '--disable-build-servers', ...properties,
  ], { log });
  const properties = ['-p:UsRimWorldTarget=' + target, '-p:RimWorld17Dir=' + path.resolve(root, f['rimworld17-dir'])];
  if (f['harmony17-artifact-path']) properties.push('-p:Harmony17ArtifactPath=' + path.resolve(root, f['harmony17-artifact-path']));
  if (process.env.NUGET_PACKAGES) properties.push('-p:RestoreSources=' + process.env.NUGET_PACKAGES);
  const shared = new Set([bootstrap, frameworkImage]);
  const builtImage = (slot, simple) => path.join(root, 'dist/build', slot, 'Release', target, simple + '.dll');
  const stageImage = (slot, simple, folder, allowed, { required = [], version = release, stamps = {} } = {}) => {
    const relative = path.join(gameVersion, folder, simple + '.dll');
    const file = path.join(stage, relative);
    copy(builtImage(slot, simple), file);
    const image = readShape(file, simple, version, allowed, required, stamps);
    if (image.hash !== reviewed.get(file)) throw new Error('Built image changed during staging: ' + simple);
    if (shared.has(simple)) copy(file, path.join(payload, relative));
    log(simple + ': ' + image.refs.join(', '));
    return image;
  };

  // Keep the domain independently compilable against the BCL. Ship its code only in Framework.
  await build('UniversalSqueaker.Core', properties);
  readShape(builtImage('core', 'UniversalSqueaker.Core'), 'UniversalSqueaker.Core', release, bcl, [], {});
  const stamped = stamps => Object.entries(stamps).map(([key, value]) => '-p:Us' + key + '=' + value);
  const reuse = [...properties, '-p:BuildProjectReferences=false'];
  await build('UniversalSqueaker.Hosting', properties);
  const boot = stageImage('hosting', bootstrap, 'Assemblies', metadata, { version: bootstrapVersion });
  if (boot.hash !== frozenBootstrapSha256) {
    throw new Error('Frozen Bootstrap 1.0.0.0 SHA-256 drifted: expected ' + frozenBootstrapSha256 + ', got ' + boot.hash);
  }
  await build('UniversalSqueaker.Kernel', [...reuse, '-p:UsReleasePackage=' + Boolean(isRelease),
    '-p:UsFrameworkVersion=' + frameworkVersion]);
  const image = stageImage('kernel', frameworkImage, 'UsFramework', serviceRefs,
    { version: frameworkVersion + '.0', required: [bootstrap, '0Harmony'] });
  const buildTimeUtc = commit.endsWith('-dirty')
    ? utcSeconds(new Date()) : utcSeconds(new Date(git(root, ['log', '-1', '--format=%cI'])));
  const record = verifiedCandidate({ target, protocol, version: frameworkVersion, buildTimeUtc, sha256: image.hash },
    frameworkVersion, image.hash);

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
    await build('UniversalSqueaker.RimWorld.Entry', [...reuse, '-p:UsReleasePackage=' + Boolean(isRelease)]);
    await build('UniversalSqueaker.UI.Icespar', [...reuse, '-p:IcesparSdkRoot=' + sdk]);
    const ui = stageImage('ui', 'UniversalSqueaker.UI.Icespar', 'UsUI',
      [...game, 'System.Collections.Immutable', 'System.Numerics.Vectors'],
      { required: ['UniversalSqueaker', api.simpleName, host.simpleName] });
    uiTrust.TrustedUi = ui.hash;
    uiTrust.TrustedUiMvid = ui.mvid;
  }
  await build('UniversalSqueaker.RimWorld.Entry', [...reuse, '-p:UsReleasePackage=' + Boolean(isRelease), ...stamped(uiTrust)]);
  const product = stageImage('entry', entry, 'Assemblies', entryRefs,
    { required: [bootstrap], stamps: uiTrust });

  for (const dir of [stage, payload]) {
    write(path.join(dir, manifestPath), frameworkManifest(record, dir === stage));
  }
  const label = channel => [
    'UniversalSqueaker ' + version, 'build=' + channel, 'commit=' + commit,
    'source https://github.com/' + config.repository, '',
  ].join('\n');
  const common = [bootstrapPath, imagePath, manifestPath];
  const ui = sdk ? [...uiFiles, 'UsUI/UniversalSqueaker.UI.Icespar.dll'].map(name => gameVersion + '/' + name) : [];
  const playerFiles = [...common, entryPath, ...content, ...ui];
  if (isRelease) {
    checkRevision(product, version, git(root, ['rev-parse', 'HEAD']));
    if (git(root, ['rev-parse', '--short', 'HEAD']) !== commit ||
        git(root, ['status', '--porcelain', '--untracked-files=normal'])) {
      throw new Error('Source changed during the release build.');
    }
  }
  write(path.join(stage, 'version.txt'), label(isRelease ? 'release' : sdk ? 'development-icespar' : 'development-native'));
  playerFiles.push('version.txt');
  const frameworkFiles = [...common, ...sdkInputs.keys()];
  const verifyDirectory = (dir, expected) => {
    const actual = [...files(dir)].map(file => toPosixRel(dir, file)).sort();
    if (JSON.stringify(actual) !== JSON.stringify([...expected].sort())) throw new Error('Unexpected staged files in ' + dir);
    for (const p of expected) {
      const file = path.join(dir, p);
      if (sha256File(file) !== reviewed.get(file)) throw new Error('Delivery changed after review: ' + file);
    }
    return actual;
  };
  const timestamp = f.zip && git(root, ['log', '-1', '--format=%aI']);
  const delivery = (deliveryDir, expected) => {
    const name = path.basename(deliveryDir);
    const stagedFiles = verifyDirectory(deliveryDir, expected);
    const zipPath = path.join(out, name + '.zip');
    const zip = f.zip ? createDeterministicZipFromDirectory({
      sourceDir: deliveryDir, zipPath, topLevelFolder: name, utcTimestamp: timestamp,
    }) : null;
    if (zip) {
      const entries = readAndValidateZipBuffer(fs.readFileSync(zipPath)).filter(e => !e.isDirectory);
      const archived = new Map(entries.map(e => [e.name, e.data]));
      if (entries.length !== expected.length) throw new Error('Unexpected archived files in ' + name);
      for (const p of expected) {
        const data = archived.get(name + '/' + p);
        if (!data || sha256Buffer(data) !== reviewed.get(path.join(deliveryDir, p)))
          throw new Error('Archive differs from verified payload: ' + name + '/' + p);
      }
    }
    return { deliveryDir, stagedFiles, zip };
  };
  const player = delivery(stage, playerFiles);
  const embedded = delivery(payload, frameworkFiles);
  const checksumLines = [
    boot.hash + '  ' + bootstrapPath,
    image.hash + '  ' + imagePath,
    product.hash + '  ' + entryPath,
    ...(player.zip ? [sha256File(player.zip.zipPath) + '  UniversalSqueaker.zip'] : []),
    ...(embedded.zip ? [sha256File(embedded.zip.zipPath) + '  UniversalSqueaker.Framework.zip'] : []),
    '',
  ].join('\n');
  fs.writeFileSync(path.join(out, 'SHA256SUMS.txt'), checksumLines, { flag: 'wx' });
  if (isRelease) {
    console.log('[pack-release] Staged unified release Mod' + (hosted ? '' : ' -> ' + stage));
  }
  return { ...player, framework: embedded, checksums: { bootstrap: boot.hash, framework: image.hash, entry: product.hash },
    verifyConsumerInputs: () => verifyDirectory(payload, frameworkFiles) };
}

cli(import.meta.url, async (argv) => {
  const f = args(argv, options, ['zip', 'release', 'steam']);
  const result = await packDev(path.resolve(repoRoot, f['project-root'] || '.'), f);
  for (const item of [result, result.framework]) {
    console.log('[pack-dev] staged ' + item.stagedFiles.length + ' files' + (item.zip ? ' and ZIP' : '') +
      (hosted ? '' : ' -> ' + item.deliveryDir));
  }
});
