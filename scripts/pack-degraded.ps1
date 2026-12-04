param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$OutputRoot = 'dist/degraded-release-candidate',
    [string]$RimWorld17Dir,
    [string]$Harmony17ArtifactPath,
    [switch]$Zip
)
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($ProjectRoot)
$out = [IO.Path]::GetFullPath($OutputRoot, $root)
$dist = [IO.Path]::GetFullPath('dist', $root) + [IO.Path]::DirectorySeparatorChar
if (!$out.StartsWith($dist, [StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $out)) {
    throw 'Choose a fresh output root inside dist/. Existing deliveries are never replaced.'
}
Import-Module (Join-Path $PSScriptRoot 'UsRetirement.psm1')
Assert-UsPlainPath $out
$version = ([xml](Get-Content -Raw -LiteralPath (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.UsVersion
$release = "$version.0"
$aboutSource = [xml](Get-Content -Raw -LiteralPath (Join-Path $root 'About/About.xml'))
if ($aboutSource.ModMetaData.modVersion -ne $version) { throw 'About.xml version differs from the product version.' }
$contentFiles = @(& git -C $root ls-files -- 1.6)
if ($LASTEXITCODE -ne 0) { throw 'Cannot enumerate tracked package content.' }
$content = @($contentFiles | Where-Object { $_ -notmatch '\.(gitkeep|pdb)$' -and $_ -notmatch '^1\.6/Assemblies/' })
foreach ($relative in $content) {
    if ($relative -notmatch '^1\.6/(Defs|Languages|Patches|Textures)/' -or $relative -match '\.dll$') {
        throw "Unexpected package content: $relative"
    }
    Assert-UsPlainPath (Join-Path $root $relative)
}
$commit = ((& git -C $root rev-parse --short HEAD) -join '').Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot identify package source.' }
$dirty = @(& git -C $root status --porcelain --untracked-files=normal)
if ($LASTEXITCODE -ne 0) { throw 'Cannot identify package source state.' }
if ($dirty.Count -ne 0) { $commit += '-dirty' }
$targets = @('1.6')
if ($RimWorld17Dir) { $targets += '1.7' }

# PE-reading is a packaging operation using the same platform metadata reader as identity-bridge.
# All facts are derived from the exact produced files before their digests are embedded in Bootstrap.
function Read-Shape([string]$file, [string]$simple, [string]$tfm, [string]$expectedVersion, [string[]]$allowed, [switch]$Kernel, [switch]$Standalone) {
    $fs = [IO.File]::OpenRead($file)
    $pe = [System.Reflection.PortableExecutable.PEReader]::new($fs)
    try {
        if (!$pe.HasMetadata -or $pe.PEHeaders.CoffHeader.Machine.ToString() -notin 'I386','Amd64' -or
            ($pe.PEHeaders.CorHeader.Flags -band [System.Reflection.PortableExecutable.CorFlags]::ILOnly) -eq 0 -or
            ($pe.PEHeaders.CorHeader.Flags -band [System.Reflection.PortableExecutable.CorFlags]::Requires32Bit) -ne 0) {
            throw "Invalid PE architecture: $simple"
        }
        $reader = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
        $assembly = $reader.GetAssemblyDefinition()
        if ($reader.GetString($assembly.Name) -cne $simple -or $assembly.Version.ToString() -cne $expectedVersion) {
            throw "Assembly identity mismatch: $simple"
        }
        $refs = @(foreach($h in $reader.AssemblyReferences) { $reader.GetString($reader.GetAssemblyReference($h).Name) })
        foreach($ref in $refs) {
            if ($ref -cnotin $allowed) { throw "Unexpected AssemblyRef on ${simple}: $ref" }
        }
        $framework = ''
        foreach ($h in $assembly.GetCustomAttributes()) {
            $ca = $reader.GetCustomAttribute($h)
            if ($ca.Constructor.Kind.ToString() -ne 'MemberReference') { continue }
            $mr = $reader.GetMemberReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::MemberReferenceHandle(
                [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($ca.Constructor)))
            if ($mr.Parent.Kind.ToString() -ne 'TypeReference') { continue }
            $tr = $reader.GetTypeReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::TypeReferenceHandle(
                [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($mr.Parent)))
            if ($reader.GetString($tr.Namespace) -eq 'System.Runtime.Versioning' -and $reader.GetString($tr.Name) -eq 'TargetFrameworkAttribute') {
                $blob = $reader.GetBlobReader($ca.Value)
                if ($blob.ReadUInt16() -ne 1) { throw 'Invalid framework attribute.' }
                $framework = $blob.ReadSerializedString()
            }
        }
        if ($framework -cne $tfm) { throw "Wrong framework on ${simple}: $framework" }
        $modCount = 0
        $attachCount = 0
        foreach($h in $reader.TypeDefinitions) {
            $type = $reader.GetTypeDefinition($h)
            $name = $reader.GetString($type.Namespace) + '.' + $reader.GetString($type.Name)
            if ($type.BaseType.Kind.ToString() -eq 'TypeReference' -and !$type.BaseType.IsNil) {
                $bt = $reader.GetTypeReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::TypeReferenceHandle(
                    [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($type.BaseType)))
                $base = $reader.GetString($bt.Namespace) + '.' + $reader.GetString($bt.Name)
                if ($base -eq 'Verse.Mod') { $modCount++ }
                if ($Kernel -and $base -in 'Verse.Mod','Verse.Def','Verse.ThingComp','Verse.GameComponent','Verse.Window') {
                    throw "Discovery type leaked into Kernel: $name"
                }
            }
            if ($Kernel -and $name -eq 'UniversalSqueaker.KernelComposition') {
                foreach($mh in $type.GetMethods()) {
                    $method = $reader.GetMethodDefinition($mh)
                    if ($reader.GetString($method.Name) -ne 'Attach') { continue }
                    $attachCount++
                    if (($method.Attributes -band [Reflection.MethodAttributes]::Static) -eq 0 -or ($method.Attributes -band [Reflection.MethodAttributes]::MemberAccessMask) -ne [Reflection.MethodAttributes]::Assembly) {
                        throw 'Attach is not the exact internal static entry.'
                    }
                    $sig = $reader.GetBlobReader($method.Signature)
                    if ($sig.ReadByte() -ne 0 -or $sig.ReadCompressedInteger() -ne 5) { throw 'Attach calling convention or arity differs.' }
                    function Read-Ref([string]$namespace, [string]$typeName, [string[]]$assemblyNames) {
                        if ($sig.ReadByte() -ne 0x12) { throw "Attach type is not a class: $typeName" }
                        $coded = $sig.ReadCompressedInteger()
                        if (($coded -band 3) -ne 1) { throw "Attach type is not an external TypeRef: $typeName" }
                        $tr = $reader.GetTypeReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::TypeReferenceHandle($coded -shr 2))
                        if ($reader.GetString($tr.Namespace) -cne $namespace -or $reader.GetString($tr.Name) -cne $typeName -or $tr.ResolutionScope.Kind.ToString() -ne 'AssemblyReference') { throw "Attach type differs: $typeName" }
                        $scope = $reader.GetAssemblyReference([System.Reflection.Metadata.Ecma335.MetadataTokens]::AssemblyReferenceHandle(
                            [System.Reflection.Metadata.Ecma335.MetadataTokens]::GetRowNumber($tr.ResolutionScope)))
                        if ($reader.GetString($scope.Name) -cnotin $assemblyNames) { throw "Attach assembly scope differs: $typeName" }
                    }
                    Read-Ref 'UniversalSqueaker' 'INativeKernel' @('UniversalSqueaker.Contracts.V06')
                    if ($sig.ReadByte() -ne 0x0e -or $sig.ReadByte() -ne 0x0e) { throw 'Attach folder/handle signature differs.' }
                    Read-Ref 'System.Reflection' 'Assembly' @('mscorlib','System.Runtime')
                    Read-Ref 'System.Reflection' 'Assembly' @('mscorlib','System.Runtime')
                    if ($sig.ReadByte() -ne 0x15) { throw 'Attach logger is not generic.' }
                    Read-Ref 'System' 'Action`2' @('mscorlib','System.Runtime')
                    if ($sig.ReadCompressedInteger() -ne 2 -or $sig.ReadByte() -ne 0x08 -or $sig.ReadByte() -ne 0x0e -or $sig.RemainingBytes -ne 0) {
                        throw 'Attach logger signature differs.'
                    }
                }
            }
        }
        if ($Kernel -and $attachCount -ne 1) { throw 'Exactly one Attach MethodDef is required.' }
        if (($Standalone -and $modCount -ne 1) -or (!$Standalone -and $modCount -ne 0)) { throw "Mod entry count differs: $simple" }
        $mvid = $reader.GetGuid($reader.GetModuleDefinition().Mvid).ToString()
        return @{ Hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant(); Mvid = $mvid; Refs = $refs }
    }
    finally { $pe.Dispose(); $fs.Dispose() }
}

function Build([string]$project, [string[]]$properties) {
    Write-Host ('dotnet build ' + $project + ' -c Release ' + ($properties -join ' '))
    & dotnet build (Join-Path $root "Source/$project") -c Release --disable-build-servers @properties
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $project ($LASTEXITCODE)" }
}
$stage = Join-Path $out 'UniversalSqueaker'
New-Item -ItemType Directory -Path $stage -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $stage
New-Item -ItemType Directory -Path (Join-Path $stage 'About') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'About/About.xml') -Destination (Join-Path $stage 'About/About.xml')
Copy-Item -LiteralPath (Join-Path $root 'LoadFolders.xml') -Destination $stage
foreach ($rw in $targets) {
    $is17 = $rw -eq '1.7'
    $suffix = if ($is17) { '/RimWorld17' } else { '' }
    $tfm = if ($is17) { '.NETCoreApp,Version=v10.0' } else { '.NETFramework,Version=v4.7.2' }
    $properties = @()
    if ($is17) { $properties += @('-p:UsRimWorldTarget=RimWorld17', "-p:RimWorld17Dir=$RimWorld17Dir"); if ($Harmony17ArtifactPath) { $properties += "-p:Harmony17ArtifactPath=$Harmony17ArtifactPath" } }
    if ($env:NUGET_PACKAGES) { $properties += "-p:RestoreSources=$env:NUGET_PACKAGES" }
    Build 'UniversalSqueaker.Kernel' $properties
    $buildRoot = Join-Path $root 'dist/build'
    $coreFile = Join-Path $buildRoot "core/Release$suffix/UniversalSqueaker.Core.dll"
    $kernelFile = Join-Path $buildRoot "kernel/Release$suffix/UniversalSqueaker.Kernel.dll"
    $contractsFile = Join-Path $buildRoot "contracts/Release$suffix/UniversalSqueaker.Contracts.V06.dll"
    $bcl = if ($is17) { @('System.Runtime','System.Collections','System.Linq','System.Xml.ReaderWriter','System.Memory','System.Security.Cryptography','System.Threading','System.Runtime.Loader','System.Text.RegularExpressions','System.Linq.Expressions','System.Xml.XDocument','System.Threading.Thread','System.Reflection.Primitives','System.Reflection.Emit.ILGeneration') } else { @('mscorlib','System.Core','System','System.Xml','System.Xml.Linq') }
    $native = if ($is17) { @('Assembly-CSharp','UnityStubs','RimWorld','Waylith') } else { @('Assembly-CSharp','UnityEngine.CoreModule','UnityEngine.AudioModule','UnityEngine.TextRenderingModule','UnityEngine.IMGUIModule') }
    $core = Read-Shape $coreFile 'UniversalSqueaker.Core' $tfm $release $bcl
    $contracts = Read-Shape $contractsFile 'UniversalSqueaker.Contracts.V06' $tfm '0.6.0.0' ($bcl + $native)
    $kernel = Read-Shape $kernelFile 'UniversalSqueaker.Kernel' $tfm $release ($bcl + $native + @('UniversalSqueaker.Contracts.V06','UniversalSqueaker.Core','0Harmony')) -Kernel
    $trust = @("-p:UsTrustedRelease=$release","-p:UsTrustedCore=$($core.Hash)","-p:UsTrustedKernel=$($kernel.Hash)","-p:UsTrustedCoreMvid=$($core.Mvid)","-p:UsTrustedKernelMvid=$($kernel.Mvid)","-p:UsTrustedContracts=$($contracts.Hash)","-p:UsTrustedContractsMvid=$($contracts.Mvid)")
    Build 'UniversalSqueaker.Bootstrap' ($properties + $trust)
    Build 'UniversalSqueaker.Standalone' ($properties + $trust + '-p:BuildProjectReferences=false')
    $bootstrapFile = Join-Path $buildRoot "bootstrap/Release$suffix/UniversalSqueaker.Bootstrap.dll"
    $standaloneFile = Join-Path $buildRoot "standalone/Release$suffix/UniversalSqueaker.Standalone.dll"
    $bootstrap = Read-Shape $bootstrapFile 'UniversalSqueaker.Bootstrap' $tfm '1.0.0.0' ($bcl + $native)
    $standalone = Read-Shape $standaloneFile 'UniversalSqueaker.Standalone' $tfm $release ($bcl + $native + @('UniversalSqueaker.Bootstrap','UniversalSqueaker.Contracts.V06','0Harmony')) -Standalone
    $target = Join-Path $stage $rw
    $a = Join-Path $target 'Assemblies'; $k = Join-Path $target 'UsKernel'
    New-Item -ItemType Directory -Path $a,$k | Out-Null
    Copy-Item -LiteralPath $bootstrapFile -Destination (Join-Path $a '00_UniversalSqueaker.Bootstrap.dll')
    Copy-Item -LiteralPath $contractsFile -Destination (Join-Path $a '01_UniversalSqueaker.Contracts.V06.dll')
    Copy-Item -LiteralPath $standaloneFile -Destination $a
    Copy-Item -LiteralPath $coreFile,$kernelFile -Destination $k
    foreach ($relative in $content) {
        $destination = Join-Path $target $relative.Substring(4)
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $root $relative) -Destination $destination
    }
    # The delivered bytes must be the very bytes whose PE shape and trusted digest were read.
    $delivered = @{
        (Join-Path $a '00_UniversalSqueaker.Bootstrap.dll') = $bootstrap
        (Join-Path $a '01_UniversalSqueaker.Contracts.V06.dll') = $contracts
        (Join-Path $a 'UniversalSqueaker.Standalone.dll') = $standalone
        (Join-Path $k 'UniversalSqueaker.Core.dll') = $core
        (Join-Path $k 'UniversalSqueaker.Kernel.dll') = $kernel
    }
    foreach ($item in $delivered.GetEnumerator()) {
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $item.Key).Hash.ToLowerInvariant() -cne $item.Value.Hash) {
            throw "Delivered image differs from the checked PE: $($item.Key)"
        }
    }
    $targetFramework = if ($is17) { 'net10.0' } else { 'net472' }
    @"
