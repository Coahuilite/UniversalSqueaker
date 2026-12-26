# TODO

## 0.8.x embedded framework

### P0 kernel boundaries and host compatibility

**Next up is P0-2.** Retire audio fallback and address [#11](https://github.com/Coahuilite/UniversalSqueaker/issues/11) in one cycle. Independent hosts must work without the official Mod. Settle what crosses the [subsystem boundaries](docs/development/subsystems.md#基线前的接口清单) before freezing a compatibility baseline.

This is a plan. [D6](docs/specification.md#requirement-d6--供音和动作竞争), the [shipped playback behavior](#retire-audio-fallback) and [D7's matched-build limit](docs/specification.md#requirement-d7--交付与接入) remain the reference points. A release number, new compatibility promises and [proposed build checks](docs/development/subsystems.md#机械门禁提案) are open.

#### P0-1 Audit the current implementation

- [x] Trace discovery, settings, playback and management through the shipped assemblies. Private window commands share Authoring with host calls. Kernel carries management resources and installs a debug-menu patch. The pack-only pass still selects pack backups.
- [x] Establish the [SR 1.0.0 and Worker control](docs/archive/0.8/evidence.md#sr-与-worker-双宿主). Without the official Mod the matched pair bound and restored separate choices. Mixed releases failed in both orders. This covers startup and settings only.

#### P0-2 Decide the transition before removal

- [ ] Specify how `Vanilla`, `Fallback`, `Remix`, `Disabled`, omitted or invalid values and `useFallbackTable` behave on load, save, failure and restart. Cover a fresh install separately. Never silently activate assigned packs for Vanilla or Disabled users. Preserve [v1](docs/specification.md#玩家设置与升级) ownership, explicit empty choices, missing packs, overrides and mutes.
- [ ] Separate old XML `fallbacks`, compiled callers of `VoicePackDeclaration.Fallbacks` and hosts with an old locator. For each, state what remains readable, what requires rebuilding or replacing and how the user recovers. Settle ordinary race and xenotype targeting separately.
- [ ] **Exit** — Record the agreed migration rules and [review the proposed changes](docs/development/specification/changes.md) to D6, P1 and affected author and settings contracts. Identify checks that require retired behavior, including Gate 1's frozen corpus and Gate 30's table comparison. Resolve conflicts explicitly. Keep the corpus and thresholds intact.

#### P0-3 Retire audio fallback

- [ ] Keep only **Enable / Disable**. Remove [both backup paths and the old modes](docs/development/subsystems.md#回退退役) across declarations, admission, selection, sustained review and both windows. Remove VF1 defaults, editing, publication and table diagnostics. Leave existing profile files untouched. No replacement table or automatic substitute pack.
- [ ] **Exit** — Enable dispatches an eligible ordinary assignment, including a pack's explicit game sound. With no pack, only a pack backup or only an old table mapping, Enable stays silent. Disable blocks new playback, stops sustained output and preserves assignments and volume. Verify ordinary weights, priority and at most one dispatch per opportunity. Check managed reset and cold readback for both settings owners.

#### P0-4 Separate management from the service

- [ ] Move window commands, presentation and manager-only startup work behind a [private management interface](docs/development/subsystems.md#管理协议与运行时). Constrain Kernel build inputs. Preserve public declarations, native shells, event history, authorization, save receipts and retry.
- [ ] **Exit** — A standalone host can declare, notify, select and persist without official files, translations, browsing or menu patches. An official window change leaves the host contract intact. The native window works without Icespar. When supplied, the adapter shares its session and writer. Check discard, failed save, publication repair and restart.

#### P0-5 Establish the compatibility candidate

- [ ] After P0-3 and P0-4, define the supported combinations and [legacy upgrade route](docs/development/subsystems.md#兼容基线) for #11. Separate trusted image verification, public type identity, client ranges and manager compatibility. Compare the largest-overlap proposal with [current ranking](Source/UniversalSqueaker.Hosting/UsKernelSelector.cs) on admissible offers.
- [ ] Review the proposed D7 change before implementing it. Align packaging, offer authentication, election, post-election identity checks and management entry checks. Preserve the separation of provider, client and writer under D1 and D2.
- [ ] **Exit** — For each combination and load order, identify the first locator, accepted callers, selected provider, manager and writers. Distinguish a rejected offer, an isolated caller and an unsafe shared identity. A conflict must be diagnosable before a window opens. Never bind twice, bypass integrity checks or write defaults after failure.

#### P0-6 Verify delivered hosts

- [ ] **Independent hosts.** Compare both delivered ZIPs. Keep an already compiled caller alongside [Gate 37's fresh build](docs/build-and-debug.md#compile-against-the-dll-the-author-receives). Exercise one host alone, then two supported hosts without official US. Update one at a time. Verify matched builds and a supported mixed pair in both orders.
- [ ] **Legacy boundary.** Use SR 1.0.0 as shipped and Worker without official US, in both orders. Apply P0-5's expected result to the old loader. If that pair requires an upgrade, its safe refusal and recovery cannot establish successful coexistence.
- [ ] **Official management.** With official US, SR 1.0.0 loads content only. Keep a real C# host active. Check an XML pack, takeover in both orders, management when only the host supplies the kernel, refusal of unsafe official settings and recovery of private choices after removal.
- [ ] **Exit** — For supported pairs observe one service, actual C# events and output receipts, writes only by the current owner and recovery after restart. For rejected callers observe no registration or writes. An unsafe global conflict must leave files intact. Distinguish dispatch from hearing. Reconcile the candidate, [specification](docs/specification.md), player and author guides and build instructions before claiming new support. Publication is separate.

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

These gaps come from the frozen candidate. Use the [client plan](docs/archive/0.8/p0.md#快测计划) where evidence can change a release decision. A missing observation stays open without creating a new feature, fixture or release requirement.

- [ ] **Hosting and lifetime.** Carry the live C# declaration into [P0-6](#p0-6-verify-delivered-hosts). Two hosts contributing to the same target, a third-party veto of Pawn.DeSpawn and delayed callbacks still need their affected callers. Preserve earlier held-item, view, WorldObject and sustained results. Recheck the original source under revocation. Exact-target backup playback belongs to the old build only. Audible standalone output was not checked in this batch.
- [ ] **Write authority.** Check which caller owns each written file. A real revocation between queue and replacement, Scribe contention and publication failure after a successful commit need an actual caller or an existing failure record. Gate 35 covers publication-only repair without rewriting using doubles. The old VF1 write had a separate receipt.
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
- **Creator tools.** Defer preset import and fine-grained numeric editing. The VF1 editor retires in [P0-3](#p0-3-retire-audio-fallback).

### Development beyond the frozen release

Use the versioned development pair for these features. Keep optional Icespar assets with their adapter and out of native acceptance.

- [ ] **[P2 session voices](docs/development/specification/implementation.md#本局角色配音).** Check the actual choice, receipt and sustained source after a rename, a personal override, inheritance, explicit exclusion, a mode switch, slot reuse and reload. Watch namesakes with different xenotypes. Confirm ordinary assignments and saved settings stay intact. Existing offline checks do not operate these controls.
  - When resuming P2, isolate session choices and their cleanup in Kernel. Tie them to the current game and actual pawn, keep them out of saves and v1 settings, and recheck the original sustained source without replay.
- [ ] **[P3 action lookup](docs/development/specification/implementation.md#从判定回查当前动作).** In the native view, find an older instance by name or full ID beyond the first 100 results. Switch from an event to a later state. Compare recorded and current sources, inherited defaults, snapshots and player overrides. Check race audio with distinct child tuning, including age or mood set by attribute and by `response` on different layers. Check pending publication, long IDs, return position, filters and unchanged selections.
  - When resuming P3, separate the recorded decision from the read-only lookup of current tuning. Reuse the live resolver. Inspection must leave history, selection and drafts intact and never trigger playback.
- [ ] **Optional sidebar.** If resuming adapter delivery, validate the layout with the corresponding SDK, then check switching, recovery, drafts and the development features in that build. These checks apply only to the optional package.
  - Isolate the adapter when reintroducing it. Share the settings session with the native window while keeping SDK references and resources optional. Preserve native fallback and a single settings writer.

### After 0.8

The [0.8.2 playback baseline](#retire-audio-fallback) informs the current P0 transition. The following feature proposals stay deferred.

- [ ] **Spatial audio.** Explore richer spatial cues beyond the existing [native positioning and distance attenuation](Source/UniversalSqueaker.Kernel/WaylithAudio.cs). Judge the benefit by what players can hear during play.
  - Before adding an output path, separate spatial parameters from native sample handling. Keep Waylith in the adapter. Preserve camera sounds, ownership of late samples, fades and sustained cleanup. Leave unrelated game audio alone.
- [ ] **Lightweight digital audio workstation (DAW) for modulation.** Explore a focused editor for shaping and auditioning sound changes, building on [existing modulation rules](Source/UniversalSqueaker/Core/Responses/ResponseModulation.cs).
  - Once the editing model is clear, separate drafts and undo, preview playback, preset storage and runtime modulation before implementing the editor. Keep previews out of game cooldowns and active slots. Decide preset identity and versioning before sharing files with authors.
- [ ] **Compatibility for later breaking changes.** Consider a separate module once recurring migrations justify it. For current callers, [P0-2](#p0-2-decide-the-transition-before-removal) owns the input boundaries, original file protection and retirement conditions. Keep legacy rules out of routine selection and playback.

- [ ] Revisit [deferred proposals](docs/archive/0.8/p0.md#暂不开放) only for a concrete use. These include persistent per-instance assignments, custom assignment conditions, cross-rule cooldowns, dynamically generated built-in definitions and a shared rules editor. Start with [separate sound and tuning choices](docs/voice-packs-zh.md#用甲的录音和乙的调音) and the built-in `Sleep` action. Keep simple XML entry points.
- [ ] Preserve explicit zero, false, clear and inherit through journal replay if field-level editing is added. Existing writes replace entire rows. If field-level commands are added, discarding a window draft that changed pitch must preserve an external volume edit.
- [ ] Keep input simplification and high-level non-Pawn `Respond` and `Review` coverage open. Preserve explicit overrides and callback snapshots.

### Retire audio fallback

The work is tracked in [P0-3](#p0-3-retire-audio-fallback). These observations describe **0.8.2** for migration review.

- [x] In [Output → Fallback](docs/player-guide.md), expanding the row left playback unchanged. `useFallbackTable` defaulted to false on fresh installs, upgrades and reset. Enabling it allowed the table as a last resort. Pack backups remained eligible either way. Vanilla and Remix used the table independently. [About and diagnostics](docs/player-guide.md#check-versions-and-report-an-issue) distinguished the player build, kernel and carrier. The preference alone could not establish the actual source.
- [x] **RimWorld 1.7.5041 rev1065.** With NewRatkinPlus and no Ratkin pack, 0.8.1 dispatched Select from the table. On the 0.8.2 development pair the same Ratkin switched between `NoBoundAudio` and `BuiltInFallback` at the same tick. Checked collapse, reopening, saved opt-in after restart, failed-save discard, reset, a Human pack and the other modes. English with no packs and Simplified Chinese with unrelated packs used the native window. The device was silent. See the [decision path](docs/development/specification/implementation.md#选不到声音先分清准入和供给).
- [ ] Reconcile this interim change with D6, the native window and v1 defaults in independent review before specification archival.

## Retained 0.7 acceptance

The unresolved settings, input, audio, lifetime, admission and diagnostic checks remain at `git show 5377bc7:TODO.md` under the 0.7 and open acceptance sections. All three independent review attempts were spent. Reopening that review requires separate authorization. No 0.8 result closes those checks. Earlier monolith and release evidence stays at `8509779:TODO.md`.
