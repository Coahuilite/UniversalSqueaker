# TODO

## 0.8.x embedded framework

**RimWorld 1.7 / net10.0 only.** [Current 0.8 design](docs/openspec/changes/us08-embedded-framework/design.md) · [Decisions and recovery](docs/openspec/changes/us08-embedded-framework/decisions.md) · [Implementation](docs/development/specification/implementation.md) · [Scoped native evidence](docs/development/specification/kernel-evolution.md). Candidate `18aa5ed` is a development build. Its [recording template](docs/examples/RecordedVoice/) accepts a folder of clips. The [XML-only example](docs/examples/ResourcePack/) exercises Core, local and third-party sound ownership. The official entry owns VF1 and observes the original per-race data. Keep release, contract adoption and game acceptance separate.

**[Release scope frozen](docs/openspec/changes/us08-embedded-framework/authoring-review.md#首发边界).** The [graphical client comparison](docs/development/specification/kernel-evolution.md#实机选包与退局) covers audible XML assignment and restart on `18aa5ed`. Publication remains on hold. Recheck affected outcomes on the files intended for delivery.

### P0 before publication

Use the [architecture review](docs/openspec/changes/us08-embedded-framework/architecture-review.md) to distinguish work already in scope from proposed decisions. Resolve the meaning of an exposed behavior before relying on it in the SDK. Changes to the frozen scope or an existing contract need explicit adoption.

- [ ] **Management and settings ownership first.** Retire the old `SqueakerMod` handle at declaration and management detection. Verify that a new settings identity leaves management eligibility intact, each owner uses its own file, and old data stays untouched. Review [ordinary caller and host write scope](docs/development/specification/open-issues.md#普通调用者与宿主写权) against actual callers before promising or changing write access.
- [ ] **Audio references and selection.** Resolve a sound by native Def name without requiring proof of provider ownership. Retain context checks, pack write ownership, source roles, playback modes and the original source of sustained audio. Recheck the recording template and action extensions with the delivered API.
- [ ] **Public behavior decisions.** Settle [action identity, inheritance, competition and saved intent](docs/openspec/changes/us08-embedded-framework/architecture-review.md#p0-公开契约). Compare omitted intervals with explicit zero and an unassigned scope with a deliberately cleared selection. Record the chosen behavior or version boundary before changing the implementation.
- [ ] **Host compatibility.** Establish the [supported combinations](docs/openspec/changes/us08-embedded-framework/architecture-review.md#同版本能否独立升级) on actual delivery builds. Distinguish eligible callers from the winning carrier. Check one binding and one response across load orders. Recompiling Worker does not establish compatibility with an existing host DLL.
- [ ] **Single-host settings.** Worker assignment, restart, official takeover and recovery were audible. Still observe `Queued` and the physical write count for one edit. Cover an incompatible caller and a stale queued edit at the write boundary.
- [ ] **Official defaults and eligibility.** The [Ratkin comparison](docs/development/specification/kernel-evolution.md#官方默认与玩家选择) covers `Select`, playback modes and fallback edit recovery. Check affected actions beyond `Select` if their bindings change. Keep the no-pack and manager-absent controls separate.
- [ ] **Session lifetime.** Follow [the remaining objects and sounds](docs/development/specification/open-issues.md#退回主菜单时结束本局) across cancellation, reload, replacement and departure. Keep the Core-only commitment-mode error separate from evidence about US cleanup.

### P1 existing player and author paths

- [ ] **Empty pack list and silence.** Remove the 0.7 requirement from the empty list in both languages and make clear that supported races can still have official sounds. Check native and Icespar views with no assignable pack. When globally disabled, distinguish the last recorded dispatch from the current reason for silence. Preserve history.
- [ ] **Author and player readback.** Check that shipped examples and both settings views agree with the effective pack and tuning sources. Verify the existing player journeys for 0.8. Keep [future conditional assignment](docs/openspec/changes/us08-embedded-framework/architecture-review.md#p1-现有入口) on the existing decision path when needed.
- [ ] **Presentation and cost.** Confirm the Icespar build paired for delivery, OS-level editing and gameplay timings. Reserve unassisted discovery, comfort, voice suitability and repetition fatigue for a person. Preserve the older pending player checks below at their stated scope.

### Release acceptance

- [ ] **Independent acceptance.** Reconcile the remaining observations at the precise candidate before adopting or publishing. The sample host is US-owned. Another product’s integration remains outside this repository.
- [ ] **Delivery.** Follow the [release runbook](docs/release-runbook-zh.md) for package identity, distribution, privacy, recovery and approval. The target date alone does not lift the hold.

### After 0.8

- [ ] **[P2](docs/openspec/changes/us08-embedded-framework/architecture-review.md#p2-增量开放).** Revisit conditional assignment, separate sound and tuning references, and shorthand for observed actions using the [identity cases](docs/openspec/changes/us08-embedded-framework/authoring-review.md#角色和实例). Keep the simple XML entry points.
- [ ] **[P3](docs/openspec/changes/us08-embedded-framework/architecture-review.md#p3-按需扩展).** Reconsider generated built-in Defs, durable instance selection and editor expansion only for concrete users. A universal rule language remains exploratory.
- [ ] Keep field-level editing separate from existing whole-row replacements. Any future shortcut must respect the agreed write scope and preserve explicit zero, false, clear and inherit through journal replay.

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
