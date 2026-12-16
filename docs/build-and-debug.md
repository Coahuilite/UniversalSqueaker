# Build and debug

For everyday Kernel work, run only the checks that exercise your change. For a **0.7 split package**, [build and compile the external author](#compile-against-the-dll-the-author-receives). Passing the monolith verifier alone says nothing about V07.

Run commands from the matching checkout with PowerShell 7, Node.js 20+ and the .NET 10 SDK. Keep packaged Mods, dependency DLLs, local test inputs and archives out of Git. Build in ignored `dist/`; commit the source, author examples and authored assets instead.

## Select the checks affected by a local change

Start at the [Kernel/Core caller map](development/specification/implementation.md#kernel-与-core).
For a pack example, run **32**. Add **17** when declaration or decision code changes, 1 for selector changes, 33 for identity and
34 for game wiring. All compile production `Core/**/*.cs` without FL; only 33 and 34 use platform doubles.

| Gate in [verify-local](../scripts/verify-local.mjs) | Use it for | Where the evidence stops |
| --- | --- | --- |
| [1 · KernelTests](../tools/UniversalSqueakerKernelTests/Program.cs) · net472 | Selector behavior, byte-for-byte replay of the frozen routing corpus and determinism. Leave the corpus untouched. | Historical input keys do not define today's official action set. No game or session integration. |
| [17 · OneShotTests](../tools/UniversalSqueakerOneShotTests/Program.cs) · net472 | Action eligibility, clock deadlines, author declarations, audio selection and output receipts. | An independent domain in the selector does not demonstrate native admission. |
| [32 · RefactorCoreTests](../tools/UniversalSqueakerRefactorCoreTests/Program.cs) · net8.0 | Neutral decisions, synchronous re-entry, four receipts, domain changes, save owner and author examples. | The output is supplied by the caller. A neutral decision does not establish a native host. |
| [33 · DomainAdapterTests](../tools/UniversalSqueakerDomainAdapterTests/Program.cs) · net8.0 | Actual `GameRuntimeView.ResolveContext` with supplied canonical identities, DLC state and exact Race/Xenotype inputs. | The fixture supplies the snapshot; it does not collect loaded Defs. |
| [34 · AudioBindingTests](../tools/UniversalSqueakerAudioBindingTests/RefactorThroughTests.cs) · net472 | `--refactor-through`: ordinary Select, Eat and Attack, declared notifications, retained owner and sustained authorization after a config change. Check the mode banner. | Harmony runs against doubles. This path does not include the despawn patch, a VF1 disk-to-selector transaction or real audio. |

```powershell
dotnet run --project tools/UniversalSqueakerKernelTests -c Release
dotnet run --project tools/UniversalSqueakerOneShotTests -c Release
dotnet run --project tools/UniversalSqueakerRefactorCoreTests -c Release
dotnet run --project tools/UniversalSqueakerDomainAdapterTests -c Release
dotnet run --project tools/UniversalSqueakerAudioBindingTests -c Release -- --refactor-through
```

For a commit-only change, [Gate 35](../tools/UniversalSqueakerSettingsMigrationTests/ModSaveCallerTests.cs)
already exercises the original Mod generation, write failure and publication repair. Choose 3 as well
if settings migration or configuration folding changed. The temporary-fixture permission below applies.
For public signatures, [match the external caller to the assembly](#compile-against-the-dll-the-author-receives).

Keep evidence for unchanged inputs. Only the monolith uses the [full FL workflow](#node-script-workflow).

## Split standalone release candidate without FerriteLib

**The split 0.7 development package targets RimWorld 1.7 / net10.0 only.** For a quick compile, point `$rw17` at one game's
`Assembly-CSharp.dll`, `RimWorld.dll`, `UnityStubs.dll` and `Waylith.dll`. Build the split Kernel directly:

```powershell
dotnet build Source/UniversalSqueaker.Kernel -c Release -p:UsRimWorldTarget=RimWorld17 "-p:RimWorld17Dir=$rw17"
```

For a loadable candidate, choose a fresh directory under `dist`. Set `$icespar` to the **Icespar/**
Mod directory containing `About/` and `1.7/Assemblies/` inside a compatible SDK (for example,
`0.3.0+8fc86ca1`). See its README and `Icespar/SKILL.md`. The adapter uses `mode="blur"`,
`WithCapturedDrag`, `WithPreviewText`, `LiveMove` and `ExecuteTracked` with command receipts.
Use Core, RimWorld and the validator from one SDK for the build. The packer checks that the two
compiler references belong together. **This does not pin the player's Icespar build.**

To update Icespar, replace its whole Mod folder and restart. Keep US unchanged if the new runtime
supports the public APIs and layout semantics US uses. A build suffix alone neither grants nor denies
compatibility. Before rolling **US** back to a version without `moveWholeWindow`, turn off
**Show the window while dragging** and save. Its default is omitted; older writers refuse unfamiliar fields.

The player package includes both the native window and the optional adapter. Test it without Icespar by leaving the
provider out of the load order, not by rebuilding US. Omitting the last argument pair produces a
native-only engineering build. Use either entry point, not both for the same directory.

```powershell
$out = "dist/split-$(Get-Date -Format yyyyMMdd-HHmmss)"
node scripts/pack-dev.mjs --output-root $out --rimworld17-dir $rw17 --icespar-root $icespar
# Alternative, PowerShell 7:
# ./scripts/pack-dev.ps1 -OutputRoot $out -RimWorld17Dir $rw17 -IcesparRoot $icespar
```

The packer builds Release. Use `--harmony17-artifact-path` or `-Harmony17ArtifactPath` to pin the
Harmony compiler reference. Keep the whole `$out/UniversalSqueaker` directory together:

- `1.7/Assemblies` contains Bootstrap, Contracts.V07 and Standalone. Bootstrap authenticates the
  actual Core and Kernel in `1.7/UsKernel`. A direct, unsealed Bootstrap build cannot start them.
- With `--icespar-root`, the package adds `1.7/UsUI/UniversalSqueaker.UI.Icespar.dll`,
  [the settings layout](../1.7/Layouts/US_Settings.xml), [its optional styles](../1.7/Defs/US_SettingsStyles.xml)
  and [its SDK declaration](../Icespar.Validation.json). The `US_RadioTheme` and its named
  styles require the active `coahuilite.icespar` package. Only the US window selects this theme.
  Only this adapter references the two Icespar DLLs. Standalone seals the US adapter, not the provider.
  Load one compatible Icespar Mod before US.
  Keep the adapter out of `Assemblies`: a missing provider must not break game discovery.
- The packer routes shared Defs, languages and textures from `1.6` into the 1.7 payload.
  It does not ship an older assembly, a second target, Harmony, Icespar or FerriteLib.

For a UI change, use the provider's `Validate-Mod.ps1` from a writable copy of the SDK tools.
The script copies game references into its own worker directory. Pass the staged Mod root and
an ordered manifest of Harmony, the game's `Data/Core`, the selected Icespar Mod, other active dependencies and US. The SDK guide gives the manifest format.

```powershell
& (Join-Path (Split-Path $icespar) 'Validate-Mod.ps1') -GameRoot $rw17 -ModRoot "$out/UniversalSqueaker" -LoadOrder $manifest
```

Check for `effective / Valid` rather than a raw XML result. This checks the resolved layout, not
whether a player can read or operate it. See [what a packaged pair proves](development/bootstrap-preflight.md).

**Only the native window opens after an update?** Try both launchers without Shift. No enabled
provider is a normal native launch. On a failed open, read the final field of `SettingsPageUnavailable`:

- `IcesparProviderConflict`: [the loader](../Source/UniversalSqueaker.Standalone/OptionalSettingsPage.cs)
  must find exactly one loaded Core and RimWorld assembly, both owned by the active `coahuilite.icespar` Mod.
- `IcesparApiUnavailable` or `IcesparHostUnavailable`: check API availability or host startup, respectively.
  The CLR binds the adapter's references. US does not impose an additional assembly-version or module-ID match.
- `Resolve` or `Open` identifies a stage, not a cause. Check the exception type and the integrity of the
  US installation. Older US builds that pinned provider IDs need a one-time US update.

To verify a compatible upgrade, keep the packaged US, load order and settings fixed. Swap only Icespar,
restart, open the sidebar, edit a value and read it back through the other launcher. Recompiling US first
would hide a dependency on the original SDK build. Check the native window separately when a required API is missing.

### Read the pack list in game

When a game check is authorized, open settings through a player entry on the packaged pair.
Check the widest output label, a long translated pack name and a missing assignment whose
only label is a technical key. Inspect both assignment states and both list orders. Narrow the
window with the mixer open, then expand details. Names, identifiers, status and actions must
remain distinct at normal text size. Check that the full key is reachable even if the summary
is short. A long unbroken key can overlap the status when an ordinary name still fits.

For sidebar changes, compare the thumb with the first, middle and last marks. Check the widest
percentage at normal size, then reopen the editor to see the saved precision.

Assign and unassign a pack, reopen and verify the same target, then follow a real selection
through its receipt. Check the native window separately without the provider.

### Compile against the DLL the author receives

For **RW1.7**, compile the [notification](examples/DeclaredNotification.cs) and
[override](examples/CommittedOverride.cs) together in a `net10.0` class library. Reference the matching
game assemblies and the **staged** `1.7/Assemblies/01_UniversalSqueaker.Contracts.V07.dll`, not Core,
Kernel or the old monolith. The resulting author assembly should reference V07 and the 1.7 game.
The [Waylith adapter](development/specification/implementation.md#17-的时钟和发声由谁负责) belongs to the Kernel.

The [historical author project](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)
uses net472 and checks the supplied assembly's identity. Its monolith Gate 37 compiles
[the old override caller](examples/monolith/CommittedOverride.cs) against `UniversalSqueaker.dll`.
It cannot validate the 1.7 split package. Compiling a source caller does not verify game discovery,
binary compatibility, output or persistence.

## Monolith with FerriteLib: separate 1.6 and 1.7 inputs

These instructions cover the **0.6.x monolith**, not the 0.7 player package. Select the source and dependencies for that version first. The adopted [dual-target scope](openspec/changes/us06-fl09-dual-target/proposal.md) uses FL API
**[0.9.0,0.10.0)**. The original project entry remains RW1.6/net472/Krafs1.6.4871; explicitly select
`UsRimWorldTarget=RimWorld17` for net10 with the exact1.7 `Assembly-CSharp`, `UnityStubs`, `RimWorld`
and `Waylith` references. Its restore graph and output are separate. US does not bundle game DLLs, Harmony or FL.

`Directory.Build.props` owns the product version and carrier bounds. Ask the product project
for its evaluated identity with `./scripts/resolve-carrier.ps1 -BuildIdentity`; add
`-RimWorld17` for the native1.7 project configuration. Keep `About/About.xml`'s
`modVersion` in sync. The runtime reads the evaluated bounds from assembly metadata; the two
offline Preview projects share the product version source but retain their separate Legacy08
workbench profile and API bounds. They are not part of either runtime package.

Standalone carrier selection only needs the explicit DLL and checks the original FL0.9 range.
Staging and `check-pack-readiness.ps1 -SkipVerify` need no SDK: they validate the payload's
evaluated `Version` and `VersionPrefix` and read its evaluated carrier bounds from assembly
metadata. Older payloads with neither version stamp use their numeric assembly version;
those with neither range stamp keep their original fixed range. A partial, empty or
duplicate stamp isn't a legacy payload. Staging still checks the recorded compiler carrier,
and release readiness checks the matching startup contract.

Native1.7 accepts an optional `Harmony17ArtifactPath` compiler-reference override. Omission retains
the original Lib.Harmony2.4.2 build graph and entry conditions;1.6 retains that package regardless
of this 1.7-only option. The 5011 candidate uses the fixed official Harmony 3 / net10 main assembly as shown below.
An explicitly selected missing path fails instead of choosing another reference. Ordinary native1.7 Release
enables the window-owned UI-03 Fallback memo without diagnostics or logging. Unattached callers
retain the synchronous path; selected tables retain live player-delta reads. Closing/replacing the
Host or Reset revokes the memo epoch. This does not skip BuildView, native editing or full layout.

```powershell
$fl16 = '<fixed-FL09-net472>/FerriteLib.UiKit.dll'
$fl17 = '<fixed-FL09-native17-net10>/FerriteLib.UiKit.dll'
$rw17 = '<exact-1.7-reference-directory>'
$harmony17 = '<fixed-official-1.7-Harmony>/0Harmony.dll'
$version = (./scripts/resolve-carrier.ps1 -BuildIdentity).Version
dotnet build Source/UniversalSqueaker/UniversalSqueaker.csproj -c Release --no-incremental "-p:FerriteLibArtifactPath=$fl16"
dotnet build Source/UniversalSqueaker/UniversalSqueaker.csproj -c Release --no-incremental -p:UsRimWorldTarget=RimWorld17 "-p:RimWorld17Dir=$rw17" "-p:Harmony17ArtifactPath=$harmony17" "-p:FerriteLibArtifactPath=$fl17"
pwsh -NoProfile -File scripts/stage-package.ps1 -StageDir dist/<fresh-pair>/UniversalSqueaker -VersionLabel $version -BuildFlavor release -CommitLabel <source-commit> -FerriteLibArtifactPath $fl16 -FerriteLib17ArtifactPath $fl17 -RequireReleaseIdentity
```

The combined package routes1.6 to `1.6/Assemblies/UniversalSqueaker.dll` and1.7 to its distinct
`1.7/Assemblies/UniversalSqueaker.dll`; shared author content is staged under each selected version.
The stager checks both frameworks, configurations and actual compiler-reference receipts before
publication of the folder. No FL payload is bundled. Optional `PayloadDllPath` and
`RimWorld17PayloadDllPath` select isolated builds. With no1.7 carrier argument, the existing stager
and build-dev callers still produce an honest **1.6-only** package (including About/LoadFolders),
not a package that claims1.7 with a missing or mislabelled DLL.

For a **1.7-only** ordinary Release archive, explicitly select `-RimWorld17Only`. Only the native1.7
payload and its matching carrier are required; the same framework, Release identity, compiler-reference
and closed-content checks still apply. About/LoadFolders advertise only1.7, and no FL DLL is bundled.
This does not build or certify1.6. Omit the switch to retain the existing one-carrier/dual behavior.

```powershell
pwsh -NoProfile -File scripts/stage-package.ps1 -StageDir dist/<fresh-native17>/UniversalSqueaker -VersionLabel $version -BuildFlavor release -CommitLabel <full-source-commit> -RimWorld17Only -FerriteLib17ArtifactPath $fl17 -RimWorld17PayloadDllPath '<isolated-native17-build>/UniversalSqueaker.dll' -RequireReleaseIdentity -CreateZip -ArchiveName 'UniversalSqueaker-RW17-<short-source-commit>-Release'
```

For a dual Dev rehearsal, use existing `scripts/build-dev.ps1` with the same two carrier arguments,
`-RimWorld17Dir $rw17`, the optional `-Harmony17ArtifactPath $harmony17` override for this candidate,
and a fresh `-OutputRoot dist/<attempt>`. Both the original one-carrier command and legacy native1.7
omission remain valid build entries. Do not install either rehearsal into the formal environment
without authorization.

### Development CI is not the release acquisition path

Read `FL_CARRIER_COMMIT` in [ci.yml](../.github/workflows/ci.yml) for the exact public FL 0.9.x source.
CI checks the clean checkout, builds ordinary net472 Release and verifies the assembly stamp against that commit.
`verify-local.mjs` consumes this DLL and source. CI stages only RW1.6 and uploads the checked
`ci-summary.json` and `verification.json`, not raw logs. Native 1.7 compiler and package evidence stays local.

[release.yml](../.github/workflows/release.yml) acquires the published carrier through
`acquire-ferritelib-carrier.mjs`. Keep the release asset, version, digest and source paired.
Never create a release tag to get a development compiler input.

### Retained monolith checks

**The PackCards Host case remains red.** The preservation case expects `pack-card-row-expand#us.sang`, absent from the page. It failed with r5 and the FL 0.9 pair (US `e295122` / FL `5d12091`). A separate full run stopped at Gate 2 when ConfigCopy could not create its temporary directory. Neither result represents a complete pass. Keep both the case and the full verification entry.

For the [RW1.6 display snapshot](openspec/changes/rw16-fl09-display-snapshot/tasks.md), distinguish an API-only carrier reporting Fallback from an actual [UI-10](openspec/specs/ui-consumption/spec.md#requirement-ui-10-生产-f09-显式保留准备原生操作保持实时) participant. Compare the native off/on paths on the same target. The original narrow Host lanes use platform doubles. From the matching prebuilt Host executable, select only the affected lanes (spaces are significant):

```powershell
& $HostExe '--lane=ordinary getters'
& $HostExe '--lane=manifest'
& $HostExe '--lane=dynamic'
& $HostExe '--lane=SettingsWindowShellCarriesTheFailureContract'
& $HostExe '--lane=existing diagnostics'
```

### US06 Kernel maintenance candidate

The historical A001 r2 maintenance build used the published [FL 0.8.0-rc2](https://github.com/Coahuilite/FerriteLib/releases/tag/v0.8.0-rc2) and local changes over `d2c02db`. Do not substitute r1: it showed the last decision as the current response after a sustained slot ended. r2 separates current state, frozen decisions and recent maintenance. The main-thread `Verse.Root.Update` maintenance path still needs [native verification](development/specification/open-issues.md).

Use the [legacy consumer guide](fl08-consumer-migration-zh.md) and [1.6 UI and diagnostics notes](development/monolith-ui-zh.md) for the original 0.8 profiles, not as 0.9 inputs. For exact historical compiler receipts, release identities and recovery pairs, see `git show 29a06fc:docs/build-and-debug.md`. The local build directories are not part of a checkout.

## Node script workflow

Use Node.js 20+ (CI pins Node 22); no npm install is needed. Build and full verification
use .NET SDK 10 and the .NET 8 runtime for existing tools. Assembly identity and the
pinned checkout's stub scanner use PowerShell 7. File-only selectors, prebuilt staging
and readiness with `--skip-verify` do not need an SDK.

```powershell
$carrier = '<fixed-dev-package>/1.6/Assemblies/FerriteLib.UiKit.dll'
node scripts/verify-local.mjs --ferritelib-artifact-path $carrier --development-carrier
node scripts/pack-dev.mjs --ferritelib-artifact-path $carrier --output-root 'dist/<fresh-attempt>'
```

- Use `--zip` for an archive. An explicit output root protects this run's package,
  build, obj and staging slots; RW1.7 adds `obj17` and `--zip` adds the actual archive
  filename. An existing parent and unrelated files are kept.
- For prebuilt staging, use `stage-package.mjs` with `--payload-dll-path` and
  `--ferritelib-artifact-path`. For dual packaging add the paired
  `--ferritelib17-artifact-path` and `--rimworld17-payload-dll-path`; add
  `--rimworld17-only` for 1.7-only. `check-pack-readiness.mjs --skip-verify`
  takes the same target's payload and carrier; add `--rimworld17` for RW1.7.
- Rehearse published RW1.6 acquisition using `acquire-ferritelib-carrier.mjs` with
  `--tag`, `--asset-zip-path`, the pinned `--source-checkout` and a separate
  non-Git `--sibling-root`. Pass `--expected-digest sha256:<lowercase-hex>` when
  available. The historical five-line receipt and current ten-line `RimWorld16`
  receipt are accepted; 1.7/Dual are refused. Offline mode does not observe release
  flags. Cache hits get the same checks as fresh downloads.
- Default acquisition drafts and superseded package outputs go to same-volume recovery
  slots under `US_RETIRE_ROOT` (default `dist/.retired-packages`). An explicit
  `--work-dir` keeps its new child in place. Keep the restoration manifests. If a
  delivery was interrupted and a transaction marker remains, inspect recovery before retrying.

After an authorized publication, reconcile the exact local ZIP with the GitHub platform:
`node scripts/verify-release.mjs --tag <tag> --asset-path <exact-local-zip>`.
This read-only check uses the GitHub CLI and verifies the release, tag flags, asset,
server digest, Latest pointer and version-tag coverage. US does not enforce a FerriteLib RC chain.

The PowerShell 7 verifier runs without Node unless you request `-PackDev`.
`build-dev.ps1`, `pack-dev.ps1` and `privacy-audit.ps1` call Node. The PowerShell
file-only selector, prebuilt stager and readiness with `-SkipVerify` still work without an SDK.
`acquire-ferritelib-carrier.ps1` accepts the same two formats and keeps its
`-WorkDir` and `-ExpectedDigest` contracts.

## Legacy PowerShell 7 Dev workflow

From the US repository root:

```powershell
$carrier = '<fixed-package>/1.6/Assemblies/FerriteLib.UiKit.dll'
pwsh -NoProfile -File scripts/verify-local.ps1 -FerriteLibArtifactPath $carrier -DevelopmentCarrier
pwsh -NoProfile -File scripts/build-dev.ps1 -FerriteLibArtifactPath $carrier
```

The carrier must already exist. Obtain it from its owner or the agreed paired delivery; do not replace a frozen carrier while another build or test uses it. These commands build/test and stage files; run them only within an authorized development task.

- `FerriteLibArtifactPath` is shared by scripts and MSBuild. Relative paths resolve against the US root.
- For the FL monolith, scripts and production MSBuild require an explicit carrier. There is no sibling fallback.
  Pass `-p:FerriteLibArtifactPath=...` to direct builds. Prebuilt package checks use the range
  recorded by that payload; the retained 0.8 examples above use their historical range.
- `-DevelopmentCarrier` selects Dev integration and the Dev Host lane. Without it, verification checks the selected Release carrier and its required source attribution.
- US builds into `dist/build/<Configuration>`. `build-dev.ps1` stages `dist/dev/UniversalSqueaker`; `pack-dev.ps1 -Zip` additionally creates an archive.
- The compiler records the carrier identity. Staging rejects a different selected DLL and records the pairing in `version.txt`; failed staging preserves the previous delivered folder.
- When a staging location is deliberately reused, the stager moves the previous package or
  scratch output to a unique same-volume slot with `RESTORE-MANIFEST.json`. Set
  `US_RETIRE_ROOT` to the authorized location when assigned one; the default is
  `dist/.retired-packages`. Use fresh staging locations when an attempt must remain untouched.

For an isolated fixed delivery, append `-OutputRoot 'dist/<fresh-attempt>'` to `build-dev.ps1`
or `pack-dev.ps1`. Build/obj/package outputs must not already exist there; omitting the option retains
the original build slots and `dist/dev` workflow. `build-dev` delegates raw selection to `pack-dev`,
which resolves once before building. The independently callable stager validates the selected input
again after the build and checks the compiler's recorded carrier identity; no caller-supplied bypass
or cross-invocation cache is accepted. Configuration/identity stamps still use the existing pwsh child
reader so packaging does not retain loaded input assemblies. Both packaging wrappers invoke Node.

Explicit Release verification:

```powershell
pwsh -NoProfile -File scripts/verify-local.ps1 -FerriteLibArtifactPath '<fixed-release-package>/1.6/Assemblies/FerriteLib.UiKit.dll'
```

The release job requires approved `FERRITELIB_CARRIER_REPOSITORY`, a `FERRITELIB_CARRIER_TAG`
within the evaluated API range, and the full `FERRITELIB_CARRIER_COMMIT` before carrier checkout.
It acquires the exact Release asset and pairs it to that source; there is no default-branch
fallback. A local Dev package does not satisfy this Release input.

## Isolated candidates and the r2 boundaries

For a task that must preserve existing build/stage directories, pass independent `BaseIntermediateOutputPath`, `MSBuildProjectExtensionsPath` and `OutputPath` to MSBuild. Pass the same isolation roots through nested stub builds; keep `TEMP`, `TMP`, `DOTNET_CLI_HOME` and NuGet caches inside the authorized task output. In a process that must not generate development certificates, set `DOTNET_GENERATE_ASPNET_CERTIFICATE=false` before starting dotnet.

The standard staging engine also accepts an explicit isolated DLL without changing existing channel defaults:

```powershell
pwsh -NoProfile -File scripts/stage-package.ps1 `
  -StageDir 'dist/<candidate>/UniversalSqueaker' `
  -VersionLabel '<candidate-label>' -CommitLabel '<source-commit>' `
  -BuildFlavor dev -PayloadDllPath '<isolated-output>/UniversalSqueaker.dll' `
  -FerriteLibArtifactPath $carrier
```

`-RequireReleaseIdentity` additionally requires a Release carrier and publishable version identity. Compiling a Release US DLL against a fixed Dev carrier is a technical build, not a publishable paired release. No install or publication follows from staging.

For the 0.7 declaration change, see the [author guide](voice-packs-zh.md). For the earlier 0.6 configuration boundary, see the [adopted specification](specification.md). `UniversalSqueakerRefactorCoreTests` compiles the **whole production Core** without a platform reference or game double. `UniversalSqueakerDomainAdapterTests` checks the production configuration/domain adapter separately. AudioBinding tests exercise production callers/output with explicit platform doubles; SettingsMigration and Reset exercise production settings/ExposeData/atomic files with **Scribe doubles**. None proves native Scribe or real game Config.

## What verification covers

`scripts/verify-local.mjs` and the preserved `.ps1` entry retain Gate IDs 1–37. Gate 16 is historical and separately callable, leaving 36 current groups. Coverage includes Kernel/corpus, configuration, Release/Dev logs and product, selected-carrier/stage identity, current Schema Host/UI, adapter contracts and isolated missing-target builds. Gates32–37 retain whole-Core, exact-domain, through-chain, atomic commit, public-template and DLL-only author coverage. The workflows install .NET8 for the two net8.0 fixtures and .NET10 as SDK; neither is removed.

Gate15 scans the payload and Host against `tools/FerriteLib08.Stubs`. Host builds these through the Verse and InputLegacy roots: their ProjectReferences supply the same five doubles. No current csproj references `tools/FerriteLib.Stubs`; the separate definition-directory harness also references the0.8 sources. Historical gate16 is preserved in `scripts/verify-historical-inputs.ps1`, with its original recorded integrity expectations. It protects archived0.7 sources, not the current product. The producer and its package are never build targets. Standalone Reset/DefinitionDirectory projects remain separately callable; they are not silently counted in the current full-entry groups.

The list is an entry point, not proof that a candidate passed it. Reuse evidence only for applicable inputs. Pure logic, runtime doubles and native game are different evidence; a live Host is not proof that a widget avoided recovery.

### One restore owner, one build per identical tool input

CI/release call `verify-local.mjs` without `--no-restore`: that entry restores the current graph, then all builds use `--no-restore`, including the Host's nested doubles. A manual `--no-restore` (legacy: `-NoRestore`) asserts that the exact graph/properties/SDK are already restored; the mere presence of `project.assets.json` is not freshness evidence. Cache NuGet downloads, not bin/obj.

Within one invocation the ordinary AudioBinding Release is built once; every existing mode still gets a separate process, including failed-startup partial observation. Dev and five genuine missing-target compile variants remain distinct. SettingsMigration similarly reuses its build for ordinary/commit/template processes. The Host consumes the product already built by gates7/8 rather than rebuilding it. Release workflow retains the final clean Release identity build before packaging.

Every group writes a complete `gate-NN.log` under a new `dist/verify/<run>/`, with actual build/run arguments, configuration, fixed carrier, exit and elapsed seconds. `summary.json` keeps successful/failed/unrun IDs and source dirty state; failures keep full logs and print a usable tail. Gate15 can report failure and continue independent Core/adapter groups, but final success/stage still fails. `dotnet-info.log` and `restore.log` identify environment/preparation. `--log-directory` (legacy: `-LogDirectory`) selects a fresh explicit directory under `dist` for the Node entry. Same-run deterministic build-call reduction is not a measured speedup; timings are comparable only on the same inputs and environment.

On hosted runs, raw logs stay on the runner. Pass `--ci-mode --ci-projection-dir
dist/ci-artifacts/<run-id>` to produce the fixed two-file JSON projection. An always-run check
validates its schema and closed file set before upload, including available failure receipts.

Gates 2, 3 and 35 delete files in their own temporary fixtures. Run them only with permission and
pass a new `--task-temp-dir dist/<task-temp>` to isolate `TEMP` and `TMP`. Otherwise use
`--skip-temp-fixture-gates`: the other groups still run, but full verification remains incomplete.

For immutable local delivery, pass `--ferritelib-source-root <fixed-checkout>` (legacy: `-FerriteLibSourceRoot`) as well as the exact artifact path. Source identity, licence and stub scanner then come from that checkout. CI explicitly supplies its pinned checkout. Download cache keys include the real repo/tag/full commit; cache hits still run fresh release flag/digest, closed payload and source-pair validation. Missing futureRC2 coordinates never silently select RC1 or a moving branch.

## Focused game verification

Install the paired candidate only when installation and game testing are authorized. For the
[0.7 split package](#split-standalone-release-candidate-without-ferritelib), use Harmony and the intended optional UI route. For the FL monolith, install and enable Harmony and the paired FerriteLib package separately, with both before Universal Squeaker in the mod list. Restart after replacing loaded DLLs; keep one external provider for each prerequisite.

Choose scenarios for the changed behavior: accurate Race/Xenotype selection and enablement, the original failing interaction, adjacent popup/scroll/cancel paths, settings save/reopen, or the affected sound action. Record candidate identity, game build, dependencies, language, screen/UI scale and expected/observed result without publishing personal paths or raw logs.

For UI, inspect the real page and native input. For audio, test production dispatch and hearing separately from preview. For a new domain, check admission after restart. Do not rerun accepted historical matrices without a changed premise.

For the split settings UI see [player-first settings](../AGENTS.md#player-first-settings-and-progressive-disclosure) and the [paired observations](development/specification/kernel-evolution.md). The [FL UI contract](openspec/specs/ui-consumption/spec.md) applies to the monolith. Older observations are indexed in [history](history/README.md).
