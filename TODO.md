# TODO

## 0.8.x embedded framework

**RimWorld 1.7 / net10.0 only.** [Current 0.8 design](docs/openspec/changes/us08-embedded-framework/design.md) · [Decisions and recovery](docs/openspec/changes/us08-embedded-framework/decisions.md) · [Implementation](docs/development/specification/implementation.md) · [Scoped native evidence](docs/development/specification/kernel-evolution.md). Candidate `18aa5ed` is a development build. Its [recording template](docs/examples/RecordedVoice/) accepts a folder of clips. The [XML-only example](docs/examples/ResourcePack/) exercises Core, local and third-party sound ownership. The official entry owns VF1 and observes the original per-race data. Keep release, contract adoption and game acceptance separate.

**[Release scope frozen](docs/openspec/changes/us08-embedded-framework/authoring-review.md#首发边界).** Prioritize the following outcomes on a named candidate. Recheck affected evidence when the deliverable changes.

- [ ] **First audible response.** With a real XML pack, select the same eligible visible colonist with the pack off and on. Save through the official UI, restart and read back the choice. Match the selection to the actual action, pack, sound, dispatch and process recording. Listen to both clips. Separate a vanilla click and any fallback from the chosen greeting. The headless notification only established no dispatch.
- [ ] **Close the confirmed author and settings gaps.** Retire the old `SqueakerMod` handle at declaration and management detection. Verify fresh settings without rewriting old data. Resolve a sound by native Def name without requiring proof of provider ownership. Retain valid context checks and pack write ownership. Confirm existing action extensions and the recording template with the delivered API.
- [ ] **Single-host settings.** In the Worker example assign its own pack, observe `Queued`, confirm one physical save, reopen after restart and verify that the runtime uses the selected audio. Repeat while management is installed, then remove it. Retain the private preference. Cover an incompatible caller and a stale queued edit at the actual write boundary.
- [ ] **Official defaults and eligibility.** With the actual race provider present, compare the 0.7 and 0.8 default profiles in game. Edit a fallback from the official UI, retain the original document on failure and confirm actual selection on the next eligible action. Keep the unassigned control and the manager-absent control separate.
- [ ] **Session lifetime.** Confirm [return to menu](docs/development/specification/open-issues.md#退回主菜单时结束本局), commitment-mode exit, direct reload, new game and canceled departure. Include held items, WorldObjects, sustained audio and late callbacks. Verify a new save contains no US component marker and loads with the framework absent.
- [ ] **Presentation and cost.** Check native and Icespar settings, failure recovery, OS-level input and gameplay timings. Reserve unassisted discovery, comfort, voice suitability and repetition fatigue for a person. Preserve the older pending player checks below at their stated scope.
- [ ] **Independent acceptance.** Reconcile the remaining observations at the precise candidate before adopting or publishing. The sample host is US-owned. Another product’s integration remains outside this repository.
- [ ] **Delivery.** Follow the [release runbook](docs/release-runbook-zh.md) for package identity, distribution, privacy, recovery and approval. The target date alone does not lift the hold.

### After 0.8

- [ ] Revisit [assignment and editor proposals](docs/openspec/changes/us08-embedded-framework/authoring-review.md#后续设计备忘) when a real author or player task requires them. Keep the [identity cases](docs/openspec/changes/us08-embedded-framework/authoring-review.md#角色和实例). Defer a unified rule schema, built-in Def generation, per-instance assignment and editor expansion.
- [ ] Resolve [ordinary caller and host write scope](docs/development/specification/open-issues.md#普通调用者与宿主写权) before adding any field-patch shortcut. Existing edits must still preserve explicit zero, false, clear and inherit through journal replay.

## Retained 0.7 acceptance

The [0.7 split candidate](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md) includes the settings implementation from `ac0a09e`. Player acceptance and release remain open. Use [affected checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change), not a monolith result.

### Settings work on 0.7.x

Start with the [player and creator journeys](AGENTS.md#player-first-settings-and-progressive-disclosure). Numbers refer to the playtest report at `git show 47342f7:TODO.md`. Completed work is in Git; keep only unresolved decisions and checks here.

- [ ] **Independent acceptance.** The [review](docs/development/specification/kernel-evolution.md#独立观察覆盖了什么) covered the source at `94c7dcd`, not the repairs. All three attempts are spent. Do not repeat them. A new observation needs separate authorization, verified isolation and one frozen pair. Match actions to the screen and disk for assignment, removal, filtering, mute, interrupted edits, consecutive drags and resize.
- [ ] **04 · Confirm the scope of removal.** Forget only the confirmed target–pack pair after the race is unloaded. Keep this distinct from removing a missing pack on a loaded race. Neither dormant definitions nor unbound audio authorize automatic cleanup. Verify the other choices and tuning survive reinstall.
- [ ] **24 · Check consistency without hints.** A player can assign a pack, change listening distance and explain silence without creator tools. A creator can tune the selected object or edit its fallback table and return to the same list position. Matching controls should predict the same action without a tooltip.

### In-game checks still open

- [ ] **01 · Editing and recovery.** Check physical Enter, composition, Escape and a real live handoff. Submit a valid edit once to its original target. Rejected input needs local retry or cancellation. Check discard with another caller’s pending edit. Distinguish reported content failure from an unavailable host on the world map. Shift reopening is not a live transfer.
- [ ] **02, 06, 27 · Window recovery.** Watch both drag modes in motion and cancel each. Verify the fixed reset action at minimum size, Ctrl-open offscreen and after a scale change. Reset geometry alone, preserving drafts and sound settings.
- [ ] **14, 19 · Captured numeric drag.** Check the round thumb and single live value at 0/50/100%, including resize and movement outside the rail. Release commits once, Escape or lost capture cancels. Immediately drag back. If movement is lost after a presentation gap, compare the last receipt, input, request and file on one fixed pair. Other controls keep their own preview rules.
- [ ] **Long lists and language changes.** Clear a query after scrolling deep in the same list. Check logging choices after switching languages and reopening.
- [ ] **26 · Listen in game.** Check fade start, maximum distance and the final spatial mix. Dispatch, file readback and nonzero source samples do not prove what the player heard.
- [ ] **Object lifetime.** Follow a held item across carriers, then verify confirmed departure and sustained release.

### Player troubleshooting and instance tracing

[Design](docs/openspec/changes/us06-unified-subject-and-embedded/design.md#同一次响应两个诊断问题) · [Connection points and gaps](docs/development/specification/implementation.md#拆分版诊断接入检查). The scope below is for the next phase. The split Kernel already exposes recent decisions; it does not ship the monolith's recorder.

- [ ] **Preserve the reason an opportunity stopped early.** Capture known refusals before a response session exists. Distinguish an unobserved action, an entry refusal and a settled decision. A previous success must not explain a later refusal.
- [ ] **Answer “Why no sound?” in both settings views.** Show the affected object and action, separate the last event from current settings, and link to the relevant fix without changing it. Cover simultaneous off and muted states, inherited action volume and unavailable audio. Never claim a dispatched request was audible.
- [ ] **Trace one live instance outside settings.** Start from the game or hand off the exact instance after the settings modal closes normally. Support Pawn, other Things and WorldObjects before their first decision. Opening only observes. Pinning or browsing B must not change game selection or redirect a recording of A.
- [ ] **Record the actual path, independent of logging.** With Dev mode and detailed logs off, compare a dispatched response and a blocked one. Explain the choices, skipped work, output and settlement. Keep maintenance separate. Observation must not sample facts again or change random draws, cooldowns or playback.
- [ ] **Stop, release and share safely.** Show loss and truncation in bounded history. Check close, target loss, map or world context changes and game replacement. Copy only on request from a frozen revision; a failed copy leaves the evidence available.

## Open work and acceptance

- [ ] **0.7 subject admission.** On each authorized game target, verify the final loaded Def, cross-database ambiguity, unsupported host, partially usable audio vs a completely unbound pack, and an already installed author comp. Check the player warning and the surviving pack's actual selection separately.
- [ ] **Check despawn in each game target.** The split candidate now defers cleanup until departure is confirmed. With a later patch vetoing despawn, check the same session, deadlines, membership and sustained sound. Then allow departure and check that the sound ends once. See the [source finding and native acceptance conditions](docs/development/specification/open-issues.md#despawn-被取消时的会话寿命).
- [ ] **Native acceptance** — the runtime owner verifies RW1.7 audio, rendering, UI interaction (including physical input, focus and IME), lifecycle and any performance claim on the exact 1.7 pair. Keep the outstanding RW1.6 native configuration, rendering/input, audio and diagnostic checks at their [retained scope](docs/development/monolith-ui-zh.md). Build, stub and prior native results retain their original scopes.
- [ ] **Neutral model coverage** — the neutral model and independent author entry points remain supported. High-level `Respond` and `Review` for non-Pawn subjects still have an [evidence gap](docs/development/specification/open-issues.md#内核检查覆盖).

## Paused: optimization and tooling

- [ ] **Simplify the response inputs.** Trace the same selection through a sampled frame and a direct `DecisionInput`. Identify which values can have one owner without losing explicit caller overrides or changing the snapshot seen by callbacks. Check the [combined Core and Kernel size](docs/development/specification/kernel-evolution.md#为什么每次响应少做了事代码却多了) separately from work per response.
- [ ] **Establish the 0.8 release path.** Reuse the [split package and external caller](docs/build-and-debug.md#compile-against-the-dll-the-author-receives). The [script review](docs/development/specification/kernel-evolution.md#为什么全量验证不能替代拆分包检查) identifies which checks belong to the FL monolith and which restores run unnecessarily.

## Retained monolith and release evidence

The prior 1.6 hosted CI, legacy PackCards Host issue and 0.6 release pairing remain historical work under `8509779:TODO.md`. The current 1.7 checkout has no monolith release workflow. Do not apply the previous publication procedure to these development outputs.
