import fs from 'node:fs';
import path from 'node:path';
import { findPwsh7, runSync } from './runtime.mjs';

const FILE_IDENTITY_PS = `
$ErrorActionPreference = 'Stop'
$cfg = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('__PAYLOAD_B64__')) | ConvertFrom-Json
$p = [string]$cfg.p
$typeReq = [string]$cfg.t
$fv = [Diagnostics.FileVersionInfo]::GetVersionInfo($p).ProductVersion
$an = [Reflection.AssemblyName]::GetAssemblyName($p)
$stream = [IO.File]::OpenRead($p)
try {
    $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
    try {
        $reader = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
        $asm = $reader.GetAssemblyDefinition()
        $mvid = $reader.GetGuid($reader.GetModuleDefinition().Mvid).ToString()
        $attrs = @{}
        $metaRows = [Collections.Generic.List[object]]::new()
        $friends = [Collections.Generic.List[string]]::new()
        foreach ($h in $asm.GetCustomAttributes()) {
            $ca = $reader.GetCustomAttribute($h)
            if ($ca.Constructor.Kind -ne 'MemberReference') { continue }
            $mr = $reader.GetMemberReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::MemberReferenceHandle(
                [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($ca.Constructor)))
            if ($mr.Parent.Kind -ne 'TypeReference') { continue }
            $tr = $reader.GetTypeReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::TypeReferenceHandle(
                [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($mr.Parent)))
            $full = $reader.GetString($tr.Namespace) + '.' + $reader.GetString($tr.Name)
            if ($full -ceq 'System.Runtime.CompilerServices.InternalsVisibleToAttribute') {
                $blob = $reader.GetBlobReader($ca.Value)
                if ($blob.ReadUInt16() -ne 1) { throw 'Invalid friend attribute.' }
                $friends.Add($blob.ReadSerializedString())
                continue
            }
            if ($full -eq 'System.Reflection.AssemblyMetadataAttribute') {
                $blob = $reader.GetBlobReader($ca.Value)
                if ($blob.ReadUInt16() -ne 1) { throw 'Invalid AssemblyMetadataAttribute blob.' }
                $k = $blob.ReadSerializedString()
                $v = $blob.ReadSerializedString()
                $metaRows.Add([ordered]@{ key = $k; value = $v })
                continue
            }
            if ($full -in @('System.Reflection.AssemblyConfigurationAttribute','System.Reflection.AssemblyInformationalVersionAttribute','System.Runtime.Versioning.TargetFrameworkAttribute')) {
                $blob = $reader.GetBlobReader($ca.Value)
                if ($blob.ReadUInt16() -ne 1) { throw "Invalid attribute blob for $full." }
                $attrs[$full] = $blob.ReadSerializedString()
            }
        }
        $refs = @(foreach ($rh in $reader.AssemblyReferences) {
            $r = $reader.GetAssemblyReference($rh)
            $reader.GetString($r.Name)
        })
        $result = [ordered]@{
            productVersion = $fv
            assemblyVersion = $asm.Version.ToString()
            assemblyNameVersion = $an.Version.ToString()
            simpleName = $reader.GetString($asm.Name)
            fullName = $an.FullName
            mvid = $mvid
            configuration = $attrs['System.Reflection.AssemblyConfigurationAttribute']
            informationalVersion = $attrs['System.Reflection.AssemblyInformationalVersionAttribute']
            framework = $attrs['System.Runtime.Versioning.TargetFrameworkAttribute']
            assemblyMetadata = @($metaRows.ToArray())
            references = $refs
        }
        if ($cfg.shape) {
            # Expose neutral metadata facts. Admission rules belong to the Node caller.
            $typeRows = [Collections.Generic.List[object]]::new()
            $typeRefs = [Collections.Generic.List[object]]::new()
            foreach ($h in $reader.TypeReferences) {
                $tr = $reader.GetTypeReference($h)
                $scope = $null
                if ($tr.ResolutionScope.Kind -eq 'AssemblyReference') {
                    $ar = $reader.GetAssemblyReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::AssemblyReferenceHandle(
                        [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($tr.ResolutionScope)))
                    $scope = $reader.GetString($ar.Name)
                }
                $typeRefs.Add([ordered]@{
                    row = [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($h)
                    namespace = $reader.GetString($tr.Namespace)
                    name = $reader.GetString($tr.Name)
                    assembly = $scope
                })
            }
            $members = [Collections.Generic.HashSet[string]]::new()
            $patchCtors = [Collections.Generic.HashSet[int]]::new()
            foreach ($h in $reader.MemberReferences) {
                $mr = $reader.GetMemberReference($h)
                if ($mr.Parent.Kind -ne 'TypeReference') { continue }
                $row = [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($mr.Parent)
                $owner = $typeRefs[$row - 1]
                $member = $owner.namespace + '.' + $owner.name + '::' + $reader.GetString($mr.Name)
                [void]$members.Add($member)
                if ($member -ceq 'HarmonyLib.HarmonyPatch::.ctor') {
                    [void]$patchCtors.Add([System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($h))
                }
            }
            $patches = [Collections.Generic.HashSet[string]]::new()
            if ($patchCtors.Count) {
                foreach ($h in $reader.CustomAttributes) {
                    $ca = $reader.GetCustomAttribute($h)
                    if ($ca.Constructor.Kind -ne 'MemberReference' -or
                        !$patchCtors.Contains([System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($ca.Constructor))) { continue }
                    $row = [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($ca.Parent)
                    if ($ca.Parent.Kind -eq 'TypeDefinition') {
                        $type = [System.Reflection.Metadata.Ecma335.MetadataTokens]::TypeDefinitionHandle($row)
                    } elseif ($ca.Parent.Kind -eq 'MethodDefinition') {
                        $method = $reader.GetMethodDefinition([System.Reflection.Metadata.Ecma335.MetadataTokens]::MethodDefinitionHandle($row))
                        $type = $method.GetDeclaringType()
                    } else { throw 'Unexpected HarmonyPatch owner.' }
                    $td = $reader.GetTypeDefinition($type)
                    [void]$patches.Add($reader.GetString($td.Namespace) + '.' + $reader.GetString($td.Name))
                }
            }
            foreach ($h in $reader.TypeDefinitions) {
                $td = $reader.GetTypeDefinition($h)
                $name = $reader.GetString($td.Namespace) + '.' + $reader.GetString($td.Name)
                $base = $null
                if (!$td.BaseType.IsNil -and $td.BaseType.Kind -eq 'TypeReference') {
                    $bt = $reader.GetTypeReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::TypeReferenceHandle(
                        [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($td.BaseType)))
                    $base = $reader.GetString($bt.Namespace) + '.' + $reader.GetString($bt.Name)
                }
                $methodRows = [Collections.Generic.List[object]]::new()
                if ($name -ceq [string]$cfg.shapeType -or $name -ceq 'UniversalSqueaker.Sdk.UsClient') {
                    foreach ($mh in $td.GetMethods()) {
                        $method = $reader.GetMethodDefinition($mh)
                        $methodRows.Add([ordered]@{
                            name = $reader.GetString($method.Name)
                            attributes = [int]$method.Attributes
                            implAttributes = [int]$method.ImplAttributes
                            signature = [Convert]::ToBase64String($reader.GetBlobBytes($method.Signature))
                        })
                    }
                }
                $typeRows.Add([ordered]@{ name = $name; base = $base; attributes = [int]$td.Attributes; genericParameters = $td.GetGenericParameters().Count; methods = @($methodRows.ToArray()) })
            }
            $result.peShape = [ordered]@{
                hasMetadata = $pe.HasMetadata
                machine = $pe.PEHeaders.CoffHeader.Machine.ToString()
                corFlags = [int]$pe.PEHeaders.CorHeader.Flags
                friends = @($friends.ToArray())
                resources = @(foreach ($h in $reader.ManifestResources) {
                    $reader.GetString($reader.GetManifestResource($h).Name)
                })
                memberReferences = @($members)
                patchTypes = @($patches)
                assemblyReferences = @(foreach ($h in $reader.AssemblyReferences) {
                    $ar = $reader.GetAssemblyReference($h)
                    [ordered]@{ name = $reader.GetString($ar.Name); version = $ar.Version.ToString() }
                })
                types = @($typeRows.ToArray())
                typeReferences = @($typeRefs.ToArray())
            }
        }
    } finally { $pe.Dispose() }
} finally { $stream.Dispose() }
if ($typeReq) {
    $loaded = [Reflection.Assembly]::LoadFile($p)
    $t = $loaded.GetType($typeReq)
    if ($null -eq $t) {
        $result.typeConstants = [ordered]@{ typeName = $typeReq; typePresent = $false; fields = [ordered]@{} }
    } else {
        $fields = [ordered]@{}
        foreach ($f in $t.GetFields([Reflection.BindingFlags]::Public -bor [Reflection.BindingFlags]::Static -bor [Reflection.BindingFlags]::FlattenHierarchy)) {
            if ($f.IsLiteral -and -not $f.IsInitOnly) {
                $fields[$f.Name] = $f.GetRawConstantValue()
            }
        }
        $result.typeConstants = [ordered]@{ typeName = $typeReq; typePresent = $true; fields = $fields }
    }
}
$result | ConvertTo-Json -Depth 8 -Compress
`;