<UsKernelManifest>
  <packageId>coahuilite.universalsqueaker</packageId>
  <providerKind>OfficialStandalone</providerKind>
  <locatorProtocol>1</locatorProtocol>
  <rimWorldVersion>$rw</rimWorldVersion>
  <targetFramework>$targetFramework</targetFramework>
  <apiEpoch>0.6</apiEpoch>
  <kernelVersion>$release</kernelVersion>
  <coreFile>UniversalSqueaker.Core.dll</coreFile>
  <kernelFile>UniversalSqueaker.Kernel.dll</kernelFile>
  <coreSha256>$($core.Hash)</coreSha256>
  <kernelSha256>$($kernel.Hash)</kernelSha256>
  <acceptedMin>0.6.0</acceptedMin>
  <acceptedMaxExclusive>0.7.0</acceptedMaxExclusive>
</UsKernelManifest>
"@ | Set-Content -LiteralPath (Join-Path $k 'UsKernelManifest.xml') -Encoding utf8
    foreach ($item in @{ 'Core'=$core; 'Kernel'=$kernel; 'Contracts'=$contracts; 'Bootstrap'=$bootstrap; 'Standalone'=$standalone }.GetEnumerator()) {
        Write-Host "$rw $($item.Key): $($item.Value.Refs -join ', ')"
    }
}
if ($targets.Count -eq 1) {
    $about = [xml](Get-Content -Raw -LiteralPath (Join-Path $stage 'About/About.xml'))
    $about.ModMetaData.supportedVersions.RemoveChild($about.ModMetaData.supportedVersions.SelectSingleNode("li[text()='1.7']")) | Out-Null
    $about.Save((Join-Path $stage 'About/About.xml'))
    $folders = [xml](Get-Content -Raw -LiteralPath (Join-Path $stage 'LoadFolders.xml'))
    $folders.loadFolders.RemoveChild($folders.loadFolders.SelectSingleNode('v1.7')) | Out-Null
    $folders.Save((Join-Path $stage 'LoadFolders.xml'))
}
@("UniversalSqueaker $version", 'build=release-candidate-split-degraded', "commit=$commit", 'source https://github.com/Coahuilite/UniversalSqueaker') |
    Set-Content -LiteralPath (Join-Path $stage 'version.txt') -Encoding utf8
if ($Zip) { [IO.Compression.ZipFile]::CreateFromDirectory($stage, (Join-Path $out 'UniversalSqueaker-split-degraded.zip'), [IO.Compression.CompressionLevel]::Optimal, $true) }
Write-Host "Staged $(@(Get-ChildItem -LiteralPath $stage -Recurse -File).Count) files."
