# TODO

## 0.8.x embedded framework

**P1 feature freeze.** The maintainer confirmed playback on the frozen P1 build. [Bootstrap and Framework separation](docs/archive/0.8/evidence.md#引导与运行期分工) at `c27d51b` retains US 0.8.6, Framework and SDK 0.8.7 and Bootstrap protocol 1. Next is the [distribution assessment](#p0-6-verify-delivered-hosts). Prerelease and key decisions remain paused.

### P1 author experience and open checks

#### P1-1 Review action identity and tuning

- [#5](https://github.com/Coahuilite/UniversalSqueaker/issues/5) · Native filter wrapping and the distinction between a dispatch, the game click and actual sound.
- [#9](https://github.com/Coahuilite/UniversalSqueaker/issues/9) · [Optional source fields](docs/voice-packs-zh.md#只改动作的概率和共享冷却), target lists, parent groups, search and explicit recommendation review. [Quiet Patrol](docs/examples/QuietPatrol/) demonstrates the complete path.
- [#11](https://github.com/Coahuilite/UniversalSqueaker/issues/11) · Same-generation hosts and [language reload](docs/framework-sdk-zh.md#主菜单切换语言). Older Bootstrap or SDK builds can still require restart or a host update. Keep legacy migration separate.

- [ ] **US lead.** Close [authoring](docs/development/specification/p1-authoring.md#双向核对) and [native review](docs/development/specification/p1-authoring.md#原版窗口与宿主复核) gaps with existing callers or obtain an explicit scope decision.

### Offline authoring project

**[#10](https://github.com/Coahuilite/UniversalSqueaker/issues/10) is a separate project, deferred this cycle.** The [example](docs/examples/SharedRecording/) and [recording workflow](docs/voice-packs-zh.md#同一条录音用于装备和闲置) are complete. Keep tools independent of the runtime.

- [ ] Generate existing XML from a recording inventory and action assignments. List uses per recording. Flag duplicate definitions, missing files and unused clips. Separate load errors from creative choices.
- [ ] Optionally use FFmpeg to check encoding, true peaks, duplicate content and loudness differences within a group. Audition by action with and without variant gain. Verify triggers and spatial mixing in the game.

### Next features

**P2 and P3 are paused.** No P4 or release date is scheduled. Historical [offline results](docs/archive/0.8/evidence.md#p1-到-p3-的离线核对) at `ec6c711` require native verification on resumption.

- [ ] **[P2 session voices](docs/development/specification/implementation.md#本局角色配音).** Resolve personal, namesake and ordinary choices per game and Pawn in Kernel, without persistence. Check rename, xenotypes, inheritance, exclusion, disable, slot reuse and reload. Observe sound, receipt and sustained source without replay.
- [ ] **[P3 action lookup](docs/development/specification/implementation.md#从判定回查当前动作).** Search past 100 instances by name or full ID. Compare event/state history with live read-only resolution of sources, inheritance, child tuning over race audio, age/mood layers, `response`, snapshots, overrides and pending publication. Retain long IDs, position, history, filters, selection and drafts. Never trigger playback.

### P0 kernel boundaries and host compatibility

#### P0-7 Configuration compatibility

7A–7C implemented in `c88da9f` (US 0.8.4, Framework and SDK 0.8.5). [7D remains open](docs/archive/0.8/evidence.md#p0-7-配置兼容).

- [ ] **SR maintainer · [autonomous round trip](docs/development/specification/p0-delta.md#自治-sr-卸载与装回-us).** Supply the same-generation build and a real writer for a non-default setting. Keep the binary and file unchanged except for player edits. Record election, ownership, readback and effect. Legacy SR, Worker and Companion cannot substitute. Leave SR source and sessions untouched.
- [ ] **US lead · [recovery and write authority](docs/development/specification/p0-delta.md#p0-7-双向核对).** Check a host without a view, a failing management entry, revocation between queue and replacement, Scribe contention and in-game publication failure after commit. Verify file ownership, same-window saved choice, last effective snapshot and publication-only retry. Gate 35 uses doubles.
- [ ] **US lead · [independent review](docs/development/specification/p0-delta.md#p0-7-审阅记录).** The third review stopped at `4452308`. Include the subsequent cache fix when review resumes with missing evidence.

#### P0-6 Verify delivered hosts

[Delivered hosts](docs/archive/0.8/evidence.md#同代成品和实际入口) cover SwitchManager removal and independent Worker dispatch.

- [ ] **Multi-product listening.** Hear both products on one subject, toggle one during sustained output from the other and check unrelated game sounds. Keep this separate from the completed [P1 playback check](docs/archive/0.8/evidence.md#实机试听).
- [ ] **Assess the maintainer’s distribution decision.** US takes responsibility for its own loading, compatibility, transparent candidate selection and failure recovery. It makes no security guarantees for players or the wider mod community. Publish SHA-256 digests for `UniversalSqueaker.Bootstrap.dll`, `UniversalSqueaker.Framework.dll` and the management entry `UniversalSqueaker.dll` on [the maintainer’s GitHub Releases](https://github.com/Coahuilite/UniversalSqueaker/releases). Show each loaded component’s version, origin and SHA-256 in the version view regardless of supplier. Assess the impact on existing hosts, signing requirements and the [release runbook](docs/release-runbook-zh.md) before implementation.

#### Specification review across P0

- [ ] Resolve [P0 evidence gaps](docs/development/specification/p0-delta.md#审阅记录), [7D](#p0-7-configuration-compatibility) and [P1 review](#p1-1-review-action-identity-and-tuning) within their respective scopes. Changing the [adopted specification](docs/specification.md) requires maintainer approval.

### Delivery follow-up

- [ ] **Optional Icespar sidebar.** Stay offline until provider and SDK are ready. Check layout, switching, recovery, drafts and development features separately. Share one settings session and writer, preserve native fallback and keep adapter resources optional.
- [ ] **Distribution.** On the next authorized push check both hosted workflows for Node 24 and visible receipts. On the next authorized stable release verify GitHub PR and draft steps. Keep Steam upload and visibility manual.
- [ ] **Steam duplicates.** Verify recovery of selections with duplicate embedded hosts and XML packs under Steam installation suffixes.
- [ ] **Optional Authenticode.** Evaluate [SignPath Foundation](https://signpath.org/terms) and [hosted builds](https://docs.signpath.io/trusted-build-systems/github) without uploading [private game references](Source/UsNativeReferences.props). If adopted, sign DLLs before Framework hashing and offline manifest signing.

### Remaining acceptance

Carry forward [frozen candidate gaps](docs/archive/0.8/evidence.md#原生-p1-候选收尾) only where evidence affects a decision. Write failures are tracked under [7D](#p0-7-configuration-compatibility).

- [ ] **External callers.** Check a third-party veto of `Pawn.DeSpawn` and a delayed sample reusing a retired source with affected callers. Two live C# callers and independent third-party integration remain outside RC2 evidence.
- [ ] **Player experience.** Listen for repetition and suitability. Check unaided discovery, physical input and Easter egg effects with qualifying material. The [Talking control](docs/archive/0.8/evidence.md#说话能力与基础概率) has a native contrast.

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