function toHostPath(p) {
  const abs = path.resolve(p);
  if (process.platform !== 'win32' && abs.startsWith('/mnt/') && abs.length > 6 && abs[6] === '/') {
    const drive = abs[5].toUpperCase();
    return `${drive}:${abs.slice(6).replace(/\//g, '\\')}`;
  }
  return abs;
}

export function readFileIdentity(dllPath, options = {}) {
  const abs = path.resolve(dllPath);
  if (!fs.existsSync(abs) || !fs.statSync(abs).isFile()) {
    throw new Error(`Assembly file missing: ${abs}`);
  }
  const pwsh = findPwsh7();
  const payloadB64 = Buffer.from(JSON.stringify({
    p: toHostPath(abs), t: options.constantsType || '',
    shape: Boolean(options.includeShape), shapeType: options.shapeType || '',
  }), 'utf8').toString('base64');
  const script = FILE_IDENTITY_PS.replace('__PAYLOAD_B64__', payloadB64);
  const res = runSync(pwsh, ['-NoProfile', '-NonInteractive', '-Command', script], {
    timeoutMs: 30000,
  });
  if (res.exitCode !== 0) {
    throw new Error(`File identity probe failed (exit ${res.exitCode}) for ${abs}: ${String(res.stderr).trim()}`);
  }
  const parsed = JSON.parse(String(res.stdout).trim());
  if (!Array.isArray(parsed.assemblyMetadata)) {
    parsed.assemblyMetadata = parsed.assemblyMetadata ? [parsed.assemblyMetadata] : [];
  }
  if (!Array.isArray(parsed.references)) {
    parsed.references = parsed.references ? [parsed.references] : [];
  }
  return parsed;
}

