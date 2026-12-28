# Build and debug

**US 0.8.x · RimWorld 1.7 / net10.0 only.** Start with [a local check](#select-the-checks-affected-by-a-local-change), [build both packages](#build-the-official-mod-and-the-embedded-payload) or [compile the author examples](#compile-against-the-dll-the-author-receives). The Bootstrap and Framework instructions describe the development tree. For a released version use the scripts and instructions from its own checkout. See [open work](../TODO.md) for outstanding acceptance.

Run from the repository root with Git, `tar`, PowerShell 7, Node.js 20+ and the .NET 10 SDK. The [offline suite](#node-script-workflow) and the native projects target `net10.0`. Offline tools run with `dotnet` and use their existing fixtures. Only native packaging and the external author build require local RimWorld 1.7 references. Keep local references, logs and packages out of Git.

## Delivery rules

Build the [official and embedded packages](mod-structure-reference-zh.md) together. Inspect both archives and [compile external callers](#compile-against-the-dll-the-author-receives) against the delivered framework.

When US consumes a dependency, start with its distributed documentation, examples, contracts and validators. If private help was needed, record the first missing instruction, report it through an authorized channel and recheck the delivery. Distinguish assisted integration, upgrades and unaided installation.

Maintain Node verification and CI alongside PowerShell caller contracts and the C# root anchor. Upload only [verified CI projections](#development-ci).

## Build the official Mod and the embedded payload

Set `$rw17` to the absolute directory containing **one** RimWorld 1.7 build’s `Assembly-CSharp.dll`, `UnityStubs.dll`, `RimWorld.dll` and `Waylith.dll`. [Native references](../Source/UsNativeReferences.props) use `Lib.Harmony` 2.4.2 for compilation where required unless you provide an explicit `0Harmony.dll` via `-p:Harmony17ArtifactPath=…` (packer option `--harmony17-artifact-path` or `-Harmony17ArtifactPath`). A missing explicit file is an error. Runtime Harmony is a separate prerequisite.

```powershell
$out = "dist/us08-$([guid]::NewGuid())"
node scripts/pack-dev.mjs --output-root $out --rimworld17-dir $rw17 --zip
```

The [PowerShell 7 entry](../scripts/pack-dev.ps1) accepts `-OutputRoot $out -RimWorld17Dir $rw17 -Zip`. Choose a new output directory under `dist/`. Check the exit code before using either output. A failed build can leave partial files.

| Relative path | Player Mod | Embedded payload |
| --- | --- | --- |
| `1.7/Assemblies/UniversalSqueaker.Bootstrap.dll` | Native discovery contracts, selection and binding | Same file |
| `1.7/UsFramework/UniversalSqueaker.Framework.dll` | Signed candidate, kept outside automatic discovery | Same file |
| `1.7/UsFramework/Manifest.xml` | Official `Requirement` and signed `Candidate` | Signed `Candidate` only |
| `1.7/Assemblies/UniversalSqueaker.dll`, `About/`, `Common/`, `version.txt` | Official player entry, assets and provenance | Omitted |
| `LICENSE` | Repository license | Same file |
| `SDK/*.cs`, `framework-sdk-zh.md` | Omitted | Consumer sources and integration guide |

Install the entire `UniversalSqueaker/` folder for players. Preserve Config and saves. Remove the previous build from the active load path before installing its replacement. Mixing a legacy Hosting, Authoring or Kernel DLL with this layout can break discovery. Check the commit, dirty flag and channel in `version.txt`. Keep `dist/build/` outside the game.

For a host, compile the [delivered SDK](#compile-against-the-dll-the-author-receives) into its own entry assembly. Merge `UniversalSqueaker.Framework/1.7/` into the host's effective version directory. Add its own `Requirement` to the manifest using its real package ID and supported interval. Preserve the signed candidate and DLL together. The [protocol guide](development/specification/p0-2.md#目录和清单) explains demand-only clients and candidates.

### Development signing and version selection

The [packer](../scripts/pack-dev.mjs) checks the BCL-only Core separately. It builds Bootstrap once with assembly version `1.0.0.0`, compiles Framework and the client against it and checks the entry signature and assembly references. A development signature binds the candidate record to the final Framework SHA-256. Each staged copy and each requested ZIP entry must match the original file digest, including the manifests and SDK sources.

The [metadata reader](../scripts/engine/identity-bridge.mjs) reports resources, friend assemblies, direct native base types, member references and Harmony patch owners. The packer assigns discovery shells to Bootstrap, playback patches to Framework, and settings windows, palettes and menu patches to the official entry. The optional Icespar adapter owns its images. Review changes to these lists against the project's intended role. Static metadata cannot establish which targets a dynamic patch selects at runtime.

The first development build creates two local P-256 keys in `%LOCALAPPDATA%/UniversalSqueaker/Signing/development-v1/` on Windows or `~/.local/share/UniversalSqueaker/Signing/development-v1/` elsewhere. Keep this private directory outside Git, logs and deliveries. Later builds reuse the same keys. For a mixed-version check, build both candidates under the same profile and use separate output roots. The development Bootstrap trusts those local public keys. Development artifacts cannot be used for a release.

The [build properties](../Directory.Build.props) set the product version (`UsVersion`, 0.8.6) and Framework version (`UsFrameworkVersion`, 0.8.7) independently. To change only the version label of a development candidate, override the Framework version. This leaves the protocol, product and official requirement unchanged. For compatibility work, retain a real earlier build and its compiled caller. Changing the version on newer code cannot reproduce the old implementation.

```powershell
$alternate = "dist/us08-alternate-$([guid]::NewGuid())"
node scripts/pack-dev.mjs --framework-version 0.8.8 --output-root $alternate --rimworld17-dir $rw17 --zip
```

The PowerShell option is `-FrameworkVersion`. A candidate outside the supported interval can be built for local inspection. Admission still depends on each client's requirement.

## Stage Steam and the matching ZIPs

For a reviewed stable delivery, first follow the [release trust and offline signing procedure](release-runbook-zh.md#正式信任与离线签名), then use [release prepare](release-runbook-zh.md#本地准备). Without both reviewed release public keys and a matching external signed manifest, Steam packaging stops.
Release preparation adds `--steam` to the existing local `--pack-dev --zip` verification pass.
Gate 37 consumes the same staged framework as the release. Only the Markdown
renderer needs `npm ci --prefix scripts --ignore-scripts`. Both CI workflows
run Node 24 and continue to use the offline entry points without npm installs.
The commands below are still available for packaging alone.

Set `US_RELEASE_FRAMEWORK_MANIFEST` to the absolute path of the signed candidate-only XML outside this checkout. Run `pwsh -File scripts/build-steam.ps1 -RimWorld17Dir $rw17 -OutputRoot dist/delivery` on a clean checkout. The Node equivalent is `node scripts/pack-dev.mjs --steam --zip --rimworld17-dir $rw17 --output-root dist/delivery`. Choose a fresh output directory each time.

Use only `steam/UniversalSqueaker/` for the local Workshop copy. The two ZIPs at the output root share its Release DLLs. The player labels distinguish `steam` and `github`. Keep any existing Workshop ID in a separate local upload copy. Staging never logs in or publishes. The release Framework uses `UsReleasePackage=true`.

## Include the optional Icespar window

The native package runs without Icespar. For development, set `$icespar` to the compatible Icespar Mod directory containing the paired 1.7 Release assemblies.

```powershell
$out = "dist/us08-ui-$([guid]::NewGuid())"
node scripts/pack-dev.mjs --output-root $out --rimworld17-dir $rw17 --icespar-root $icespar
```

The PowerShell equivalent adds `-IcesparRoot $icespar`. The [adapter project](../Source/UniversalSqueaker.UI.Icespar/) owns its layout, styles and validation declaration. Only this build includes those files and the adapter under `1.7/`. Keep the SDK external. Check the effective layout with the matching SDK and verify both launchers, automatic fallback and unsaved edits when switching. For compatibility checks swap only the installed provider, leaving the US build unchanged.

## Read the pack list in game

When authorized, try assignment, a missing pack and a long translated name. Reopen the same target via the other launcher. Compare the active selection, the recorded decision and what was audible separately. For upgrade failures check the first US diagnostic before changing settings. Preserve any rejected file. Compare the [shipped v1 baseline](specification.md#玩家设置与升级) and [migration rules](development/specification/p0-2.md#迁移方案).

## Compile against the DLL the author receives

```powershell
$bootstrap = (Resolve-Path -LiteralPath "$out/UniversalSqueaker.Framework/1.7/Assemblies/UniversalSqueaker.Bootstrap.dll" -ErrorAction Stop).Path
dotnet build tools/UniversalSqueakerExternalAuthorTests -c Release -f net10.0 --no-incremental "-p:RimWorld17Dir=$rw17" "-p:UniversalSqueakerArtifactPath=$bootstrap"
```

Use the same Harmony override as the packer, if any. Copy only `Example.Worker.dll` from the example output into the host's `1.7/Assemblies/`. Keep the delivered `SDK/` directory beside `1.7/` while compiling. The project finds it relative to the selected Bootstrap DLL. Include `UsConfigFormat.cs` and `UsAtomicConfigFile.cs` with the rest of the SDK sources. Only Bootstrap is statically referenced across the service boundary. A successful build does not establish in-game registration or playback.

For a local host copy, inspect the separately compiled DLL as well. The default external build can embed an absolute PDB path in the DLL even when the PDB stays behind. One option is to repeat the build against the extracted delivery with `-p:DebugType=None -p:DebugSymbols=false` and `-o` pointing to a fresh private directory. Inspect that host and record its own digest separately from the Gate 37 result. See the [paired run](archive/0.8/evidence.md#p1-目标动作调参).

## Select the checks affected by a local change

For host discovery, admission or management, start at the [subsystem index](development/subsystems.md#接入与发现). Gate 37 compiles callers. Verify the actual load order and settings ownership [in game](#focused-game-verification).
For sound routing, use the [Kernel/Core caller map](development/specification/implementation.md#kernel-与-core).
For an XML example, start with **32**. Its [example loader](../tools/UniversalSqueakerRefactorCoreTests/Program.cs#L80) reads only `docs/examples/*.xml`. For a playable example in a subfolder, load the delivered mod in an isolated game and compare the same action before assignment, after assignment, after restart and after removal. Record the selected sound and dispatch result separately from anything you heard. See [Shared Recording](archive/0.8/evidence.md#p1-作者示例).

Add **17** for declaration or decision changes, **1** for sound selection, **30** for competing actions, **33** for identity and **34** for game wiring. These tools compile production `Core/**/*.cs` directly. Gates 30, 33 and 34 use platform doubles.

| Gate in [verify-local](../scripts/verify-local.mjs) | Use it for | Where the evidence stops |
| --- | --- | --- |
| [1 · KernelTests](../tools/UniversalSqueakerKernelTests/Program.cs) · net10.0 | Ordinary assignments, silence on table-only inputs and determinism. The historical selector replays the complete frozen corpus byte for byte. | Historical input keys do not define today's official action set. No game or session integration. |
| [17 · OneShotTests](../tools/UniversalSqueakerKernelTests/OneShot/Program.cs) · net10.0 | Action eligibility, clock deadlines, author declarations, audio selection and output receipts. | An independent domain in the selector does not demonstrate native admission. |
| [30 · AudioBindingTests](../tools/UniversalSqueakerAudioBindingTests/WorkCoreTests.cs) · net10.0 | `--work-core` includes a moving worker. Move has no assigned audio and takes no cooldown. Work dispatches once. Only the historical run supplies a Move mapping through VF1. | Uses platform doubles. Actual sound and file behavior require separate evidence. |
| [32 · RefactorCoreTests](../tools/UniversalSqueakerRefactorCoreTests/Program.cs) · net10.0 | Neutral decisions, synchronous re-entry, four receipts, domain changes, save owner and author examples. | The output is supplied by the caller. A neutral decision does not establish a native host. |
| [33 · DomainAdapterTests](../tools/UniversalSqueakerDomainAdapterTests/Program.cs) · net10.0 | Actual `GameRuntimeView.ResolveContext` with supplied canonical identities, DLC state and exact Race/Xenotype inputs. | The fixture supplies the snapshot; it does not collect loaded Defs. |
| [34 · AudioBindingTests](../tools/UniversalSqueakerAudioBindingTests/RefactorThroughTests.cs) · net10.0 | `--refactor-through`: ordinary Select, Eat and Attack, declared notifications, retained owner and sustained authorization after a config change. Check the mode banner. | Harmony runs against doubles. This path does not include the despawn patch, a VF1 disk-to-selector transaction or real audio. |

```powershell
dotnet run --project tools/UniversalSqueakerKernelTests -c Release
dotnet run --project tools/UniversalSqueakerOneShotTests -c Release
dotnet run --project tools/UniversalSqueakerAudioBindingTests -c Release -- --work-core
dotnet run --project tools/UniversalSqueakerRefactorCoreTests -c Release
dotnet run --project tools/UniversalSqueakerDomainAdapterTests -c Release
dotnet run --project tools/UniversalSqueakerAudioBindingTests -c Release -- --refactor-through
```

Each project under `tools/` keeps its original command path. Its `fixtures/` directory contains the doubles and data compiled or read by that project. [OneShot](../tools/UniversalSqueakerKernelTests/OneShot/) lives with KernelTests and [Reset](../tools/UniversalSqueakerSettingsMigrationTests/Reset/) with SettingsMigrationTests. The separate OneShotTests and ResetTests projects forward calls to those owners.

Gates 1 and 17 run in separate processes from one KernelTests build per revision. Pass `--oneshot` to run Gate 17. The original OneShotTests command invokes that same mode. Direct KernelTests commands cover the candidate. Use the verifier for the complete historical replay.

**Frozen playback evidence.** The [replay helper](../scripts/engine/playback-history.mjs) extracts commit `68dbd5c309330e261d076a8851b9932b27606277` using local Git and `tar`. A shallow checkout must already contain that commit and its objects. CI checks out full history. Each run gets a fresh source directory under `dist/` and runs the old projects from that directory. Only historical NuGet restore metadata under `dist/nuget/<commit>/` is reused. Run the verifier with restore once before using `--no-restore`.

Gates **1, 3, 4, 5, 12, 17, 18 and 30** require both revisions to pass. Each gate log identifies the candidate and the historical process separately. Gates 1, 17 and 30 also compare the checked-out corpus, both S2 golden files and the Work fixture with their original bytes. Keep those files frozen. **Gate 2 is historical only.** Its standalone ConfigCopyTests command also builds the old VF1 store. A passing historical replay establishes old behavior only.

For settings, [Gate 35](../tools/UniversalSqueakerSettingsMigrationTests/ModSaveCallerTests.cs) covers the save caller, write failure and publication repair with doubles. Include 3 for migration and folding and 36 for the public template. Reset stays manual. Use `dotnet run --project tools/UniversalSqueakerSettingsMigrationTests -c Release -- --reset` or the original ResetTests command. Each runs reset alone in temporary storage.

Gate 12 checks the current English and Chinese tables, placeholders, source references and manifests. It also links the plain production inputs listed in its [project](../tools/UniversalSqueakerUiLogicTests/UniversalSqueakerUiLogicTests.csproj). The older board, layout, help and diagnostic projections under [UI fixtures](../tools/UniversalSqueakerUiLogicTests/fixtures/UI) have only offline consumers. Keep their regression coverage separate from evidence about the native window. Check that window in the client.

Gates 4 and 5 cover Release and Dev logging, 10 the licence, and 18–31 the audio adapters and their failure cases. The [offline host](../tools/UniversalSqueakerAudioBindingTests/fixtures/Runtime) supplies the pawn session and controllable clip state for the audio checks. Only the [native Kernel](../Source/UniversalSqueaker.Kernel/WaylithAudio.cs) uses Waylith resources. Gate 28 launches the same .NET 10 audio tool in separate Release and Dev processes. Isolated missing-target builds run their own output DLLs. Settings and audio doubles cannot establish native Scribe or engine behavior.

## Node script workflow

The [verifier](../scripts/verify-local.mjs) runs offline groups **1–5, 10, 12, 17–36** by default. Offline means no game installation is needed. A normal restore may still contact package sources. Gates 2, 3 and 35 delete files in temporary fixtures. With permission, isolate those processes under a fresh directory.

```powershell
node scripts/verify-local.mjs --task-temp-dir "dist/fixtures-$([guid]::NewGuid())"
```

Without fixture permission use `--skip-temp-fixture-gates`. The affected groups are blocked, verification exits incomplete and native packaging cannot follow. `--no-restore` assumes the exact offline projects, SDK and properties have been restored. The normal runner reuses identical tool builds within a run, executes modes in separate processes and builds missing-target variants separately.

For **offline checks → native packaging → Gate 37**, run locally with a fresh output root. This is a separate route from packing alone.

```powershell
$out = "dist/verified-$([guid]::NewGuid())"
node scripts/verify-local.mjs --pack-dev --zip --rimworld17-dir $rw17 --output-root $out --task-temp-dir "dist/fixtures-$([guid]::NewGuid())"
```

In the verifier, only `--pack-dev` accepts the native inputs, including optional `--harmony17-artifact-path`, `--framework-version` and `--icespar-root`. It requires restore and excludes CI mode and CI projection. Gate 37 compiles the [external project](#compile-against-the-dll-the-author-receives) against the newly staged framework after offline success. Add `--zip` to keep the ZIPs from that same build. Wait for exit 0 before using them. The [PowerShell 7 wrapper](../scripts/verify-local.ps1) also requires Node and forwards `-PackDev`, `-Zip`, `-RimWorld17Dir`, `-OutputRoot`, `-TaskTempDir`, `-Harmony17ArtifactPath`, `-IcesparRoot`, `-FrameworkVersion`, `-LogDirectory` and `-NoRestore` where applicable.

Inspect `dist/verify/<run>/summary.json`, `gate-NN.log` and, on failure, `verification-error.log`. Compare `scope`, `phase`, `verificationExit` and `notRunGateIds` before reporting a result. Use `--log-directory` for a fresh directory under `dist/`. Raw logs, optional local `--evidence-footer` output and recovery files stay local.

After compilation, Gate 37 checks the delivered inputs again and reads the actual `Example.Worker.dll`. Its US dependency must be Bootstrap `1.0.0.0`. The gate log records the worker version, SHA-256 and dependencies. On a successful native run, `--evidence-footer` fingerprints the player DLLs and manifest, the embedded delivery including SDK sources, the worker and any requested ZIPs. Preserve an older worker separately before rebuilding. The compiler writes to the same output directory on each run.

### Development CI

[CI](../.github/workflows/ci.yml) runs the offline scope on Windows for pushes and pull requests targeting `main` or `0.8.x`. Its projection check covers only `ci-summary.json` and `verification.json`. Upload also requires the privacy step. No hosted coverage of native packaging, Gate 37, game loading or publishing is implied. See the [privacy procedure](push-privacy-gate.md).

## Focused game verification

For previous releases, run `release.mjs replay` from the matching historical checkout with its original scripts and artifacts. See the [short client plan](archive/0.8/p0.md#快测计划) and [results by revision](archive/0.8/evidence.md). Preserve backups and use an isolated copy for destructive scenarios. The archived Gate 16 and its original inputs can be run together in a checkout of `5377bc7` with `pwsh -File scripts/verify-historical-inputs.ps1`. They are outside the current verification groups.
