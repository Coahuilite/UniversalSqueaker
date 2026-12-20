# Build and debug

**US 0.8.x development candidate · RimWorld 1.7 / net10.0 only.** Start with [a local check](#select-the-checks-affected-by-a-local-change), [build both packages](#build-the-official-mod-and-the-embedded-payload) or [compile the author examples](#compile-against-the-dll-the-author-receives). [Release is paused](release-runbook-zh.md). These instructions describe the source and scripts. See [open work](../TODO.md) for outstanding acceptance.

Run from the repository root with Git, PowerShell 7, Node.js 20+ and the .NET 10 SDK. The [offline suite](#node-script-workflow) also runs .NET 8 and .NET Framework 4.7.2 tools on Windows. These tool targets do not add game versions. Keep local references, logs and packages out of Git.

## Build the official Mod and the embedded payload

Set `$rw17` to the absolute directory containing **one** RimWorld 1.7 build’s `Assembly-CSharp.dll`, `UnityStubs.dll`, `RimWorld.dll` and `Waylith.dll`. [Native references](../Source/UsNativeReferences.props) use `Lib.Harmony` 2.4.2 for compilation where required unless you provide an explicit `0Harmony.dll` via `-p:Harmony17ArtifactPath=…` (packer option `--harmony17-artifact-path` or `-Harmony17ArtifactPath`). A missing explicit file is an error. Runtime Harmony is a separate prerequisite.

For a quick compile, build the Kernel and its project references. The [Core project](development/core-artifacts.md) also builds independently without game inputs.

```powershell
dotnet build Source/UniversalSqueaker.Kernel -c Release -p:UsRimWorldTarget=RimWorld17 "-p:RimWorld17Dir=$rw17"
```

**0.8 ships the native window only.** Use the [first-release revision](../TODO.md#p1-existing-player-and-author-paths) and omit `--icespar-root` / `-IcesparRoot`. Check `build=release-candidate-native` and the source commit in `version.txt`. The build label identifies the window variant. Check the revision separately because later development also builds the native window. The candidate has no `UsUI/`, `Layouts/US_Settings.xml`, `Defs/US_SettingsStyles.xml` or `Icespar.Validation.json`. Enabling Icespar for another mod does not switch this build to the sidebar.

For a loadable candidate, use [pack-dev](../scripts/pack-dev.mjs). It builds Release, inspects the DLLs and writes the identities required by [Hosting](development/bootstrap-preflight.md). Direct project builds omit that pairing. Choose a new path inside `dist/` for each attempt (default `dist/dev`). The output option isolates the delivery only. Builds share `dist/build/` and project intermediates, so serialize them in a checkout. If `NUGET_PACKAGES` is set, the packer also passes that directory as `RestoreSources`.

```powershell
$out = "dist/us08-$([guid]::NewGuid())"
node scripts/pack-dev.mjs --output-root $out --rimworld17-dir $rw17
```

The [PowerShell wrapper](../scripts/pack-dev.ps1) forwards to Node. Use `./scripts/pack-dev.ps1 -OutputRoot $out -RimWorld17Dir $rw17` as an alternative. Add `--zip` or `-Zip` to produce `UniversalSqueaker.zip` and `UniversalSqueaker.Framework.zip` beside the directories. Check the exit code and both completed directories before using either package. A failure can leave a partial directory.

| Directory under `$out` | What to use |
| --- | --- |
| `UniversalSqueaker/` | Official Mod. Keep the entire root, including `About/`, `LICENSE`, `version.txt`, content, `Assemblies/UniversalSqueaker.dll` and the shared framework. Its manifest names `OfficialStandalone` and `coahuilite.universalsqueaker`. |
| `UniversalSqueaker.Framework/` | Copy its **contents** into the host’s effective load folder. The `EmbeddedCarrier` manifest takes its identity from that host. The host supplies its own About, Mod entry, Harmony dependency and content. This directory alone has no Mod entry, management window or UI adapter. |

Both roots receive the same five framework DLLs. `Assemblies/` holds `UniversalSqueaker.Authoring.dll`, `UniversalSqueaker.Hosting.dll` and `UniversalSqueaker.RimWorld.dll`. `UsKernel/` holds `UniversalSqueaker.Core.dll`, `UniversalSqueaker.Kernel.dll` and a package-specific `UsKernelManifest.xml`. Preserve those paths and each manifest. There is no `1.7/` prefix in either delivery. The packer excludes game binaries, Harmony, FerriteLib and Icespar itself.

The official Mod takes tracked XML and PNG content from root `Defs/`, `Languages/`, `Patches/` and `Textures/` with the UI exceptions below. Check the staged files when adding assets. **Neither package supplies a voice pack.** Only the official delivery includes the [VF1 profile](../Defs/VF1_Ratkin_FallbackProfile.xml) and [sound declarations](../Defs/VF1_Ratkin_Voices.xml). These reference Core audio and require no bundled recordings. The profile is used only with a valid target race. Install the [separate XML example](examples/ResourcePack/) to exercise Core, own-mod and external resource references.

<a id="split-standalone-release-candidate-without-ferritelib"></a>

The embedded archive has five shared assemblies and its manifest. Verify the official profile Def, store, editor commands and page interface belong to the management assembly. A package that happens to contain no profile XML could still open a player file if the store remained in the service.

## Include the optional Icespar window

**Development only.** The optional adapter consumes the official page interface. The packer first builds the entry for that reference, then the adapter, then stamps the final entry with the adapter hash and module ID. Neither the core service nor an embedded host references the entry.

The optional build reports `build=development-icespar`. To include both windows, point `$icespar` to the Icespar **Mod directory** in one compatible SDK. The packer checks `1.7/Assemblies/Icespar.Core.dll` and `Icespar.RimWorld.dll` for Release, net10.0 and matching product and assembly versions. Use the validator from that SDK. The adapter uses `mode="blur"`, `WithCapturedDrag`, `WithPreviewText`, `LiveMove` and `ExecuteTracked`.

```powershell
$out = "dist/us08-ui-$([guid]::NewGuid())"
node scripts/pack-dev.mjs --output-root $out --rimworld17-dir $rw17 --icespar-root $icespar
```

The wrapper takes `-IcesparRoot $icespar`. Only the official Mod gains `UsUI/UniversalSqueaker.UI.Icespar.dll`, [the layout](../Layouts/US_Settings.xml), [styles](../Defs/US_SettingsStyles.xml) and [validation declaration](../Icespar.Validation.json). Keep the adapter outside `Assemblies/`. The management entry records the adapter digest and module ID. The player can enable one compatible `coahuilite.icespar` before US or leave it out to use the native UI. The loader checks ownership of the provider DLLs and leaves their API binding to the CLR.

When working on the sidebar, follow the selected SDK’s validation guide. For SDKs that include `Validate-Mod.ps1` beside the Icespar Mod directory, work from a writable copy. Set `$manifest` to the ordered load manifest for Harmony, the game’s `Data/Core`, the selected Icespar Mod, other active dependencies and US. Pass the staged Mod root.

```powershell
& (Join-Path (Split-Path $icespar) 'Validate-Mod.ps1') -GameRoot $rw17 -ModRoot "$out/UniversalSqueaker" -LoadOrder $manifest
```

Look for `effective / Valid` on the resolved layout. Check readability and input [in game](#read-the-pack-list-in-game).

**Only the native window opens after an update?** Try both launchers without Shift. A native-only build, Shift at launch or no enabled provider normally opens the native page. For a failed open, read the final field of `SettingsPageUnavailable`.

- For `IcesparProviderConflict`, check that [the loader](../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs) finds exactly one `Icespar.Core` and one `Icespar.RimWorld` assembly, both owned by the active `coahuilite.icespar` Mod.
- For `IcesparApiUnavailable` or `IcesparHostUnavailable`, check API availability or host startup, respectively.
- `Resolve` or `Open` identifies the stage. Check the exception type and the integrity of the staged US installation.

To verify a compatible upgrade, keep the packaged US, load order and settings fixed. Swap only Icespar,
restart, open the sidebar, edit a value and read it back through the other launcher. Recompiling US first
would hide a dependency on the original SDK build. Check the native window separately when a required API is missing.

## Read the pack list in game

When a game check is authorized, open the native window from a player entry in the packaged 0.8 candidate.
Check the widest output label, a long translated pack name and a missing assignment whose
only label is a technical key. Inspect both assignment states and both list orders. Open Actions
and return to the filtered list. Names, identifiers, status and actions must
remain distinct at normal text size. Check that the full key is reachable even if the summary
is short. A long unbroken key can overlap the status when an ordinary name still fits.

Assign and unassign a pack, reopen and verify the same target, then follow a real selection
through its receipt. Check an editable race without a pack and the current behaviour source
before and after a confirmed change. Revisit both recent events and later state decisions.

For a separate sidebar review, narrow the window with the mixer open, expand details and compare
the thumb with the first, middle and last marks. Check the widest percentage at normal size,
then reopen the editor to see the saved precision. Before rolling a sidebar build back to a writer
that lacks `moveWholeWindow`, turn off **Show the window while dragging** and save. Its default
is omitted. Older writers may reject unfamiliar fields.

## Compile against the DLL the author receives

After a successful pack, use the [external project](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj) from this checkout with the same `$rw17` and `$out`.

```powershell
$author = (Resolve-Path -LiteralPath "$out/UniversalSqueaker.Framework/Assemblies/UniversalSqueaker.Authoring.dll" -ErrorAction Stop).Path
dotnet build tools/UniversalSqueakerExternalAuthorTests -c Release -f net10.0 --no-incremental "-p:RimWorld17Dir=$rw17" "-p:UniversalSqueakerArtifactPath=$author"
```

The project checks the Authoring name and API epoch, then takes Hosting from the same directory. If the pack used an explicit Harmony DLL, append `"-p:Harmony17ArtifactPath=$harmony"` with that absolute file path. Otherwise the project uses `Lib.Harmony` 2.4.2.

The project compiles [notification](examples/DeclaredNotification.cs), [override](examples/CommittedOverride.cs) and [embedded host](examples/EmbeddedHost.cs) together. Keep Core and Kernel private.

`WorkerArrival` uses a Harmony postfix on `Pawn.SpawnSetup`. During play it attempts `example.worker/ColonyReady` once per `Game` instance, for the first newly spawned `Human` free colonist with `Awake() == true` and `Downed == false`. It skips `respawningAfterLoad` and calls where the original method did not run. A weak reference tracks the attempt without adding a saved `GameComponent`.

Compilation checks these source callers only. Discovery, binding, audible output and persisted preferences need separate evidence. [First-release acceptance](openspec/changes/us08-embedded-framework/p0.md#交付边界) excludes older caller binaries and mixed framework builds.

## Select the checks affected by a local change

Use the [P0 decisions](openspec/changes/us08-embedded-framework/p0.md) to interpret the [offline comparison](development/specification/kernel-evolution.md#d6-离线对照与交付). Check the actual action, supplying tier, entry and receipt together. Gate 17 covers independently eligible actions and audio tiers. Gates 18 and 19 resolve final native objects, including after XML conflicts. Child actions declare their own conditions. The [A4 failures](development/specification/kernel-evolution.md#离线结果和未覆盖范围) apply to that earlier revision.

Start at the [Kernel/Core caller map](development/specification/implementation.md#kernel-与-core).
For an XML example, start with **32**. Add **17** for declaration or decision changes, **1** for the selector, **30** for competing actions in Fallback, **33** for identity and **34** for game wiring. These tools compile production `Core/**/*.cs` directly. Gates 30, 33 and 34 use platform doubles.

| Gate in [verify-local](../scripts/verify-local.mjs) | Use it for | Where the evidence stops |
| --- | --- | --- |
| [1 · KernelTests](../tools/UniversalSqueakerKernelTests/Program.cs) · net472 | Selector behavior, byte-for-byte replay of the frozen routing corpus and determinism. Leave the corpus untouched. | Historical input keys do not define today's official action set. No game or session integration. |
| [17 · OneShotTests](../tools/UniversalSqueakerOneShotTests/Program.cs) · net472 | Action eligibility, clock deadlines, author declarations, audio selection and output receipts. | An independent domain in the selector does not demonstrate native admission. |
| [30 · AudioBindingTests](../tools/UniversalSqueakerAudioBindingTests/WorkCoreTests.cs) · net472 | `--work-core` includes the moving worker. With audio for Move only in the final table and Work only in an assigned pack, Fallback dispatches Work once. | Uses a supplied table and platform doubles. VF1 file publication, actual sound and other modes on that same pawn need separate evidence. |
| [32 · RefactorCoreTests](../tools/UniversalSqueakerRefactorCoreTests/Program.cs) · net8.0 | Neutral decisions, synchronous re-entry, four receipts, domain changes, save owner and author examples. | The output is supplied by the caller. A neutral decision does not establish a native host. |
| [33 · DomainAdapterTests](../tools/UniversalSqueakerDomainAdapterTests/Program.cs) · net8.0 | Actual `GameRuntimeView.ResolveContext` with supplied canonical identities, DLC state and exact Race/Xenotype inputs. | The fixture supplies the snapshot; it does not collect loaded Defs. |
| [34 · AudioBindingTests](../tools/UniversalSqueakerAudioBindingTests/RefactorThroughTests.cs) · net472 | `--refactor-through`: ordinary Select, Eat and Attack, declared notifications, retained owner and sustained authorization after a config change. Check the mode banner. | Harmony runs against doubles. This path does not include the despawn patch, a VF1 disk-to-selector transaction or real audio. |

```powershell
dotnet run --project tools/UniversalSqueakerKernelTests -c Release
dotnet run --project tools/UniversalSqueakerOneShotTests -c Release
dotnet run --project tools/UniversalSqueakerAudioBindingTests -c Release -- --work-core
dotnet run --project tools/UniversalSqueakerRefactorCoreTests -c Release
dotnet run --project tools/UniversalSqueakerDomainAdapterTests -c Release
dotnet run --project tools/UniversalSqueakerAudioBindingTests -c Release -- --refactor-through
```

For settings, [Gate 35](../tools/UniversalSqueakerSettingsMigrationTests/ModSaveCallerTests.cs) covers the save caller, write failure and publication repair with doubles. Include 3 for migration and folding, 2 for config copies and 36 for the public template. Gates 4 and 5 cover Release and Dev logging, 10 the licence, 12 UI logic and localization, and 18–31 the audio adapters and their failure cases. Settings and audio doubles cannot establish native Scribe or engine behavior.

## Node script workflow

The [verifier](../scripts/verify-local.mjs) runs offline groups **1–5, 10, 12, 17–36** by default. Offline means no game installation is needed. A normal restore may still contact package sources. Gates 2, 3 and 35 delete files in temporary fixtures. With permission, isolate those processes under a fresh directory.

```powershell
node scripts/verify-local.mjs --task-temp-dir "dist/fixtures-$([guid]::NewGuid())"
```

Without fixture permission use `--skip-temp-fixture-gates`. The affected groups are blocked, verification exits incomplete and native packaging cannot follow. `--no-restore` assumes the exact offline projects, SDK and properties have been restored. The normal runner reuses identical tool builds within a run, executes modes in separate processes and builds missing-target variants separately.

For **offline checks → native packaging → Gate 37**, run locally with a fresh output root. This is a separate route from packing alone.

```powershell
$out = "dist/verified-$([guid]::NewGuid())"
node scripts/verify-local.mjs --pack-dev --rimworld17-dir $rw17 --output-root $out --task-temp-dir "dist/fixtures-$([guid]::NewGuid())"
```

In the verifier, only `--pack-dev` accepts the native inputs, including optional `--harmony17-artifact-path` and `--icespar-root`. It requires restore and excludes CI mode and CI projection. Gate 37 compiles the [external project](#compile-against-the-dll-the-author-receives) against the newly staged framework after offline success. For ZIPs use the packer directly. The [PowerShell 7 wrapper](../scripts/verify-local.ps1) also requires Node and forwards `-PackDev`, `-RimWorld17Dir`, `-OutputRoot`, `-TaskTempDir`, `-Harmony17ArtifactPath`, `-IcesparRoot`, `-LogDirectory` and `-NoRestore` where applicable.

Inspect `dist/verify/<run>/summary.json`, `gate-NN.log` and, on failure, `verification-error.log`. Compare `scope`, `phase`, `verificationExit` and `notRunGateIds` before reporting a result. Use `--log-directory` for a fresh directory under `dist/`. Raw logs, optional local `--evidence-footer` output and recovery files stay local.

### Development CI is not the release acquisition path

[CI](../.github/workflows/ci.yml) runs the offline scope on Windows for pushes and pull requests targeting `main` or `0.8.x`. Its projection check covers only `ci-summary.json` and `verification.json`. Upload also requires the privacy step. No hosted coverage of native packaging, Gate 37, game loading or publishing is implied. See the [privacy procedure](push-privacy-gate.md).

## Focused game verification

Use the [short client plan](openspec/changes/us08-embedded-framework/p0.md#快测计划) to select evidence for the affected path. Reuse an existing observation when it still answers the question. Keep the exact delivered files and the caller DLL identifiable. When a client is needed, use the isolated graphical client and retain both configuration snapshots. Link receipts, audio and restart readback to the same input. Compile the current sample against the packaged API. Use the same framework build in the official Mod and all embedded hosts.

Only install and run candidates with authorization. Record the candidate, game build, loaded modules, language and UI scale without paths or raw logs. Enable Harmony before either host. Restart after replacing assemblies or admitting a new table-only race. Keep any external voice content fixed while comparing these expected behaviors.

- **Official only.** Open settings without Icespar. Assign a pack, save and reopen. Follow a real action through the selected clip, output receipt and audible response. A vanilla selection click alone is ambiguous.
- **Embedded host only.** Check `UsHost.Attach(content)` from the owning Mod, readiness, a real notification and a local preference across restart. The official Mod and its window should be unnecessary.
- **Together, in either order.** Look for one service and one dispatch. A healthy official manager should control settings while the embedded host yields. Check stale writes and incompatible contributions separately. Remove the official Mod and restart to check the previous local preference. [Hosting details](development/bootstrap-preflight.md) explain which status to read.
- **Session changes.** Check outstanding callbacks, recording targets and sustained audio at the menu before starting another game. Check direct game replacement separately. See [open work](../TODO.md) and [player-first settings](../AGENTS.md#player-first-settings-and-progressive-disclosure).

## Historical checks

Run [historical Gate 16](../scripts/verify-historical-inputs.ps1) separately with PowerShell 7 only when checking the archived stub inputs.

```powershell
./scripts/verify-historical-inputs.ps1
```

It compares five frozen source files under `tools/FerriteLib.Stubs/` with their recorded SHA-256 values. Keep the snapshot and expected hashes intact. It does not select a compiler dependency or validate the 0.8 framework.

<a id="monolith-with-ferritelib-separate-16-and-17-inputs"></a>

### Retired dual-target monolith

The monolith, RimWorld 1.6 production route, FL renderer and preview are retired from this checkout. For the historical dual-target inputs, Host lanes and procedures use `git show 6aa9de8:docs/build-and-debug.md` and the matching historical checkout. Preserve each target’s own compiler and runtime pair. Older build instructions cannot be applied here.

### Retained monolith checks

The historical PackCards Host case expected `pack-card-row-expand#us.sang`. Keep that unresolved case and the interrupted ConfigCopy run scoped to their original inputs. Current Gate 2 checks config copies independently.

### US06 Kernel maintenance candidate

For A001 r2 and its `Verse.Root.Update` maintenance questions, see the [original issue](development/specification/open-issues.md) and `git show 6aa9de8:docs/build-and-debug.md`. FL 0.8 dependency history and US 0.8.x product development are separate version lines.
