import fs from 'node:fs';
import path from 'node:path';
import { assertDistChildPath, assertUsOutputRootSlotsFree, retainItemSameVolume } from './engine/dist-stage.mjs';
import { createDeterministicZipFromDirectory } from './engine/archive.mjs';
import { readFileIdentity } from './engine/identity-bridge.mjs';
import { pruneModXmlForVersions } from './engine/mod-pack.mjs';
import { buildIdentity, resolveCarrier } from './resolve-carrier.mjs';
import { archiveBase, packageStage } from './stage-package.mjs';
import { args, assertPlainPath, cli, command, config, dotnet, fileExists, files, git, hosted, repoRoot, statOrMissing, usRecoveryRoot, value, xml } from './us-script-support.mjs';
import { sha256File, toPosixRel } from './engine/runtime.mjs';

const kernelComposition = 'UniversalSqueaker.KernelComposition';

// MethodDef signatures use ECMA-335 compressed integers and TypeDefOrRef tokens.
// The metadata bridge supplies facts only; the official pairing policy lives here.
function requireAttach(shape, contractName) {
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
  if (compressed() !== 5) throw new Error('Attach arity differs.');
  reference('UniversalSqueaker', 'INativeKernel', [contractName]);
  expect(0x0e); expect(0x0e); // folder, handle
  const bcl = ['mscorlib', 'System.Runtime'];
  reference('System.Reflection', 'Assembly', bcl);
  reference('System.Reflection', 'Assembly', bcl);
  expect(0x15); // GENERICINST: Action<int, string>
  reference('System', 'Action`2', bcl);
  if (compressed() !== 2) throw new Error('Attach logger arity differs.');
  expect(0x08); expect(0x0e);
  if (at !== bytes.length) throw new Error('Attach signature has trailing bytes.');
}

function readSplitShape(file, simple, framework, version, allowed, role, contractName) {
  const identity = readFileIdentity(file, {
    includeShape: true, shapeType: role === 'Kernel' ? kernelComposition : '',
  });
  const shape = identity.peShape;
  if (!shape.hasMetadata || !['I386', 'Amd64'].includes(shape.machine)
      || !(shape.corFlags & 1) || (shape.corFlags & 2)) throw new Error('Invalid PE architecture: ' + simple);
  if (identity.simpleName !== simple || identity.assemblyVersion !== version) throw new Error('Assembly identity mismatch: ' + simple);
  for (const ref of identity.references) {
    if (!allowed.includes(ref)) throw new Error('Unexpected AssemblyRef on ' + simple + ': ' + ref);
  }
  if (identity.framework !== framework) throw new Error('Wrong framework on ' + simple + ': ' + identity.framework);
  const modCount = shape.types.filter(type => type.base === 'Verse.Mod').length;
  if (modCount !== (role === 'Standalone' ? 1 : 0)) throw new Error('Mod entry count differs: ' + simple);
  if (role === 'Kernel') {
    const nativeShell = shape.types.find(type => ['Verse.Mod', 'Verse.Def', 'Verse.ThingComp', 'Verse.GameComponent', 'Verse.Window'].includes(type.base));
    if (nativeShell) throw new Error('Discovery type leaked into Kernel: ' + nativeShell.name);
    requireAttach(shape, contractName);
  }
  return { hash: sha256File(file), mvid: identity.mvid, refs: identity.references };
}

