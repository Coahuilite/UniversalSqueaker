# TODO

## 0.8.x embedded framework

Local RimWorld 1.7 build `87ce1b1` pairs US 0.8.5 with Framework and SDK 0.8.6, Bootstrap protocol 1. P1 authoring is implemented. [P0 and P1 adoption](#specification-review-across-p0) remains on hold.

### Next features

P2 and P3 are the remaining numbered features. No P4 or release date is scheduled. Track [delivery work](#delivery-follow-up) and [longer-term options](#after-08) separately. Use `ec6c711` and the [offline results](docs/archive/0.8/evidence.md#p1-到-p3-的离线核对) as historical references. Verify both features on the current native client.

- [ ] **[P2 session voices](docs/development/specification/implementation.md#本局角色配音).** Resolve personal, namesake and ordinary assignments in Kernel. Scope choices to the current game and actual Pawn. Keep saves and persistent settings unchanged. Check rename, different xenotypes, inheritance, exclusion, disable, slot reuse and reload. Verify the chosen sound, receipt and sustained source without replay.
- [ ] **[P3 action lookup](docs/development/specification/implementation.md#从判定回查当前动作).** Find an older instance beyond 100 results by name or full ID. Switch between event and state. Compare history with the live resolver's read-only result, including sources, inherited defaults, child tuning over race audio, layered age/mood attributes and `response`, snapshots, overrides and pending publication. Check long IDs and return position. Preserve history, filters, selections and drafts. Never trigger playback.

### P1 author experience and open checks

#### P1-1 Review action identity and tuning

[#9](https://github.com/Coahuilite/UniversalSqueaker/issues/9) · [Quiet Patrol](docs/examples/QuietPatrol/) demonstrates optional `chance`, `checkSharedCooldown` and `writeSharedCooldown` on a named action in a chosen target source. [Shared Recording](docs/examples/SharedRecording/) covers the recording example for [#10](#delivery-follow-up). See [native results](docs/archive/0.8/evidence.md#p1-目标动作调参). [Pack-specific probability](docs/development/specification/p1-authoring.md#两个等权包会怎样) and [view proposals](docs/development/specification/p1-authoring.md#选择与修复) remain separate.

- [ ] **US lead · [D1–D5](docs/development/specification/p1-authoring.md#双向核对).** Obtain native evidence from suitable existing callers or seek an explicit scope decision. Suggested opportunities below do not change acceptance.

| Opportunity | Open P1 checks |
| --- | --- |
| P2 | Mixed clocks, activity, retries, uncertain receipts and sustained playback |
| P3 | Race to xenotype inheritance, isolation of parent and child actions, Talking rejection, `Explain` and history |
| #10 or an earlier native caller | Malformed and out-of-range values, invalid clock checks |
| P0-7 | Older `SourceDescriptions`, unrelated unknown extensions, unauthorized player or preset edits and failure paths |

### P0 kernel boundaries and host compatibility

#### P0-7 Configuration compatibility

7A–7C implemented in `c88da9f` (US 0.8.4, Framework and SDK 0.8.5). [7D remains open](docs/archive/0.8/evidence.md#p0-7-配置兼容).

- [ ] **SR maintainer · [autonomous round trip](docs/development/specification/p0-delta.md#自治-sr-卸载与装回-us).** Supply an authorized same-generation host with a real writer and an observable non-default option. Keep the binary and file unchanged except for player edits. Record election, ownership, readback and effect at each step. Legacy SR 1.0.0, Worker and Companion cannot establish this. Leave SR source and sessions untouched.
- [ ] **US lead · [recovery and write authority](docs/development/specification/p0-delta.md#p0-7-双向核对).** Check a host without a view, a failing management entry, revocation between queue and replacement, Scribe contention and in-game publication failure after commit. Verify file ownership, same-window saved choice, last effective snapshot and publication-only retry. Gate 35 uses doubles.
- [ ] **US lead · [independent review](docs/development/specification/p0-delta.md#p0-7-审阅记录).** The third review stopped at `4452308`. Include the subsequent cache fix when review resumes with missing evidence.

#### P0-6 Verify delivered hosts

The [delivered combinations](docs/archive/0.8/evidence.md#同代成品和实际入口) cover SwitchManager removal and independent Worker dispatch. The isolated client had no audio device.

- [ ] **Listening.** On a client with audio, hear both products on one subject, disable and re-enable one while the other sustains, and check unrelated game sounds.
- [ ] **Release trust.** The maintainer supplies reviewed public keys and an offline signed candidate. Verify the actual files against the [runbook](docs/release-runbook-zh.md). Development signatures cover local builds only.

#### Specification review across P0

- [ ] Resolve [P0 evidence gaps](docs/development/specification/p0-delta.md#审阅记录), [7D](#p0-7-configuration-compatibility) and [P1 review](#p1-1-review-action-identity-and-tuning) within their respective scopes. Changing the [adopted specification](docs/specification.md) requires maintainer approval.

### Delivery follow-up

No fixed sequence. Revisit each item when its dependencies are met.

- [ ] **Language switching.** Investigate [`HostInactive`](docs/archive/0.8/evidence.md#冷启动降级及跨宿主) before P2 if possible. Main-menu English to Simplified Chinese reproduced on `c88da9f` and `5ae280c`. Chinese cold start worked on the latter. Preserve settings and identify the owning host first.
- [ ] **[#5 native wrapping](https://github.com/Coahuilite/UniversalSqueaker/issues/5).** Recheck Chinese at 1024 × 768 when editing the native view.
- [ ] **[#10 offline authoring](https://github.com/Coahuilite/UniversalSqueaker/issues/10).** Evaluate generation, validation and auditioning alongside the [modulation editor](#after-08).
- [ ] **Optional Icespar sidebar.** Stay offline until provider and SDK are ready. Check layout, switching, recovery, drafts and development features separately. Share one settings session and writer, preserve native fallback and keep adapter resources optional.
- [ ] **Distribution.** On the next authorized push check both hosted workflows for Node 24 and visible receipts. On the next authorized stable release verify GitHub PR and draft steps. Keep Steam upload and visibility manual.
- [ ] **Steam duplicates.** Verify recovery of selections with duplicate embedded hosts and XML packs under Steam installation suffixes.
- [ ] **Optional Authenticode.** Evaluate [SignPath Foundation](https://signpath.org/terms) and [hosted builds](https://docs.signpath.io/trusted-build-systems/github) without uploading [private game references](Source/UsNativeReferences.props). If adopted, sign DLLs before Framework hashing and offline manifest signing.

### Remaining acceptance

Carry forward [frozen candidate gaps](docs/archive/0.8/evidence.md#原生-p1-候选收尾) only where evidence affects a decision. Write failures are tracked under [7D](#p0-7-configuration-compatibility).

- [ ] **External callers.** Check a third-party veto of `Pawn.DeSpawn` and a delayed sample reusing a retired source with affected callers. Two live C# callers and independent third-party integration remain outside RC2 evidence.
- [ ] **Player experience.** A person must judge playback, suitability, repetition, physical input and unaided discovery. Check Talking and Easter egg effects with qualifying material.

### After 0.8

Unscheduled options. Revisit each when there is a concrete use.

- **Audio.** Explore audible spatial improvements beyond [native positioning](Source/UniversalSqueaker.Kernel/WaylithAudio.cs). Preserve camera sounds, fades, late samples and ownership. A hearing-distance chart could reuse the native controls without changing falloff.
- **Creator tools.** Explore a lightweight [modulation](Source/UniversalSqueaker/Core/Responses/ResponseModulation.cs) DAW. Separate drafts, undo, previews, preset storage and runtime playback. Keep previews out of cooldowns and active slots. Define preset identity and versioning before sharing. Defer import and fine-grained editing.
- **Compatibility and editing.** Consider a migration module only for recurring breaking changes. If field-level journal replay replaces whole rows, preserve zero, false, clear and inherit. Discarding pitch edits must keep external volume changes.
- **Author APIs.** Consider simpler inputs and non-Pawn `Respond` and `Review` with explicit overrides and callback snapshots. [Deferred proposals](docs/archive/0.8/p0.md#暂不开放) include persistent instance assignments, conditions, cross-rule cooldowns, dynamic definitions and a shared rules editor.
- **Performance and layout.** Reopen profiling for representative workloads. [Earlier measurements](docs/archive/0.8/evidence.md#64-人聚落的状态重试与分配) cannot isolate `ChooseAction`. Move only feature-relevant files separately from behavior changes. Check [compilation boundaries](docs/development/subsystems.md#目标交付), public identities and package layouts.

### Implementation milestones

[0.8.1 delivery](docs/archive/0.8/evidence.md#081-正式交付) · [RC2](docs/archive/0.8/evidence.md#rc2-预发布) · [P0-1 through P0-6](docs/archive/0.8/evidence.md#p0-开发候选) (`72adb06`, US 0.8.3 / Framework 0.8.4). P0-3 retired final tables, VF1, pack backups and mode selection. For the 0.8.2 baseline and full former checklists use `git show 84d50d5:TODO.md`.

#### P0-2 Decide the transition before removal

[Rev2 decisions](docs/development/specification/p0-2.md#已确认的产品决策) cover Bootstrap election, product autonomy, delegation and migration.

#### P0-4A Isolate runtime domains

[Runtime ownership](docs/development/subsystems.md#运行域隔离) separates per-product decisions, cooldowns, history and sustained output.

#### P0-4B Move persistence and management to products

[Management boundaries](docs/development/subsystems.md#管理协议与运行时) assign files, recovery and presentation to products. Framework validates callers and snapshots.

## Retained 0.7 acceptance

See `git show 5377bc7:TODO.md` for unresolved 0.7 checks and `8509779:TODO.md` for earlier evidence. All three independent review attempts were spent. Reopening requires separate authorization. No 0.8 result closes those checks.
