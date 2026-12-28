# TODO

## 0.8.x embedded framework

### P0-7 Configuration compatibility

**Implementation is in the local development pair at `c88da9f`. 7D remains open alongside [P1](#p1-author-experience).** US 0.8.4 ships Framework and SDK 0.8.5 for RimWorld 1.7. [Evidence by revision](docs/archive/0.8/evidence.md#p0-7-配置兼容) separates native runs, offline checks and static review. [Specification adoption remains on hold](docs/development/specification/p0-delta.md#p0-7-审阅记录).

- [x] **7A · Define the baseline.** Seal P0-7 rev1 separately from P0-2 rev2. Reproduce the failed switch save on `72adb06`. Record the [first compatible builds](docs/framework-sdk-zh.md), v2 settings and format 1 / semantics 1 snapshots. A preserved extension alone cannot establish its effect.
- [x] **7B · Restore independently of the UI.** Restore and publish before initializing official controls. Route source interpretation through the elected service. Keep older services on the grammar they understand. Distinguish a new installation from a failed read and allow recovery of the affected domain.
- [x] **7C · Limit edits to their intended fields.** Merge official changes at the affected address. Add SDK `QueueFields` and `CommitFields` alongside the existing whole-row operations. Preserve unedited values and refuse unsafe replacements. Keep queueing, physical save and runtime publication distinct.
- [ ] **7D · Verify delivered callers.** The [autonomous SR round trip](docs/development/specification/p0-delta.md#自治-sr-卸载与装回-us) remains mandatory. The host maintainer must provide an authorized, same-generation autonomous package with a real writer and a non-default optional value whose effect can be observed. Keep the SR binary and file unchanged between starts except for player edits. Record election, ownership, readback and effect at every step. [SR 1.0.0](docs/archive/0.8/evidence.md#分阶段对照) is a legacy control. Neither Worker nor Companion establishes SR compatibility.

**Remaining US verification.** The US lead owns the [open conditions](docs/development/specification/p0-delta.md#p0-7-双向核对). Use an actual host without a view and a failing management entry to verify independent recovery. Check loss of write authority and an in-game publication failure after commit, including the saved choice in the same window, the last effective snapshot and publication-only retry. The last independent observation covered `4452308`. The subsequent cache correction still needs independent review when the gate resumes. Keep Icespar offline and leave SR source and sessions untouched.

### P1 author experience

The local P1 authoring pair is `87ce1b1` for RimWorld 1.7, US 0.8.5 with Framework and SDK 0.8.6. The [earlier native P1 window](#candidate-results) belongs to the frozen release. [P0-7 host acceptance](#p0-7-configuration-compatibility), [listening and release checks](#p0-6-verify-delivered-hosts) and [specification adoption](#specification-review-across-p0) remain separate.

#### P1-1 Review action identity and tuning

See the [author examples and implementation paths](docs/development/subsystems.md#作者接入), [development changes](docs/development/specification/p1-authoring.md) and [native results](docs/archive/0.8/evidence.md#p1-目标动作调参). The maintainer approved the three optional fields together for implementation. The published contract is unchanged.

- [x] **[Issue #9](https://github.com/Coahuilite/UniversalSqueaker/issues/9).** Keep action identity, eligibility, intervals, vocal requirements and competition semantics. `Lift` has its own notification. Existing `UsActionDef` names remain `chance`, `checkShared` and `writeShared`.
- [x] **[Recommended behavior](https://github.com/Coahuilite/UniversalSqueaker/issues/9#issuecomment-8037514843).** Assigning a pack and choosing a behavior source are separate. A source affects the target across packs. Preserve explicit choices and player overrides. Review Pawn list visibility separately from action identity.
- [x] **[Issue #10](https://github.com/Coahuilite/UniversalSqueaker/issues/10) recording example.** [Shared Recording](docs/examples/SharedRecording/) at `ad71914` uses one clip for `Equip` and `Call` with distinct weights and volume. [Native records](docs/archive/0.8/evidence.md#p1-作者示例) cover dispatch, cold readback and removal. The [offline tools](#delivery-follow-up) remain separate.
- [x] Describe how to [select and repair a source](docs/development/specification/p1-authoring.md#选择与修复) and keep overrides, missing sources and the full action catalog reachable. Preserve action identity when organizing the list.
- [x] **[Quiet Patrol](docs/examples/QuietPatrol/).** Support `chance`, `checkSharedCooldown` and `writeSharedCooldown` independently on a named action in a chosen target source. Check defaults, zero and false, cancellation, cross-pack dispatch, an absent source, an older reader and writer, re-upgrade, inheritance and independent Worker operation. Keep [pack-specific probability](docs/development/specification/p1-authoring.md#两个等权包会怎样) and the [view proposals](docs/development/specification/p1-authoring.md#选择与修复) separate.
- [ ] **[Contract review](docs/development/specification/p1-authoring.md#双向核对).** Keep formal adoption on hold. The US lead owns outstanding evidence for rejected declarations, mixed clocks, target inheritance, optional extension handling and failure outcomes. Reuse appropriate existing callers when available. The source-only findings do not establish native coverage.

### Delivery follow-up

- [ ] [#10 · Offline authoring tools](https://github.com/Coahuilite/UniversalSqueaker/issues/10). Consider generation, validation and auditioning separately from the recording example, alongside the [modulation editor](#after-08).
- [ ] [#5 · Native Chinese text wrapping](https://github.com/Coahuilite/UniversalSqueaker/issues/5). Revisit the original 1024 × 768 UI when working on the native view. Keep the optional Icespar adapter offline until it is ready.
- [ ] **Language change during a session.** Investigate the [`HostInactive` result](docs/archive/0.8/evidence.md#冷启动降级及跨宿主) after switching from English to Simplified Chinese in the main menu. Reproduced on both `c88da9f` and `5ae280c`. A fresh start in Chinese worked on the new pair. Keep the original settings and verify the owning host before any repair.
- [ ] **After P0** — Evaluate [SignPath Foundation](https://signpath.org/terms) for Authenticode on official DLLs. Check [GitHub-hosted build requirements](https://docs.signpath.io/trusted-build-systems/github) against the [native references](Source/UsNativeReferences.props) without uploading private game files. If adopted, sign binaries before hashing the final Framework and signing its manifest offline. This is optional and independent of P0 admission.

### P0 kernel boundaries and host compatibility

**P0-1 through P0-6 produced a local development candidate.** [Issue #11](https://github.com/Coahuilite/UniversalSqueaker/issues/11) and playback retirement share this cycle. Product build `72adb06` is official US 0.8.3 with Framework 0.8.4 and Bootstrap protocol 1. `cb16891` only improves Worker feedback. [Candidate evidence](docs/archive/0.8/evidence.md#p0-开发候选) distinguishes the final packages, earlier comparisons and open limits. **Formal adoption remains on hold.** No new release, Workshop upload or issue closure.

#### P0-1 Audit the current implementation

- [x] Trace the original loader, shared authority and two backup paths. Keep the [legacy SR 1.0.0 and Worker controls](docs/archive/0.8/evidence.md#sr-与-worker-双宿主). The old matched pair worked. With mixed releases, either load order failed before the consumer could use the service.

#### P0-2 Decide the transition before removal

- [x] Seal [rev2](docs/development/specification/p0-2.md#已确认的产品决策). Bootstrap owns stable public identities and one election. The elected Framework contains Kernel and Core. Files and presentation belong to products.
- [x] Adopt [product autonomy](docs/development/specification/p0-2.md#运行域与配置归属), explicit delegation, a shared writer for replacement managers of one product, and simultaneous playback across domains. Keep one dispatch per opportunity per domain.

#### Specification review across P0

- [x] Reconcile the P0-2 rev2 delta for P0-1 through P0-6 with repository guidance, author and player instructions, existing gates and independent observations. Preserve the old corpus and baseline. See the [two-way review](docs/development/specification/p0-delta.md#现有约束与证据). [P0-7](docs/development/specification/p0-delta.md#p0-7-双向核对) has a separate review.
- [ ] Before adopting the candidate as a new specification, resolve the [remaining evidence boundaries](docs/development/specification/p0-delta.md#审阅记录) and obtain adoption authority. Keep [the current specification](docs/specification.md) intact until then.

#### P0-3 Retire audio fallback

- [x] Remove final tables, VF1, pack backups and mode selection. Retain the ordinary catalog, explicit game sounds, weights, overrides, silence when unassigned and Enable / Disable. Keep old private tables untouched.
- [x] Preserve file owners and the original v1 bytes on first authorized conversion. Verify assignment, volume and cold readback. Keep the [0.8.2 behavior](#retire-audio-fallback) as migration evidence only.

#### P0-4 Separate management from the service

##### P0-4A Isolate runtime domains

- [x] Route native observations to eligible domains and targeted notifications to their origin. Isolate snapshots, effective settings, cooldowns, scheduling, history, sustained slots and output bindings. Share native hooks, physical resources and canonical identities.
- [x] Compare the same Pawn and Move opportunity, independent cadence, simultaneous sustained sounds and disabling only one product. Check object and world selection plus a return to menu and reload. See [runtime ownership](docs/development/subsystems.md#运行域隔离).

##### P0-4B Move persistence and management to products

- [x] Move loading, migration, saving, recovery, editing and presentation out of the shared service. Validate the caller and proposed runtime snapshot in Framework. Publish the initial configuration per product without waiting for other products.
- [x] Check the [three public boundaries](docs/development/subsystems.md#管理协议与运行时) with a standalone host, explicit delegation, withdrawal, replacement, restart and independent recovery. A future-format official file paused only its own domain. The replacement shared US settings and retained the assignment.

#### P0-5 Establish the compatibility candidate

- [x] Verify each offer independently. Deduplicate, exclude ambiguous builds, rank by host coverage, version and signed build time, then admit each caller. Keep official US and carrier identities out of ranking. Check actual package contents, signing channel and Bootstrap identity.
- [x] Run the [existing local checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change), native packaging and Gate 37 against the delivered SDK and Bootstrap. Check the separate offline CI receipt. Development signatures cover this evidence.

#### P0-6 Verify delivered hosts

- [x] Keep Companion precompiled. Check both load orders with Worker, its newer field and capability, and the older C# notification and callback. Verify sole-host use, partial admission, exclusion of damaged offers, signed rebuild order, ambiguity, independent file recovery and nonblocking access to the menu and a save.
- [x] Use the original SR 1.0.0 package for the legacy boundary. Its conditional official-US path contributes content only. Crossing loader generations still requires a coordinated upgrade.
- [x] Check native UI, same-opportunity dispatch and sustained ownership in the [delivered combinations](docs/archive/0.8/evidence.md#同代成品和实际入口). Keep independent settings after withdrawing delegation and retain official state when removing SwitchManager.
- [ ] **Audible acceptance** remains open. The isolated game had no audio device. On an audio-capable client, listen for both products on the same subject, then disable and re-enable one while the other sustains. Confirm normal game sounds remain unaffected. Reuse the recorded dispatch results.
- [ ] **Release trust** remains open. The maintainer supplies reviewed public keys and an offline signed release candidate before any release claim. Verify the actual files through the [release procedure](docs/release-runbook-zh.md). Do not distribute development trust as production trust.

### Prior deliveries and open follow-ups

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

- [ ] **Hosting and lifetime.** [P0-6](#p0-6-verify-delivered-hosts) adds two hosts on one target, a live C# declaration and selective sustained cleanup. A real third-party veto of Pawn.DeSpawn and a delayed sample reusing a retired source still lack direct runtime evidence. Revisit with an affected caller.
- [ ] **Write authority.** Check which caller owns each written file. A real revocation between queue and replacement, Scribe contention and publication failure after a successful commit need an actual caller or an existing failure record. Gate 35 covers publication-only repair without rewriting using doubles. The old VF1 write had a separate receipt.
- [ ] **P1 player experience.** Reserve audible playback, suitability, repetition, physical input and unassisted discovery for a person. Check Talking and Easter egg effects with qualifying material.
- [x] **Independent RC2 review.** The reviewer cleared the D4 blocker after rechecking the production paths and the new pair. Two live C# callers and independent third-party integration remain outside this evidence.
- [x] **GitHub prerelease.** Published the source tag and both matched ZIPs after history review. Both downloads match their local and server digests. The stable release and Workshop distribution remain separate decisions.

### Post-RC2 toolchain cleanup

- [x] Align offline tools and CI with the RimWorld 1.7 and .NET 10 build. Keep standalone OneShot and Reset entry points, separate Release and Dev invocations, isolated variants, the frozen inputs and the external author build. The [build guide](docs/build-and-debug.md) describes the current checkout. The published RC2 tag keeps its original build prerequisites.
- [x] Recheck both public downloads and all release tags after removing the unmatched remote `v0.5.0-rc1` reference. Its commit remains in the history of `v0.5.0-rc2`.
- [x] [Archive designs and evidence by version](docs/archive/README.md), consolidate pending work here and keep offline fixtures with their build owners. Leave the production source layout in place for 0.8.

### When to reorganize source

Reorganize only the code a future feature needs, as it enters development. Commit moves separately before changing behavior. Start with files owned by one assembly and check linked tool inputs. For shared files, compare what each project compiles under its own symbols. See the [current compilation boundaries](docs/development/subsystems.md#目标交付). Keep Core free of game types and preserve public type names, assembly identities, XML references, settings identities and the two package layouts.

### Recorded options outside this cycle

These are retained directions, with no implementation or release obligation this cycle.

- **Hearing distance chart.** If restoring the two draggable endpoints, start in the [native Output page](Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Playback.cs). Reuse the fade start and maximum distance settings behind its three presets and numeric fields. Extract the chart after its interaction is clear. A camera height illustration must leave the game's actual falloff unchanged.
- **Attribution.** The [64-colonist comparison](docs/archive/0.8/evidence.md#64-人聚落的状态重试与分配) measures allocations and game CPU at `7db95bc`. Isolate `ChooseAction` for misses, final tables and overlapping actions before attributing any speedup to selection. Reopen only for a material performance question.
- **Performance follow-up.** Revisit Work lookup by JobDef, ingestion lookup by actual recipient, compact fact storage, temporary DecisionInput collections and sound candidates grouped by domain/action/age only where a representative workload justifies the change. Preserve callback, draw and evaluation order. Profile large packs, work, combat, unrelated native audio and long-session memory/GC before broad speed claims. Reassess deeper audio hooks with evidence for late samples, fade-out, ownership and pool reuse. Keep the 10× and 100× ideas as hypotheses.
- **Creator tools.** Defer preset import and fine-grained numeric editing. The VF1 editor retires in [P0-3](#p0-3-retire-audio-fallback).

### Development beyond the frozen release

Use the versioned development pair for these features. Icespar stays offline until the provider is ready. Keep it out of native acceptance.

- [ ] **[P2 session voices](docs/development/specification/implementation.md#本局角色配音).** Check the actual choice, receipt and sustained source after a rename, a personal override, inheritance, explicit exclusion, disabling playback, slot reuse and reload. Watch namesakes with different xenotypes. Confirm ordinary assignments and saved settings stay intact. Existing offline checks do not operate these controls.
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

- [x] In [Output → Fallback](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/docs/player-guide.md), expanding the row left playback unchanged. `useFallbackTable` defaulted to false on fresh installs, upgrades and reset. Enabling it allowed the table as a last resort. Pack backups remained eligible either way. Vanilla and Remix used the table independently. [About and diagnostics](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/docs/player-guide.md#check-versions-and-report-an-issue) distinguished the player build, kernel and carrier. The preference alone could not establish the actual source.
- [x] **RimWorld 1.7.5041 rev1065.** With NewRatkinPlus and no Ratkin pack, 0.8.1 dispatched Select from the table. On the 0.8.2 development pair the same Ratkin switched between `NoBoundAudio` and `BuiltInFallback` at the same tick. Checked collapse, reopening, saved opt-in after restart, failed-save discard, reset, a Human pack and the other modes. English with no packs and Simplified Chinese with unrelated packs used the native window. The device was silent. See the [decision path](docs/development/specification/implementation.md#选不到声音先分清准入和供给).
- [x] Record the D6 and v1 differences in the [candidate review](docs/development/specification/p0-delta.md#现有约束与证据). Formal adoption is tracked above.

## Retained 0.7 acceptance

The unresolved settings, input, audio, lifetime, admission and diagnostic checks remain at `git show 5377bc7:TODO.md` under the 0.7 and open acceptance sections. All three independent review attempts were spent. Reopening that review requires separate authorization. No 0.8 result closes those checks. Earlier monolith and release evidence stays at `8509779:TODO.md`.