async function packSplit(root, f) {
  if (!f['rimworld17-dir']) throw new Error('The split 0.7 package requires --rimworld17-dir (RimWorld 1.7 / net10.0).');
  const sdk = f['icespar-root'] && assertPlainPath(path.resolve(root, f['icespar-root']));
  const out = assertPlainPath(assertDistChildPath(root, path.resolve(root, f['output-root'] || 'dist/degraded-release-candidate')));
  if (statOrMissing(out)) throw new Error('Choose a fresh output root inside dist/. Existing deliveries are never replaced.');
  const props = xml(path.join(root, 'Directory.Build.props'));
  const version = value(props, 'PropertyGroup', 'UsVersion');
  const epoch = value(props, 'PropertyGroup', 'UsApiEpoch');
  if (!/^0\.[1-9]\d?$/.test(epoch) || !version.startsWith(epoch + '.')) {
    throw new Error('The split product must belong to the declared 0.x author epoch.');
  }
  const minor = epoch.slice(2);
  const contractName = 'UniversalSqueaker.Contracts.V' + minor.padStart(2, '0');
  const release = version + '.0';
  if (!version || value(xml(path.join(root, 'About/About.xml')), 'modVersion') !== version) {
    throw new Error('About.xml version differs from the product version.');
  }
  const content = git(root, ['ls-files', '-z', '--', '1.6']).split('\0').filter(relative =>
    relative && !/\.(gitkeep|pdb)$/i.test(relative) && !/^1\.6\/Assemblies\//i.test(relative));
  for (const relative of content) {
    if (!/^1\.6\/(Defs|Languages|Patches|Textures)\//i.test(relative) || /\.dll$/i.test(relative)) {
      throw new Error('Unexpected package content: ' + relative);
    }
    assertPlainPath(path.join(root, relative));
  }
  const commit = git(root, ['rev-parse', '--short', 'HEAD']) +
    (git(root, ['status', '--porcelain', '--untracked-files=normal']) ? '-dirty' : '');
  const targets = ['1.7'];
  const stage = path.join(out, 'UniversalSqueaker');
  // This route owns a fresh output root, not a reusable delivery slot. Never retire an older package.
  fs.mkdirSync(path.dirname(out), { recursive: true });
  fs.mkdirSync(out);
  fs.mkdirSync(path.join(stage, 'About'), { recursive: true });
  const copy = (source, destination) => {
    fs.mkdirSync(path.dirname(destination), { recursive: true });
    fs.copyFileSync(assertPlainPath(source), destination, fs.constants.COPYFILE_EXCL);
  };
  copy(path.join(root, 'LICENSE'), path.join(stage, 'LICENSE'));
  const aboutPath = path.join(root, 'About/About.xml');
  const foldersPath = path.join(root, 'LoadFolders.xml');
  const about = pruneModXmlForVersions(fs.readFileSync(aboutPath, 'utf8'), fs.readFileSync(foldersPath, 'utf8'), targets);
  fs.writeFileSync(path.join(stage, 'About/About.xml'), about.aboutXml, { flag: 'wx' });
  fs.writeFileSync(path.join(stage, 'LoadFolders.xml'), about.loadFoldersXml, { flag: 'wx' });

  const log = hosted ? () => {} : console.log;
  const build = (project, properties) => command(root, dotnet, [
    'build', path.join(root, 'Source', project), '-c', 'Release', '--disable-build-servers', ...properties,
  ], { log });
  {
    const rw = '1.7';
    const suffix = 'RimWorld17';
    const framework = '.NETCoreApp,Version=v10.0';
    const properties = ['-p:UsRimWorldTarget=RimWorld17', '-p:RimWorld17Dir=' + path.resolve(root, f['rimworld17-dir'])];
    if (f['harmony17-artifact-path']) properties.push('-p:Harmony17ArtifactPath=' + path.resolve(root, f['harmony17-artifact-path']));
    if (process.env.NUGET_PACKAGES) properties.push('-p:RestoreSources=' + process.env.NUGET_PACKAGES);
    const bcl = ['System.Runtime', 'System.Collections', 'System.Linq', 'System.Xml.ReaderWriter', 'System.Memory', 'System.Security.Cryptography',
      'System.Threading', 'System.Runtime.Loader', 'System.Text.RegularExpressions', 'System.Linq.Expressions', 'System.Xml.XDocument',
      'System.Threading.Thread', 'System.Reflection.Primitives', 'System.Reflection.Emit.ILGeneration'];
    const native = ['Assembly-CSharp', 'UnityStubs', 'RimWorld', 'Waylith'];
    const target = path.join(stage, rw);
    const a = path.join(target, 'Assemblies');
    const k = path.join(target, 'UsKernel');
    const checked = [];
    const stagePayload = (role, simple, identityVersion, allowed, destination, fileName = simple + '.dll') => {
      const source = path.join(root, 'dist/build', role.toLowerCase(), 'Release', suffix, simple + '.dll');
      const file = path.join(destination, fileName);
      copy(source, file);
      const shape = readSplitShape(file, simple, framework, identityVersion, allowed, role, contractName);
      checked.push({ role, file, ...shape });
      return shape;
    };
    await build('UniversalSqueaker.Kernel', properties);
    const core = stagePayload('Core', 'UniversalSqueaker.Core', release, bcl, k);
    const contracts = stagePayload('Contracts', contractName, epoch + '.0.0', [...bcl, ...native], a, '01_' + contractName + '.dll');
    const kernel = stagePayload('Kernel', 'UniversalSqueaker.Kernel', release, [...bcl, ...native, contractName, 'UniversalSqueaker.Core', '0Harmony'], k);
    const trust = [
      '-p:UsTrustedRelease=' + release, '-p:UsTrustedCore=' + core.hash, '-p:UsTrustedKernel=' + kernel.hash,
      '-p:UsTrustedCoreMvid=' + core.mvid, '-p:UsTrustedKernelMvid=' + kernel.mvid,
      '-p:UsTrustedContracts=' + contracts.hash, '-p:UsTrustedContractsMvid=' + contracts.mvid,
    ];
    await build('UniversalSqueaker.Bootstrap', [...properties, ...trust]);
    // Only this optional assembly sees Icespar. Stamp the exact adapter and the two
    // provider module identities into the shell; the provider itself stays in its own Mod.
    const uiTrust = [];
    if (sdk) {
      const provider = (simple) => {
        const file = assertPlainPath(path.join(sdk, '1.7/Assemblies', simple + '.dll'));
        const id = readFileIdentity(file);
        if (id.simpleName !== simple || id.framework !== framework || id.configuration !== 'Release') {
          throw new Error('Expected an Icespar 1.7 Release reference: ' + simple);
        }
        return id;
      };
      const api = provider('ProjectCalcite.Core');
      const host = provider('ProjectCalcite.RimWorld');
      if (api.productVersion !== host.productVersion || api.assemblyVersion !== host.assemblyVersion) {
        throw new Error('Icespar provider DLLs must come from the same build.');
      }
      await build('UniversalSqueaker.UI.Icespar', [...properties, '-p:CalciteSdkRoot=' + sdk, '-p:BuildProjectReferences=false']);
      const required = [contractName, api.simpleName, host.simpleName];
      // Only the adapter maps screen pixels to the Icespar backdrop's UVs (Matrix3x2).
      const ui = stagePayload('UI', 'UniversalSqueaker.UI.Icespar', release,
        [...bcl, ...native, 'System.Collections.Immutable', 'System.Numerics.Vectors', ...required], path.join(target, 'UsUI'));
      if (required.some(name => !ui.refs.includes(name))) throw new Error('Incomplete UI contract references.');
      uiTrust.push('-p:UsTrustedUi=' + ui.hash, '-p:UsTrustedUiMvid=' + ui.mvid,
        '-p:UsIcesparCoreMvid=' + api.mvid, '-p:UsIcesparHostMvid=' + host.mvid);
      for (const file of ['1.7/Layouts/US_Settings.xml', '1.7/Defs/US_SettingsStyles.xml', 'Calcite.Validation.json']) {
        copy(path.join(root, file), path.join(stage, file));
      }
    }
    await build('UniversalSqueaker.Standalone', [...properties, ...trust, ...uiTrust, '-p:BuildProjectReferences=false']);
    stagePayload('Bootstrap', 'UniversalSqueaker.Bootstrap', '1.0.0.0', [...bcl, ...native], a, '00_UniversalSqueaker.Bootstrap.dll');
    stagePayload('Standalone', 'UniversalSqueaker.Standalone', release, [...bcl, ...native, 'System.Reflection.Metadata', 'System.Collections.Immutable', 'UniversalSqueaker.Bootstrap', contractName, '0Harmony'], a);
    for (const relative of content) copy(path.join(root, relative), path.join(target, relative.slice(4)));
    // The final package must contain the exact images whose PE shape and trusted digest were read.
    for (const item of checked) {
      if (sha256File(item.file) !== item.hash) throw new Error('Delivered image differs from the checked PE: ' + item.file);
      log(rw + ' ' + item.role + ': ' + item.refs.join(', '));
    }
    fs.writeFileSync(path.join(k, 'UsKernelManifest.xml'), `<UsKernelManifest>
  <packageId>${config.packageId}</packageId>
  <providerKind>OfficialStandalone</providerKind>
  <locatorProtocol>1</locatorProtocol>
  <rimWorldVersion>${rw}</rimWorldVersion>
  <targetFramework>net10.0</targetFramework>
  <apiEpoch>${epoch}</apiEpoch>
  <kernelVersion>${release}</kernelVersion>
  <coreFile>UniversalSqueaker.Core.dll</coreFile>
  <kernelFile>UniversalSqueaker.Kernel.dll</kernelFile>
  <coreSha256>${core.hash}</coreSha256>
  <kernelSha256>${kernel.hash}</kernelSha256>
  <acceptedMin>${epoch}.0</acceptedMin>
  <acceptedMaxExclusive>0.${Number(minor) + 1}.0</acceptedMaxExclusive>
</UsKernelManifest>
`, { flag: 'wx' });
  }
  fs.writeFileSync(path.join(stage, 'version.txt'), [
    'UniversalSqueaker ' + version, sdk ? 'build=release-candidate-split-icespar' : 'build=release-candidate-split-degraded', 'commit=' + commit,
    'source https://github.com/' + config.repository, '',
  ].join('\n'), { flag: 'wx' });
  const zip = f.zip ? createDeterministicZipFromDirectory({
    sourceDir: stage, zipPath: path.join(out, sdk ? 'UniversalSqueaker-split-icespar.zip' : 'UniversalSqueaker-split-degraded.zip'),
    topLevelFolder: 'UniversalSqueaker', utcTimestamp: git(root, ['log', '-1', '--format=%aI']),
  }) : null;
  return { deliveryDir: stage, stagedFiles: [...files(stage)].map(file => toPosixRel(stage, file)).sort(), zip };
}

export async function packDev(root, f) {
  if (!f['ferritelib-artifact-path']) {
    if (f['ferritelib17-artifact-path']) throw new Error('The legacy dual carrier route requires its explicit RW1.6 carrier.');
    return packSplit(root, f);
  }
  if (f['icespar-root']) throw new Error('Icespar is available only for the split package.');
  const carrier = resolveCarrier(root, f['ferritelib-artifact-path']).carrierPath;
  const carrier17 = f['ferritelib17-artifact-path'] && resolveCarrier(root, f['ferritelib17-artifact-path']).carrierPath;
  if (carrier17 && f['harmony17-artifact-path'] && !fileExists(path.resolve(root, f['harmony17-artifact-path']))) {
    throw new Error('The explicitly selected Harmony17 artifact is not a file.');
  }
  const out = path.resolve(root, f['output-root'] || 'dist/dev');
  const stage = path.join(out, 'UniversalSqueaker');
  const commit = git(root, ['rev-parse', '--short', 'HEAD']) +
    (git(root, ['status', '--porcelain', '--untracked-files=normal']) ? '-dirty' : '');
  const { version } = buildIdentity(root, { configuration: 'Dev' });
  const archive = archiveBase('dev', version, commit);
  const zipPath = f.zip ? path.join(out, archive + '.zip') : null;
  if (f['output-root']) {
    for (const leaf of [stage, path.join(out, 'build'), path.join(out, 'obj'), path.join(out, '.staging-UniversalSqueaker'),
      ...(carrier17 ? [path.join(out, 'obj17')] : []), ...(zipPath ? [zipPath] : [])]) assertPlainPath(assertDistChildPath(root, leaf));
    assertUsOutputRootSlotsFree(root, out, { rimWorld17: Boolean(carrier17), zipPath });
  }
  const project = path.join(root, 'Source/UniversalSqueaker/UniversalSqueaker.csproj');
  const compile = async (dll, is17) => {
    const properties = ['-p:FerriteLibArtifactPath=' + dll];
    if (is17) properties.push('-p:UsRimWorldTarget=RimWorld17', '-p:RimWorld17Dir=' + (f['rimworld17-dir'] || ''),
      '-p:Harmony17ArtifactPath=' + (f['harmony17-artifact-path'] || ''));
    if (f['output-root']) properties.push('-p:BaseIntermediateOutputPath=' + path.join(out, is17 ? 'obj17' : 'obj') + '/',
      '-p:OutputPath=' + path.join(out, 'build', is17 ? 'RimWorld17' : '') + '/');
    await command(root, dotnet, ['build', project, '-c', 'Dev', '--no-incremental', '--nologo', '-v', 'minimal', ...properties],
      { log: hosted ? () => {} : console.log });
  };
  await compile(carrier, false);
  if (carrier17) await compile(carrier17, true);
  const result = packageStage(root, {
    'stage-dir': stage, 'version-label': version, 'commit-label': commit, 'build-flavor': 'dev',
    'archive-name': archive, 'create-zip': f.zip, 'ferritelib-artifact-path': carrier, 'ferritelib17-artifact-path': carrier17,
    'payload-dll-path': f['output-root'] && path.join(out, 'build/UniversalSqueaker.dll'),
    'rimworld17-payload-dll-path': f['output-root'] && carrier17 && path.join(out, 'build/RimWorld17/UniversalSqueaker.dll'),
  });
  if (!f['output-root']) {
    const recoveryRoot = usRecoveryRoot(root, [stage]);
    for (const entry of fs.readdirSync(out, { withFileTypes: true })) {
      if (entry.isSymbolicLink() && /^UniversalSqueaker-dev-v.*\.txt$/i.test(entry.name)) throw new Error('Refusing linked legacy marker.');
      if (!entry.isFile() || !/^UniversalSqueaker-dev-v.*\.txt$/i.test(entry.name)) continue;
      retainItemSameVolume({ repoRoot: root, sourcePath: assertDistChildPath(root, path.join(out, entry.name)),
        manifestStyle: 'us', recoveryRoot, excludeInside: [stage, path.join(root, 'dist/ci-artifacts')],
        reason: 'Retain superseded dev identity marker' });
    }
  }
  return result;
}

cli(import.meta.url, async (argv) => {
  const f = args(argv, ['project-root', 'ferritelib-artifact-path', 'output-root', 'ferritelib17-artifact-path',
    'rimworld17-dir', 'harmony17-artifact-path', 'icespar-root'], ['zip']);
  const result = await packDev(path.resolve(repoRoot, f['project-root'] || '.'), f);
  console.log('[pack-dev] staged ' + result.stagedFiles.length + ' files' + (result.zip ? ' and ZIP' : '') +
    (hosted ? '' : ' -> ' + result.deliveryDir));
});
