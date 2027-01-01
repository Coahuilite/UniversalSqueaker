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
| `1.7/UsFramework/UniversalSqueaker.Framework.dll` | SHA-256 verified candidate, kept outside automatic discovery | Same file |
| `1.7/UsFramework/Manifest.xml` | Official `Requirement` and `Candidate` (with `sha256`) | `Candidate` only |
| `1.7/Assemblies/UniversalSqueaker.dll`, `About/`, `Common/`, `version.txt` | Official player entry, assets and provenance | Omitted |
| `LICENSE` | Repository license | Same file |
| `SDK/*.cs`, `framework-sdk-zh.md` | Omitted | Thin consumer protocol glue (`UsClient.cs`, `Configuration.cs`, `Observations.cs`) and guide |

Install the entire `UniversalSqueaker/` folder for players. Preserve Config and saves. Remove the previous build from the active load path before installing its replacement. Mixing a legacy Hosting, Authoring or Kernel DLL with this layout can break discovery. Check the commit, dirty flag and channel in `version.txt`, and verify loaded component digests in the About window against `SHA256SUMS.txt`. Keep `dist/build/` outside the game.

For a host, compile the [delivered SDK](#compile-against-the-dll-the-author-receives) into its own entry assembly. Merge `UniversalSqueaker.Framework/1.7/` into the host's effective version directory. Add its own `Requirement` to the manifest using its real package ID and supported interval. Preserve the candidate record and DLL together. The [protocol guide](development/specification/p0-2.md#目录和清单) explains demand-only clients and candidates.

### Integrity checks and version selection

The [packer](../scripts/pack-dev.mjs) checks the BCL-only Core separately. It builds Bootstrap once with assembly version `1.0.0.0` (no trust channel or embedded public keys), compiles Framework and the client against it, checks the entry signature and assembly references, and writes `SHA256SUMS.txt` alongside the staged packages. Each candidate record binds version, build timestamp and the final Framework SHA-256. Each staged copy and each requested ZIP entry must match the original file digest, including the manifests and SDK sources.

The [metadata reader](../scripts/engine/identity-bridge.mjs) reports resources, friend assemblies, direct native base types, member references and Harmony patch owners. The packer assigns discovery shells to Bootstrap, playback patches to Framework, and settings windows, palettes and menu patches to the official entry. The optional Icespar adapter owns its images. Review changes to these lists against the project's intended role. Static metadata cannot establish which targets a dynamic patch selects at runtime.

The [build properties](../Directory.Build.props) set the product version (`UsVersion`) and Framework version (`UsFrameworkVersion`) independently. To change only the version label of a development candidate, override the Framework version. This leaves the protocol, product and official requirement unchanged. For compatibility work, retain a real earlier build and its compiled caller. Changing the version on newer code cannot reproduce the old implementation.

```powershell
$alternate = "dist/us08-alternate-$([guid]::NewGuid())"
node scripts/pack-dev.mjs --framework-version 0.8.8 --output-root $alternate --rimworld17-dir $rw17 --zip
```

The PowerShell option is `-FrameworkVersion`. A candidate outside the supported interval can be built for local inspection. Admission still depends on each client's requirement.

## Stage the unified release and matching ZIPs

For a reviewed stable delivery, follow [release prepare](release-runbook-zh.md#本地准备). Release preparation adds `--release` (`--steam` remains as a 0.8.x compatibility alias) to the existing local `--pack-dev --zip` verification pass and outputs `SHA256SUMS.txt` for GitHub Releases. Gate 37 consumes the same staged framework as the release. Only the Markdown renderer needs `npm ci --prefix scripts --ignore-scripts`. Both CI workflows run Node 24 and continue to use the offline entry points without npm installs.

Run `pwsh -File scripts/build-steam.ps1 -RimWorld17Dir $rw17 -OutputRoot dist/delivery` on a clean checkout. The Node equivalent is `node scripts/pack-dev.mjs --release --zip --rimworld17-dir $rw17 --output-root dist/delivery`. Choose a fresh output directory each time.

`UniversalSqueaker/` is the single unified player release directory (`version.txt` marks `build=release`). `UniversalSqueaker.zip` archives that exact directory verbatim for GitHub, and Steam uploads copy that same directory into an isolated local upload folder holding any existing Workshop `PublishedFileId.txt`. Both `UniversalSqueaker.Framework.dll` and `UniversalSqueaker.dll` build with `UsReleasePackage=true` (`US_RELEASE`), and `UniversalSqueaker.Bootstrap.dll` is locked to the frozen protocol-1 SHA-256 (`6e88a1ca...`). Staging never logs in or publishes.

## Include the optional Icespar window

The native package runs without Icespar. For development, set `$icespar` to the compatible Icespar Mod directory containing the paired 1.7 Release assemblies.

```powershell
$out = "dist/us08-ui-$([guid]::NewGuid())"
node scripts/pack-dev.mjs --output-root $out --rimworld17-dir $rw17 --icespar-root $icespar
```

The PowerShell equivalent adds `-IcesparRoot $icespar`. The [adapter project](../Source/UniversalSqueaker.UI.Icespar/) owns its layout, styles and validation declaration. Only this build includes those files and the adapter under `1.7/`. Keep the SDK external. Check the effective layout with the matching SDK and verify both launchers, automatic fallback and unsaved edits when switching. For compatibility checks swap only the installed provider, leaving the US build unchanged.

## Read the pack list in game

When authorized, try assignment, a missing pack and a long translated name. Reopen the same target via the other launcher. Compare the active selection, the recorded decision and what was audible separately. For upgrade failures check the first US diagnostic before changing settings. Preserve any rejected file; unrecognized or future settings formats stay read-only on the native v2 baseline.

## Compile against the DLL the author receives

```powershell
$bootstrap = (Resolve-Path -LiteralPath "$out/UniversalSqueaker.Framework/1.7/Assemblies/UniversalSqueaker.Bootstrap.dll" -ErrorAction Stop).Path
dotnet build tools/UniversalSqueakerExternalAuthorTests -c Release -f net10.0 --no-incremental "-p:RimWorld17Dir=$rw17" "-p:UniversalSqueakerArtifactPath=$bootstrap"
```

Use the same Harmony override as the packer, if any. Copy only `Example.Worker.dll` from the example output into the host's `1.7/Assemblies/`. Keep the delivered `SDK/` directory (`Configuration.cs`, `Observations.cs`, `UsClient.cs`) beside `1.7/` while compiling. The project finds it relative to the selected Bootstrap DLL. Only Bootstrap is statically referenced across the service boundary. A successful build does not establish in-game registration or playback.

For a local host copy, inspect the separately compiled DLL as well. The default external build can embed an absolute PDB path in the DLL even when the PDB stays behind. One option is to repeat the build against the extracted delivery with `-p:DebugType=None -p:DebugSymbols=false` and `-o` pointing to a fresh private directory. Inspect that host and record its own digest separately from the Gate 37 result. See the [paired run](archive/0.8/evidence.md#p1-目标动作调参).

## Select the checks affected by a local change

For host discovery, admission or management, start at the [subsystem index](development/subsystems.md#接入与发现). Gate 37 compiles callers. Verify the actual load order and settings ownership [in game](#focused-game-verification).
For sound routing, use the [Kernel/Core caller map](development/specification/implementation.md#kernel-与-core).
For an XML example, start with **32**. Its [example loader](../tools/UniversalSqueakerRefactorCoreTests/Program.cs#L80) reads only `docs/examples/*.xml`. For a playable example in a subfolder, load the delivered mod in an isolated game and compare the same action before assignment, after assignment, after restart and after removal. Record the selected sound and dispatch result separately from anything you heard. See [Shared Recording](archive/0.8/evidence.md#p1-作者示例).

Add **17** for declaration or decision changes, **1** for sound selection, **30** for competing actions, **33** for identity and **34** for game wiring. These tools compile production `Core/**/*.cs` directly. Gates 30, 33 and 34 use platform doubles.

| Domain · Gate in [verify-local](../scripts/verify-local.mjs) | Use it for | Where the evidence stops |
| --- | --- | --- |
| `core` · [1 · KernelTests](../tools/UniversalSqueakerKernelTests/Program.cs) | Ordinary assignments against the cleaned 2,040-row frozen corpus, tier draw counts and determinism. | Historical input keys do not define today's official action set. No game or session integration. |
| `core` · [17 · KernelTests `--oneshot`](../tools/UniversalSqueakerKernelTests/OneShot/Program.cs) | Action eligibility, clock deadlines, author declarations, cleaned 3-row S2 golden, receipt settlement and output receipts. | An independent domain in the selector does not demonstrate native admission. |
| `core` · [32 · RefactorCoreTests](../tools/UniversalSqueakerRefactorCoreTests/Program.cs) | Neutral decisions, synchronous re-entry, four receipts, domain changes and all 12 top-level author XML examples. | The output is supplied by the caller. A neutral decision does not establish a native host. |
| `hosting` · [38 · HostingTests](../tools/UniversalSqueakerHostingTests/Program.cs) | Real `FrameworkManifest` XML/SHA-256/ECMA-335 PE checks, `FrameworkElection` deduplication/ambiguity/ranking (including same-commit dev vs release collisions), multi-assembly `BootstrapContext` (`Elect` -> `Register` -> `RestoreRunningPackages` -> `Fail`), `UsHostBinding` caller-assembly gate, `UsClient.Resolve` static IL `NoInlining`/no-tailcall audit, dynamic 3-assembly `.NET 10` Tier-1 PGO counterfactual test, and shared production `SubmissionWire` strict JSON contract. | Offline PE fixtures do not exercise live RimWorld assembly loading or multi-mod constructor order. |
| `settings` · [3, 36, 39 · SettingsMigrationTests](../tools/UniversalSqueakerSettingsMigrationTests/Program.cs) | v2 `GameSettings` round-trip, read-only refusal for future formats, `GameSettingsPersistence` debounce/Scribe-busy/publication-repair state machine, `PlayerTemplate.xml` and isolated `--reset`. | Uses Scribe doubles; native `ModSettings` disk write and `SettingsSession` UI require in-game verification. |
| `observability` · [4, 5 · LogTests](../tools/UniversalSqueakerLogTests/Program.cs) & [12 · UiLogicTests](../tools/UniversalSqueakerUiLogicTests/Program.cs) | Active fmt=1/2 + fmt=3 `SqueakProductionProtocol` / `TryKernelResponse` (including both default `Release` and `UsReleasePackage=true` `US_RELEASE` builds, short-circuiting, sanitization, rolling 1024-key budget, sink fault isolation), `ActionPresentations`, EN/ZH `Keyed` parity and Icespar `US_Settings.xml` style references. | Offline logging uses a capture sink; native window rendering requires in-game verification. |
| `adapters` · [18, 20–31, 33–34 · AudioBindingTests & DomainAdapterTests](../tools/UniversalSqueakerAudioBindingTests/Program.cs) | Controlled L1b Harmony adapters, final-object binding, native pool recovery and provider checks, 78 `WorkCoreExpected.tsv` jobs (71 in Gate 30 + 7 in Gate 27), 5 isolated missing-target builds, `GameRuntimeView.ResolveContext` and `--refactor-through`. | Compiles the non-split offline adapter branch against platform doubles; native Waylith audio and split-kernel output recycling require L3 game evidence. |
| `delivery` · [10 · verify-license](../scripts/verify-license.mjs) & [37 · ExternalAuthorTests](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj) | MPL-2.0 exact integrity, exact bidirectional HarmonyPatch PE sets in `pack-dev.mjs`, and RimWorld 1.7 compilation of both `Example.Worker` and `Example.Companion` against staged Bootstrap + SDK. | Static compilation and PE checks do not prove in-game load order or playback. |

```powershell
node scripts/verify-local.mjs --list-domains
node scripts/verify-local.mjs --domain core,hosting --no-restore
dotnet run --project tools/UniversalSqueakerKernelTests -c Release
dotnet run --project tools/UniversalSqueakerKernelTests -c Release -- --oneshot
dotnet run --project tools/UniversalSqueakerHostingTests -c Release
dotnet run --project tools/UniversalSqueakerSettingsMigrationTests -c Release -- --reset
dotnet run --project tools/UniversalSqueakerAudioBindingTests -c Release -- --work-core
```

Deprecated 0.8.x compatibility entry points scheduled for removal in `0.9.x`: `tools/UniversalSqueakerOneShotTests` (forwards to `KernelTests --oneshot`), `tools/UniversalSqueakerResetTests` (forwards to `SettingsMigrationTests --reset`), `AudioBindingTests --partial-observation` (final-object binding now runs in Gate 18), `AudioBindingTests --equip-dev-entry` (ResponseDebugActions retired; forwards to `--dc-native`), `AudioBindingTests --da-select-missing-target` (prefer `--da-select-missing-internal` / `--da-select-missing-feedback`), and `[Obsolete]` zero-caller `SqueakLog` / legacy Core helpers.

Legacy Gates 2 (VF1 config-copy), 19 (retired raw XML observation fault injection), 35 (custom atomic commit contract) and the `68dbd5c` historical playback rebuild are retired. For historical VF1 / Remix playback behavior, check out tag `v0.8.2` directly.

## Node script workflow

The [verifier](../scripts/verify-local.mjs) runs all **26 offline gates** across 6 functional domains (`core`, `hosting`, `settings`, `observability`, `adapters`, `delivery`) by default with parallel pre-builds and bounded concurrency (`--concurrency 4`). Use `--domain <csv>` locally for targeted domain checks (`--domain` is refused under `--ci-mode`, `--ci-projection-dir`, or `--pack-dev`). Gates 3, 38 and 39 use temporary directories and honor `--task-temp-dir` / `--skip-temp-fixture-gates`.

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
