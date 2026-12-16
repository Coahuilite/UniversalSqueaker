# Build and debug

For everyday Kernel work, run only the checks that exercise your change. For a **0.7 split package**, [build and compile the external author](#compile-against-the-dll-the-author-receives). Passing the monolith verifier alone says nothing about V07.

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

The adopted [dual-target scope](openspec/changes/us06-fl09-dual-target/proposal.md) uses FL API
**[0.9.0,0.10.0)**. The original project entry remains RW1.6/net472/Krafs1.6.4871; explicitly select
`UsRimWorldTarget=RimWorld17` for net10 with the exact1.7 `Assembly-CSharp`, `UnityStubs`, `RimWorld`
and `Waylith` references. Its restore graph and output are separate. Neither game DLLs, Harmony nor
FL are copied into US. The target/reference seam is adapted from remote `48b8fab`, not its separate
UI/diagnostics design or the occupied1.7 tree's work.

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
of this native1.7-only option. For the current5011 candidate, explicitly select the fixed official
Harmony3/net10 main assembly as shown below; the prepared six-package5011 candidate fixes that selection.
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

### Current local engineering evidence (2026-11-14)

Ordinary Release product source `e2951228bb3d599eee79e64774c7a3773d16d773` compiled both targets
against FL source `5d12091c8a0a74059b050cdc434e4360b8974543`. Both product builds and the original
Host build had zero warnings/errors. Native1.7 used the PM-identified original1.7.5000 rev1275
references, not the current1.6 installation or platform doubles.

| Actual pair | US MVID | FL MVID |
| --- | --- | --- |
| RW1.6 / net472 | `6dff2948-fa21-401a-86a0-53d41bdbbaaa` | `4627453c-7da5-4800-b431-dcd2fa2887df` |
| RW1.7 / net10 | `36971a09-10ec-4f3f-9ed0-258ddfa81450` | `bfff0d2c-f296-4151-97c0-846386885c94` |

The local `dist/pub14-dual-target/UniversalSqueaker` is the combined US stage; its two actual DLLs
route through distinct1.6/1.7 LoadFolders. Both compiler-reference receipts were checked by the
ordinary stager. The original one-carrier stage still supports only1.6. The existing dual Dev caller,
artifact-selection acceptance/refusal/retention check, and UI-logic suite passed. Existing consumer
ordinary32, manifest479, dynamic55, shell13 and old-v4 thirteen assertions passed; the latter reaches
the actual Output/Presets scroll containers that replaced the failed old `content-scroll` fixture.

Two existing source-invariant pins were repaired to follow already-adopted production: field-topic
now goes through `Read<T>` (which still registers `BindReadOnly`), and the developer panel's exact
count is12 including `dev-operation`/`dev-operation-end` from `9c36401`. The original help bidirectional
coverage, binding-owner proof, case set and strict count remain; no test cases were added.

**The complete Host suite remains red** at the retained preservation case's old
`pack-card-row-expand#us.sang` input, absent from the accepted current page. The same failure was
observed with r5 before this target change and with the new fixed FL. It is not skipped or converted
to a pass: `verify-local.ps1` and development CI keep their complete entry. A local rehearsal of that complete entry passed gate1, then stopped at gate2 because the existing ConfigCopy executable was denied creation of its isolated temporary directory (UnauthorizedAccessException); gates3 onward were not reached in that run. The direct Host result above is separate from that environment failure. The scoped
build/consumer/staging evidence above is not a green full-CI or release conclusion. Native1.6/1.7
rendering, audio and performance acceptance still require their actual runtime owner; no game ran.

### Preserved r5 RW1.6 engineering route

The independent `feat/rw16-fl09-display-snapshot-20261111` branch consumes **FL API [0.9.0,0.10.0)**,
net472/x64 against RimWorld1.6.4871. Select the FL owner's fixed ordinary RW1.6 Release DLL explicitly;
do not use Neutral/net10, the other US tree, or an old0.8 DLL. The bootstrap/resolver/readiness gates
enforce this new range only here. US still has Private=false and never builds or bundles FL.

```powershell
dotnet build Source/UniversalSqueaker/UniversalSqueaker.csproj -c Release --no-incremental -p:FerriteLibArtifactPath=<fixed-FL09-net472-DLL>
```

The existing RecordFerriteLibReference target records the exact resolved compiler input. Preserve
the fixed source commit, ordinary Release configuration, both actual MVIDs and the existing receipt.
Build the existing KernelHost consumer against the same FL and new US; select the affected
`ordinary getters`, `manifest`, `dynamic` and `SettingsWindowShellCarriesTheFailureContract` lanes.
They cover original/fallback callers with identified platform doubles, not the new production
participant or native performance. No new test cases/probes are introduced.

The actual factory is GameSettingsWindow → UsKernelSettingsHost.Create → b-actions. Public creation
enrolls the concrete production source; unknown sources remain unregistered. Its private CreateCore
retains a no-attach branch; the real source's attachment may also be safely disposed for the same-generation
off path. No player toggle/menu/guard bypass is added. Exact native adoption timing and the off transition
are recorded by the runtime owner before matched samples, never replaced with an old0.8 pair.
See [UI-10](openspec/specs/ui-consumption/spec.md#requirement-ui-10-生产-f09-显式保留准备原生操作保持实时)
and its [implementation tasks](openspec/changes/rw16-fl09-display-snapshot/tasks.md).
An API-only carrier reporting Fallback/legacy-layout can establish compilation, not RETAIN performance.

## Retained0.8 baseline history

The following records keep their old branch/artifact identities and are not this branch's FL0.9 build input. Paths under `dist/` identify historical, locally ignored outputs relative to the repository root; a public checkout does not include them.


Select the fixed FerriteLib 0.8 package you intend to test with, then build US against that exact DLL. US does not build or ship FerriteLib. Game use also requires the external [Harmony mod](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) (`brrainz.harmony`); the Lib.Harmony compilation reference does not supply the game runtime. Neither `0Harmony.dll` nor `FerriteLib.UiKit.dll` is bundled with US. The historical identity and migration conditions are in the [0.8 consumer guide](fl08-consumer-migration-zh.md).

The RW17 basic-compatibility candidate explicitly maps both game versions to the shared `1.6` payload. It still targets net472 and compiles against Krafs.Rimworld.Ref 1.6.4871; the 1.7 API/IL review is a separate evidence layer. The release-gate repair uses the fixed `ferritelib/dist/release-gate-20261101/producer-release-r1/FerriteLib` input with `Private=false`; its actual US compiler/runtime pairing is recorded in the fixed interface (`dist/release-gate-20261101/INTERFACE-r1.md`). The earlier `rw17-basic-compat-20261030` input remains a preserved historical candidate. Native 1.7 sound and rendering remain awaiting human verification.

## Published FL rc2 Release baseline

The ordinary fixed input is [Coahuilite/FerriteLib v0.8.0-rc2](https://github.com/Coahuilite/FerriteLib/releases/tag/v0.8.0-rc2),
from full source commit `197ff6b3ae99bb3e957e22eaa8be70aca5858447` and CI Release run `42591902045`.
Select the actual asset `FerriteLib-v0.8.0-rc2.zip` (asset ID `726883338`), whose server/download digest is
`sha256:97cd4ac4d6ea1412305ae5010912992bc3102390b0aff19fb4b1c5f1c1cc96f0`.
Its Release DLL is API0.8.0, MVID `b4844c02-5647-4225-b6c8-921c6f589fc0`, with SHA-256
`0511bee4de1f3c77f6aa5fa3b01c27e028d97559d15fad5b56787e71be82e159`.

US source `f9f1f93cf294ac568a3bbf10e0448c62d687fbd8` actually compiled against those downloaded bytes.
The new ordinary Release DLL is MVID `9569c393-c2f6-426c-8b21-672206b96d55`; its compiler receipt and
both original Host runs identify the same FL. Product/Host builds have zero warnings/errors;
ordinary getters (32 assertions), manifest (479) and the original Release stager passed. Both DLLs have no CodeView
entry or observed absolute-path strings. This is product-DLL/platform-double evidence, not native acceptance.

The complete local fixed pair, original downloaded ZIP, exact Source Forms and identity are at
`dist/fl08-prerelease-baseline-20261109/rc2-release-r1/` (`USE-zh.md`, `IDENTITY.json`). These are local
outputs; a public checkout can obtain the same FL from the release link above and the US source from
the full source commit. Later adoption-document/workflow commits do not relabel this binary's source.
Pass its exact `game-release-pair/FerriteLib/1.6/Assemblies/FerriteLib.UiKit.dll` as ArtifactPath;
retain Private=false and 0.8.0,0.9.0). US is not independently released by this baseline.

## US06 Kernel maintenance candidate

The separate [US06 maintenance candidate r2 (`dist/us06-kernel-maintenance-20261109/a001-r2/USE-zh.md`)
contains the new B-source Release build and the unchanged published FL rc2 input above.
`game-release-pair` is the usable pair; `support/US-source-form.zip` and `support/US-working.diff`
identify this uncommitted implementation over `d2c02db547373a93a787a981d9a7c7b354d59f9d`.
The assembly uses a task-local dirty informational identity, not the old release's source commit.
`IDENTITY.json` and `EVIDENCE-zh.md` distinguish actual compiler/stager/Host evidence from pending native use.
The retained A001 r1 candidate has a stale-current-slot diagnostic regression and is withdrawn from use;
r2 restores the original current Response/deadline view while keeping frozen decision evidence separate.

Settings maintenance now runs from the ready Mod's main-thread `Verse.Root.Update` postfix, once per
Unity frame, including paused and no-map periods. Long events, active Scribe and destroyed roots wait
for a safe update. Windows no longer supply periodic saves; closing/Retry/explicit Flush retain their
original contracts. Technical diagnostics separate the latest decision, current slot and latest
maintenance; adopted W/phase inputs are saved at scheduling, not reconstructed by readers.
Real 1.6 Harmony scheduling, UI-free debounce, shutdown/loading transitions and capture/feedback remain
native acceptance items. This local candidate does not install, publish, update the retained Dev pair,
or change the separate 0.9 line.

## Historical response-a001 volume candidate

The isolated responsiveness candidate (`dist/us06-ui-responsiveness-20261110/a001/USE-zh.md`)
built its then-current B source against the same fixed published FL rc2 Release. Both global-volume
bindings now invalidate only after the production setter's adopted volume changes; an optional
uncached readback preserves independent legacy sources without a new prerequisite. Live editing,
clamping/tolerance, the 0.35-second save owner and the maintenance/diagnostics fixes remain unchanged.
The [scoped analysis](development/ui-responsiveness-20261110.md) separates source paths, inherited
native timings and missing F03/F05 measurements. The pair includes exact Source Forms and dirty
diffs; the original maintenance a001-r2 remains a complete fallback. Native rendering/input and
performance were not run at that original delivery; later native comparisons are in the checkpoint below.

## Native-r3 performance checkpoint

The [current F06–F09 engineering record](development/ui-attack-20261110.md) owns the accepted engineering /
partial native scope, outstanding performance, next owner and local private evidence archive.
Use the fixed native-a001-r3 pair (`dist/usfl08-ui-attack-20261110/a001-native-r3/USE-zh.md`) and its
IDENTITY (`dist/usfl08-ui-attack-20261110/a001-native-r3/IDENTITY.json`), not pre-native `a001-r3` or
published rc2. Source Forms and compiler receipt belong to that immutable pair. The following focused
existing Host commands were run with its exact DLLs; they are not commands to execute during closeout.

From the US repository root, set `$HostExe` to the already-built fixed-FL consumer executable carrying
that pair and its platform doubles. The recorded local executable was under `host-native-r1` despite
containing native-r3 DLLs; directory names do not identify the carrier. Select affected entries:

```powershell
& $HostExe '--lane=ordinary getters'
& $HostExe '--lane=manifest'
& $HostExe '--lane=dynamic'
& $HostExe '--lane=SettingsWindowShellCarriesTheFailureContract'
& $HostExe '--lane=existing diagnostics'
```

The corresponding native-r3 logs (32/479/55/13/550 assertions) and actual build recipes are in the
private archive index (`dist/usfl08-ui-attack-20261110/handoff-evidence-local/INDEX.md`).
Spaces in `ordinary getters` and `existing diagnostics` are significant; using the log filename's
hyphens as lane names does not select those entries. Original source is
`tools/UniversalSqueakerKernelHostTests/Current/Program.cs`. These are platform-double checks, not native FPS.
The older `--lane=preservation` failure is retained in the archive: its old `set-tab=Packs` fixture fails
before the click, in both pre-native r2/r3. Do not weaken it or call the combined lane green.

## Retained accurate 1.6 Dev acceptance pair

The separate instrumented local pair is vc-us-a002-r2 (`dist/rw16-validation-closure-20261109/us-a002-r2/USE-zh.md`).
Keep it unchanged for Dev use and whole-pair recovery; its old local Release variant is not the published rc2 baseline above.
Its default `game-dev-pair` actually consumes the CO-cleared FL08 A002 Dev carrier (MVID
`bf3ca125-fb06-46a1-b3d5-52289260434e`) with a freshly compiled US Dev and the existing compiler-reference
receipt. Both Dev DLLs now have neutral CodeView paths and no observed personal-path text. The
ordinary `game-release-pair` reuses the accepted, unchanged US/FL Release files and evidence; it was
not rebuilt or rerun in this continuation. Both configurations are net472/x64 for accurate1.6.
The blocked `us-a002-r1` Dev is preserved as an intermediate, not relabelled as a finished candidate.

O5 separates the current production `packs-keyword`/`b-query` edit from an explicitly fixture-authored
field exercising the retained `search-text` registry/source contract. Original held-property,
Live-count, draft, palette/Host/editor identity, conflict, Cancel-zero and normalized request/read-model/
Accept-no-repeat assertions remain. The O5 sample supplies its existing complete pack facts; it does
not invent query counters or production normalization. The only earlier US product repair uses the
net472-compatible `String.Split(char[])` overload in Roster's pack-source projection. This continuation
changes no US product/fixture source, API, default, Live policy or use condition.

New Dev product/Host builds have zero warnings/errors; actual new-US/new-FL O5 passed32 and the original
manifest/bilingual-help/layout entry passed479, with compiler receipt and original staging gates passing.
Release retains r1's32/479 on its unchanged exact DLLs. These are product-DLL/platform-double checks,
not full Host-suite, game/input/IME acceptance or the original32-Host-pass sampling gate.
The evidence sheet (`dist/rw16-validation-closure-20261109/us-a002-r2/EVIDENCE-zh.md`) identifies actual
inputs, reuse and original failures. The candidate includes paired ZIPs, identities, current US Source
Form and separate FL Dev/Release Source Forms matching their actual build origins.

The A001 saving follow-up (`dist/rw16-validation-closure-20261109/us-a001-r1/EVIDENCE-zh.md`) retains
accepted SettingsMigration Release results: commit27/0 and ordinary133/0, with saving source/fixture
unchanged. FL's accepted independent checks retain their original inputs. PM selection and accurate1.6
rendering/input/IME/audio/lifetime, B-browse/A-record, Report continuity and original32-Host-pass/partial
conditions stay with their existing owners. Original a001-r2/r1/c3-dev/C4/r6 recovery pairs remain unchanged.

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
- Scripts and production MSBuild require an explicit carrier; no old sibling fallback remains.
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
reader so packaging does not retain loaded input assemblies. No Node runtime is required.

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

Current UI limits are in [the UI contract](openspec/specs/ui-consumption/spec.md); dated evidence is scoped in [history](history/README.md).