export function extractUniqueMetadataValue(metadataRows, key, { required = false } = {}) {
  const matches = metadataRows.filter((row) => row && row.key === key);
  if (matches.length === 0) {
    if (required) throw new Error(`Missing required AssemblyMetadata key '${key}'.`);
    return null;
  }
  if (matches.length > 1) {
    throw new Error(`Duplicate AssemblyMetadata key '${key}' (${matches.length} rows).`);
  }
  return matches[0].value ?? null;
}

export function extractMetadataPair(metadataRows, firstKey, secondKey) {
  const first = metadataRows.filter((row) => row && row.key === firstKey);
  const second = metadataRows.filter((row) => row && row.key === secondKey);
  if (first.length === 0 && second.length === 0) return null;
  if (first.length !== 1 || second.length !== 1) {
    throw new Error(`Payload must contain exactly one '${firstKey}' and one '${secondKey}' stamp when either is present.`);
  }
  return { first: first[0].value, second: second[0].value };
}

export function evaluateMsBuildProperties(projectFile, propertyNames, extraMsBuildProps = {}) {
  const absProj = path.resolve(projectFile);
  if (!fs.existsSync(absProj)) {
    throw new Error(`MSBuild project file missing: ${absProj}`);
  }
  const dotnet = process.env.SCRIPT_ENGINE_DOTNET_EXE || (process.platform === 'win32' ? 'dotnet.exe' : 'dotnet');
  const args = ['msbuild', toHostPath(absProj), '-nologo', '-v:q', `-getProperty:${propertyNames.join(',')}`];
  for (const [k, v] of Object.entries(extraMsBuildProps)) {
    args.push(`-p:${k}=${v}`);
  }
  const env = { ...process.env, DOTNET_NOLOGO: '1' };
  const res = runSync(dotnet, args, { env, timeoutMs: 60000 });
  if (res.exitCode !== 0) {
    throw new Error(`dotnet msbuild identity evaluation failed (exit ${res.exitCode}): ${String(res.stderr || res.stdout).trim()}`);
  }
  const parsed = JSON.parse(String(res.stdout).trim());
  return parsed.Properties || {};
}
