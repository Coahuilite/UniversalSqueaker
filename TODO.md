# TODO

## 0.8.x embedded framework

### P0 · Embedded host compatibility

[Issue #11](https://github.com/Coahuilite/UniversalSqueaker/issues/11) supplies the independent-update scenario deferred at first release. Review it before Workshop publication. [D7](docs/specification.md#requirement-d7--交付与接入) still covers one matched build. A new compatibility baseline and its release number remain undecided.

- [x] [SR 1.0.0 and Worker without the official Mod](docs/archive/0.8/evidence.md#sr-与-worker-双宿主). Checked both load orders, separate settings and recovery. Mixed releases failed in both orders. With the official Mod enabled this SR build loads content only.
- [ ] Define which independently published builds can coexist. Trace [discovery and admission](docs/development/subsystems.md#接入与发现) on both sides of election. Separate the public author contract and native type identity from private management calls. Account for the first loaded locator, trusted images, protocol, API epoch, caller ranges and official entry identity. Evaluate the proposal to choose the highest admissible version in the largest compatible interval against the [current ranking](Source/UniversalSqueaker.Hosting/UsKernelSelector.cs).
- [ ] Specify a transition for existing hosts, including old loaders that cannot accept the new baseline. Preserve single binding, caller isolation, management and write authority. Define what can fail locally and how players identify and recover from a conflict before a window is available. [Adopt any contract change separately](docs/development/specification/changes.md).
- [ ] Verify the agreed combinations using delivered hosts in both orders, including standalone operation, independent updates, management takeover and removal, event delivery and preference recovery. Keep a real C# host active when testing takeover. A content-only route cannot establish that result.

### Retire audio fallback

**Maintainer decision.** Retire the entire audio fallback subsystem. Keep only Enable and Disable for playback. US will supply no built-in fallback audio, replacement table or automatic substitute pack. With no eligible sound from assigned packs, US stays silent. A pack may still explicitly reference a game sound. This is the target for a future change. [Current D6](docs/specification.md#requirement-d6--供音和动作竞争) and the [0.8.2 behavior](#after-08) remain the shipped baseline.

- [ ] **Kernel and Core.** Remove [final-table publication](Source/UniversalSqueaker.Kernel/RootAudioHost.cs), table-only admission, the extra audio pass and the [built-in, pack-backup and Remix selection paths](Source/UniversalSqueaker/Core/Audio/SqueakPoolRegistry.cs). Preserve ordinary weighted variants and action eligibility. Distinguish ordinary race and xenotype targeting from substitute sounds.
- [ ] **Authoring and integration.** Retire the internal root-audio bridge and mode-specific settings commands. Define how existing XML `fallbacks` and C# declarations load without contributing backup audio. These callers can run without a manager. Coordinate binary compatibility with [#11](https://github.com/Coahuilite/UniversalSqueaker/issues/11).
- [ ] **Official management.** Retire VF1 defaults, bundled fallback definitions, table editing, the `useFallbackTable` option and table-specific diagnostics in both UI paths. Account for [shared interface dependencies](docs/development/subsystems.md#官方管理端) before removing members. Keep the original player files, mappings and mutes recoverable. No automatic deletion or conversion.
- [ ] **Playback control.** Replace the mode selector with a single Enable / Disable switch. Enable uses regular assigned pack sounds only. Disable stops US playback, including sustained sounds, and retains assignments. Remove Vanilla, Fallback and Remix as user choices and runtime policies. Do not reintroduce Remix as an advanced toggle. Keep volume independent.
- [ ] **Upgrade and acceptance.** Decide how each saved mode and old XML declaration reads before changing [settings v1](docs/specification.md#玩家设置与升级). Avoid silently enabling packs for Vanilla or Disabled users. Check no-pack silence, ordinary assignments, old mutes, cold restart, and standalone and managed hosts. Revise D6, player entry points and guides with the approved transition.

### Delivery follow-up

**0.8.1 · [Workshop identity (#6)](https://github.com/Coahuilite/UniversalSqueaker/issues/6).** Keep the player and embedded packages together from build `dd86f64`.

- [x] [First stable delivery and local release rehearsal](docs/archive/0.8/evidence.md#081-正式交付). Keep Workshop descriptions in Markdown and derive each language before joining the two versions.
- [ ] On the next authorized push, check both hosted workflows for Node 24 execution and unchanged receipt visibility. On the next authorized stable release, verify the PR and draft publication steps against GitHub. Keep Steam upload and visibility under manual control.

- [x] With the local copy installed but disabled, Steam reproduced `NoValidCarrier` on the 0.8.0 test build. The same selection reached the menu with the official 0.8.1 kernel attached. The original subscription was restored after the check.
- [ ] Check duplicate installations of an embedded host and XML pack on Steam, including recovery of existing selections. Isolated runs verified normal host ownership and saved assignments across load orders without Steam's installation suffix.

- [x] **Visual assets.** Include the [Workshop preview](About/Preview.png) and [mod icon](About/ModIcon.png) in the player ZIP and Steam folder. Leave the embedded framework, RC2 tag and published RC2 ZIPs unchanged.

**[0.8.0 RC2](https://github.com/Coahuilite/UniversalSqueaker/releases/tag/v0.8.0-rc2) is a GitHub prerelease.** [Adopted specification](docs/specification.md) · RimWorld 1.7 / net10.0. [Frozen scope](docs/archive/0.8/design.md#首发边界) · [Decisions](docs/archive/0.8/p0.md) · [Implementation](docs/development/specification/implementation.md) · [Candidate evidence](docs/archive/0.8/evidence.md#原生-p1-候选收尾).

The native P1 candidate `5c8053a` excludes development features from `ec6c711`. RC2 `c511dc2` includes the follow-up D4 repair. The client results below refer to `5c8053a` unless another build is identified. [RC2 evidence](docs/archive/0.8/evidence.md#rc2-预发布) covers the actual release pair.

### Release target and stopping point

Engineering stages 2–5 and native P1 closeout are complete. These stages track work, separately from the P0/P1 acceptance priorities and the development features called P2/P3. The frozen candidate cycle ended at closeout. Keep its acceptance separate from subsequent work and flag scope changes before acting. Publishing, pushing, tagging and adopting a different contract require specific authorization.

- [x] **1. Runtime cost.** [Measured on 7db95bc](docs/archive/0.8/evidence.md#64-人聚落的状态重试与分配). Keep decisions, timing, audio ownership and public behavior intact.
- [x] **2. Sustainer lifetime.** Retire inactive owned slots for Pawns, Things and WorldObjects. Release references without a second native end. Preserve ordinary OneShot isolation, sustained fallback priority, source checks, late-sample handling and diagnostic meaning.
- [x] **3. Verification tools.** Share settings migration and reset builds, consolidate Core inputs for Kernel and OneShot, and audit the legacy UI fixtures against current consumers. Separate offline-only code where possible. Retain command entry points, isolated runs, numbered results, frozen data and the independent external author check.
- [x] **4. Authoring to Kernel.** Remove declaration reconstruction and positional condition-tree dependencies. Review shared compilation, retain assembly and BCL boundaries, public signatures, detached inputs and callback behavior.
- [x] **5. Settings and identity.** Remove unused proof/cache paths, reduce repeated serialization and keep legacy identity encoding isolated. Preserve writer authority, content checks, rollback, journal ownership, v1 readback and publication repair.
- [x] **Closeout.** Keep the native P1 pair built from clean `5c8053a` together. Record the scope, evidence, open decisions and disposition. This ends the current implementation plan. A later documentation commit does not identify a new build.

### Candidate results

- [x] **Delivery.** The player archive has four DLLs and the official requirement. The framework has three DLLs. Both have the expected manifests. All shared assemblies match, including Steam staging. The existing external author and Worker build against the extracted framework. All 28 existing verification groups passed.
- [x] **Discovery and takeover.** Observed one service attachment per launch with the Worker alone, both orders, an official manager using only the host's kernel and removal. A rejected offer and a refused caller had different outcomes. Official settings stayed separate from private choices.
- [x] **[Settings v1](docs/specification.md#玩家设置与升级).** With the previous file set aside, saved fresh assignments, nondefault volume and an override. A cold restart in the same directory retained a missing pack, an explicit empty choice and the other settings. File contention and retry were observed in the private editor and the official window.
- [x] **Lifetime and history.** Checked arrival, selection, cancelled exit, menu clearing, same-process reload, reused identity and loading the resulting save with Core only. The Worker arrival used an XML declaration. One visible result identifies the route and entry. It cannot establish the number of native invocations.
- [x] **[Native P1 window](docs/archive/0.8/evidence.md#玩家路径与边界).** Checked fallback-only editing, a read-only definition, low nonzero volume, removal of the last missing xenotype pack and clearing that child's tuning while race audio remained available. Checked return state, VF1 cancellation and restoration, pending edits, replacement and removal of author snapshots, cold readback and switching between the last event and state. Both English and Simplified Chinese were exercised.
- [x] **D6 evidence.** On this pair the official table supplied Ratkin Select, Move and Work. Preserve the [earlier moving-worker comparison](docs/archive/0.8/evidence.md#首发有声实机对照) separately. With the same mining Ratkin, Fallback chose Work from the assigned pack, Vanilla and Remix chose Move from the official table and Disabled produced no US dispatch. Gate 1 covers exact-target pack backups. Gates 27 and 34 cover authorization and stopping. These offline results have a different scope from the client runs.

### Remaining acceptance

Keep the [client plan](docs/archive/0.8/p0.md#快测计划) for evidence that can change a release decision. Batch related observations with a real caller. A missing observation stays open without creating a new feature, fixture or release requirement.

- [ ] **P0 hosting and lifetime.** Check a live C# declaration, two hosts contributing to the same target, a third-party veto of Pawn.DeSpawn and delayed callbacks with the affected callers. Preserve earlier held-item, view, WorldObject and sustained results. Recheck the original source under revocation and the exact-target backup with suitable material. Audible standalone output was not checked in this batch.
- [ ] **P0 write authority.** Check which caller owns each written file. A real revocation between queue and replacement, Scribe contention and publication failure after a successful commit need an actual caller or an existing failure record. Gate 35 covers publication-only repair without rewriting using doubles. The VF1 write has its own receipt.
- [ ] **P1 player experience.** Reserve audible playback, suitability, repetition, physical input and unassisted discovery for a person. Check Talking and Easter egg effects with qualifying material. Track [Chinese text wrapping at 1024 × 768](https://github.com/Coahuilite/UniversalSqueaker/issues/5) separately.
- [x] **Independent RC2 review.** The reviewer cleared the D4 blocker after rechecking the production paths and the new pair. Two live C# callers and independent third-party integration remain outside this evidence.
- [x] **GitHub prerelease.** Published the source tag and both matched ZIPs after history review. Both downloads match their local and server digests. The stable release and Workshop distribution remain separate decisions.

### Post-RC2 toolchain cleanup

- [x] Align offline tools and CI with the RimWorld 1.7 and .NET 10 build. Keep standalone OneShot and Reset entry points, separate Release and Dev invocations, isolated variants, the frozen inputs and the external author build. The [build guide](docs/build-and-debug.md) describes the current checkout. The published RC2 tag keeps its original build prerequisites.
- [x] Recheck both public downloads and all release tags after removing the unmatched remote `v0.5.0-rc1` reference. Its commit remains in the history of `v0.5.0-rc2`.
- [x] [Archive designs and evidence by version](docs/archive/README.md), consolidate pending work here and keep offline fixtures with their build owners. Leave the production source layout in place for 0.8.

### When to reorganize source

Reorganize only the code a future feature needs, as it enters development. Commit moves separately before changing behavior. Start with files owned by one assembly and check linked tool inputs. For shared files, compare what each project compiles under its own symbols. In particular, [SqueakerRuntime.cs](Source/UniversalSqueaker/Game/SqueakerRuntime.cs) exposes definitions to Authoring and runtime behavior to Kernel. Keep Core free of game types and preserve public type names, assembly identities, XML references, settings identities and the two package layouts.

### Recorded options outside this cycle

These are retained directions, with no implementation or release obligation this cycle.

- **Hearing distance chart.** If restoring the two draggable endpoints, start in the [native Output page](Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Playback.cs). Reuse the fade start and maximum distance settings behind its three presets and numeric fields. Extract the chart after its interaction is clear. A camera height illustration must leave the game's actual falloff unchanged.
- **Attribution.** The [64-colonist comparison](docs/archive/0.8/evidence.md#64-人聚落的状态重试与分配) measures allocations and game CPU at `7db95bc`. Isolate `ChooseAction` for misses, final tables and overlapping actions before attributing any speedup to selection. Reopen only for a material performance question.
- **Performance follow-up.** Revisit Work lookup by JobDef, ingestion lookup by actual recipient, compact fact storage, temporary DecisionInput collections and sound candidates grouped by domain/action/age only where a representative workload justifies the change. Preserve callback, draw and evaluation order. Profile large packs, work, combat, unrelated native audio and long-session memory/GC before broad speed claims. Reassess deeper audio hooks with evidence for late samples, fade-out, ownership and pool reuse. Keep the 10× and 100× ideas as hypotheses.
- **Creator tools.** Defer preset import and fine-grained numeric editing. The VF1 editor is out of scope under [fallback retirement](#retire-audio-fallback).

### Development beyond the frozen release

Use the versioned development pair for these features. Keep optional Icespar assets with their adapter and out of native acceptance.

- [ ] **[P2 session voices](docs/development/specification/implementation.md#本局角色配音).** Check the actual choice, receipt and sustained source after a rename, a personal override, inheritance, explicit exclusion, a mode switch, slot reuse and reload. Watch namesakes with different xenotypes. Confirm ordinary assignments and saved settings stay intact. Existing offline checks do not operate these controls.
  - When resuming P2, isolate session choices and their cleanup in Kernel. Tie them to the current game and actual pawn, keep them out of saves and v1 settings, and recheck the original sustained source without replay.
- [ ] **[P3 action lookup](docs/development/specification/implementation.md#从判定回查当前动作).** In the native view, find an older instance by name or full ID beyond the first 100 results. Switch from an event to a later state. Compare recorded and current sources, inherited defaults, snapshots and player overrides. Check race audio with distinct child tuning, including age or mood set by attribute and by `response` on different layers. Check pending publication, long IDs, return position, filters and unchanged selections.
  - When resuming P3, separate the recorded decision from the read-only lookup of current tuning. Reuse the live resolver. Inspection must leave history, selection and drafts intact and never trigger playback.
- [ ] **Optional sidebar.** If resuming adapter delivery, validate the layout with the corresponding SDK, then check switching, recovery, drafts and the development features in that build. These checks apply only to the optional package.
  - Isolate the adapter when reintroducing it. Share the settings session with the native window while keeping SDK references and resources optional. Preserve native fallback and a single settings writer.

### After 0.8

- [ ] **Spatial audio.** Explore richer spatial cues beyond the existing [native positioning and distance attenuation](Source/UniversalSqueaker.Kernel/WaylithAudio.cs). Judge the benefit by what players can hear during play.
  - Before adding an output path, separate spatial parameters from native sample handling. Keep Waylith in the adapter. Preserve camera sounds, ownership of late samples, fades and sustained cleanup. Leave unrelated game audio alone.
- [ ] **Lightweight digital audio workstation (DAW) for modulation.** Explore a focused editor for shaping and auditioning sound changes, building on [existing modulation rules](Source/UniversalSqueaker/Core/Responses/ResponseModulation.cs).
  - Once the editing model is clear, separate drafts and undo, preview playback, preset storage and runtime modulation before implementing the editor. Keep previews out of game cooldowns and active slots. Decide preset identity and versioning before sharing files with authors.
- **0.8.2 baseline for [fallback retirement](#retire-audio-fallback).** Retain the following evidence for migration and specification review.
  - [x] **0.8.2 interim patch · opt in to the final table.** In [Output → Fallback](docs/player-guide.md), the collapsed row shows the current choice. Expand it to see **Use fallback table**, the condition and the animal sound notice. Opening or closing the details leaves playback unchanged. The v1 field `useFallbackTable` defaults to false on fresh installs and upgrades. Resetting playback settings also turns it off. This is a deliberate exception to preserving missing-field behaviour. Keep assignments, exact pack backups, VF1 mappings and mutes. Vanilla and Remix still use the table. The table remains a last resort in Fallback when enabled. Treating it as a regular pack would let it compete with assigned voices.
  - **Native check, RimWorld 1.7.5041 rev1065.** With NewRatkinPlus and no Ratkin pack, 0.8.1 dispatched Select from the table. On the 0.8.2 development pair the same Ratkin switched between `NoBoundAudio` and `BuiltInFallback` at the same tick. Checked collapse, reopening, saved opt-in after restart, failed-save discard, reset, a Human pack and the other modes. English with no packs and Simplified Chinese with unrelated packs used the native window. The device was silent. See the [decision path](docs/development/specification/implementation.md#选不到声音先分清准入和供给).
  - [ ] Reconcile the candidate with D6, the native window and v1 defaults in an independent review before specification archival.
  - [x] **0.8.2 companion · [About and diagnostics](docs/player-guide.md#check-versions-and-report-an-issue).** Click the native title version to check the loaded kernel and provider separately from the player build. Copy diagnostics includes the current playback mode and the Fallback table preference. The preference alone does not establish which source supplied a response.
- [ ] **Compatibility for breaking changes.** Plan a separate compatibility module when a concrete breaking change identifies affected callers, input formats, migration and retirement conditions. Preserve existing bridges and the v1 baseline this cycle.
  - Isolate translation at the affected public boundary before shipping the first incompatible change. Specify who reads old data, how failure preserves the original and when the bridge can retire. Keep legacy rules out of routine selection and playback.

- [ ] Revisit [deferred proposals](docs/archive/0.8/p0.md#暂不开放) only for a concrete use. These include persistent per-instance assignments, custom assignment conditions, cross-rule cooldowns, dynamically generated built-in definitions and a shared rules editor. Start with [separate sound and tuning choices](docs/voice-packs-zh.md#用甲的录音和乙的调音) and the built-in `Sleep` action. Keep simple XML entry points.
- [ ] Preserve explicit zero, false, clear and inherit through journal replay if field-level editing is added. Existing writes replace entire rows. If field-level commands are added, discarding a window draft that changed pitch must preserve an external volume edit.
- [ ] Keep input simplification and high-level non-Pawn `Respond` and `Review` coverage open. Preserve explicit overrides and callback snapshots.

## Retained 0.7 acceptance

The unresolved settings, input, audio, lifetime, admission and diagnostic checks remain at `git show 5377bc7:TODO.md` under the 0.7 and open acceptance sections. All three independent review attempts were spent. Reopening that review requires separate authorization. No 0.8 result closes those checks. Earlier monolith and release evidence stays at `8509779:TODO.md`.
