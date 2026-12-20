# TODO

## 0.8.x embedded framework

**RimWorld 1.7 / net10.0 only.** [0.8 design](docs/openspec/changes/us08-embedded-framework/design.md) · [P0 decisions](docs/openspec/changes/us08-embedded-framework/p0.md) · [Implementation](docs/development/specification/implementation.md) · [D6 comparison and packages](docs/development/specification/kernel-evolution.md#d6-离线对照与交付) · [A4 client observations](docs/development/specification/kernel-evolution.md#p0-实机对照). Use [P1 `8dee350`](docs/development/specification/kernel-evolution.md#首发原版窗口) for native-only client acceptance. The A4 packages predate D6.

**[Release scope frozen](docs/openspec/changes/us08-embedded-framework/authoring-review.md#首发边界).** Publication remains on hold. Reuse the [earlier playback comparison](docs/development/specification/kernel-evolution.md#实机选包与退局) within its scope. Use the [short client plan](docs/openspec/changes/us08-embedded-framework/p0.md#快测计划) only for questions the affected files and existing observations cannot answer.

### P0 before publication

The [architecture review](docs/openspec/changes/us08-embedded-framework/architecture-review.md) describes the earlier baseline. The Worker ran alone, through managed takeover in either order and after removal. File contention, automatic retry, one physical save and restart readback were observed. [D5](docs/openspec/changes/us08-embedded-framework/p0.md#作者能依赖哪些含义) settles the scope of the eating phase condition.

[D7](docs/openspec/changes/us08-embedded-framework/p0.md#交付边界) limits first-release support to one framework build across hosts. [Older binaries and mixed builds](docs/development/specification/kernel-evolution.md#哪些组合能工作) remain development observations only.

The [D6 B comparison](docs/development/specification/kernel-evolution.md#d6-离线对照与交付) now distinguishes assigned Work from final-only Move. All 27 offline groups completed, including the 15 that stopped on A4. The official and embedded packages share the same five framework DLLs. The Worker compiled against that delivery.

- [x] **[D6 moving worker](docs/development/specification/kernel-evolution.md#首发有声实机对照).** At tick 307 the same mining Ratkin dispatched Work once from the assigned pack in Fallback. Vanilla and Remix each dispatched Move once from the official table. Disabled produced no US dispatch during the walk.
- [ ] **Other [D6 guarantees](docs/openspec/changes/us08-embedded-framework/p0.md#回退与动作竞争).** Reconcile exact-target pack backups, continued authorization of the original source and operation without official content against their own evidence. The mining comparison covers none of these.
- [ ] **Save boundaries.** The native adapter owner should use an actual caller or existing failure record to verify revocation between queue and replace, a busy Scribe frame, and a native post-commit publication failure. Source checks cover authority and busy frames. Publication repair without another write has evidence from doubles. A locked file exercises a different failure.
- [ ] **Session lifetime.** Verify [cancelled departures and late callbacks](docs/development/specification/open-issues.md#退回主菜单时结束本局) when an affected caller is available. Preserve the existing cancellation, view change, held item, world object, reused ID, sustained handle and menu observations. Ordinary reloads do not force a late callback.
- [ ] **Same-build coexistence and isolation.** At candidate acceptance, distinguish a rejected kernel offer from a rejected caller. Check one service, eligible contributions and protected settings regardless of load order. A4 and the [P1 client run](docs/development/specification/kernel-evolution.md#原版窗口实机对照) covered one Worker with an XML notification. P1 observed official management in both orders with different content enabled. Multiple distinct embedded hosts remain unverified. The C# declaration example has compilation evidence only.
- [ ] **Cost and acceptance.** For a release performance claim, measure the actual `ChooseAction` path on the delivery candidate, including a pack miss with a final table and overlapping actions. The short process-level timings of the intermediate build cannot establish Kernel cost or long-session resource behavior.
- Keep the Core-only commitment-mode return error separate from US lifetime evidence.

### P1 existing player and author paths

The first 0.8 delivery uses the [native settings window](docs/development/specification/implementation.md#设置从哪打开由谁保存) only. Build `8dee350` without the optional SDK. Check the source revision in addition to the native label, then use the framework from that same build. The adapter and automatic fallback remain available for separate development builds. Full VF1 editing, preset import and detailed per-action numeric editing stay outside native delivery.

The [P1 client observations](docs/development/specification/kernel-evolution.md#原版窗口实机对照) cover the English native window, both host orders, XML assignment, action inheritance, save and cold readback, missing race pack removal, event and state history, and Worker dispatch. RW Harness used null audio and Harmony 2.4.2.0 on 1.7.5041. The [audible client run](docs/development/specification/kernel-evolution.md#首发有声实机对照) used Harmony 3 on 1.7.5028.

- [x] **Ratkin playback.** On `8dee350`, with both installed packs unassigned, Select used the official guinea pig sound. With a recorded XML pack assigned, the same pawn used that pack before and after a cold restart. Disabled left the game click. The [run without an installed voice pack](docs/development/specification/kernel-evolution.md#官方默认与玩家选择) used `18aa5ed`.

- [ ] **Open, assign and return.** Check an empty list with fallback only and an editable packless race. After removing the last missing xenotype pack, clear existing tuning on the original child while race audio remains available. Retain search, filters and position through this path. Keep unrelated definitions read-only.
- [ ] **Tune and save.** Read an existing volume below 0.1% and above zero without rounding or rewriting it. Check the effect of Talking and Easter egg switches on eligible sounds. Restore one muted fallback. Verify the target, cancellation and confirmation of a source change with pending edits. Check snapshot replacement and clearing, retained packs and overrides, retry and restart readback. Distinguish publication repair from the independent VF1 receipt.
- [ ] **Explain silence.** The [Worker](docs/examples/EmbeddedHost.cs) notification on a normal drop-pod arrival has dispatch evidence only. When that path needs a client, match the actual sound to the recorded action, domain, entry and field sources. Check the host's save failure, pending write and publication indicators when the corresponding conditions occur. Keep [offline placeholders](docs/voice-packs-zh.md) separate from playable packs.
- [ ] **Presentation and cost.** Check other window sizes, Chinese layout, long identifiers, physical input and gameplay timings. Reserve unassisted discovery, comfort, voice suitability and repetition fatigue for a person. Preserve older pending player checks below at their stated scope.

### Release acceptance

- [ ] **Independent acceptance.** Reconcile the remaining observations at the precise candidate before adopting or publishing. The sample host is US-owned. Another product’s integration remains outside this repository.
- [ ] **Delivery.** Keep the [reviewed ZIP pair](docs/release-runbook-zh.md#首发候选交付核对) together. Review the recorded raw ZIP scan finding, confirm the public source and license location, choose the distribution channel and obtain explicit authorization. Recheck the final outgoing history and actual downloads at their respective steps.

### Development beyond the frozen release

The [development build](docs/development/specification/kernel-evolution.md#首发原版窗口) at `f1d84d4` includes the review fixes and both features below. Keep it separate from the first delivery. Pair each official package with its own framework and batch client work.

- [ ] **[P2 session voices](docs/development/specification/implementation.md#本局角色配音).** Check the actual choice, receipt and sustained source after a rename, a personal override, inheritance, explicit exclusion, a mode switch, slot reuse and reload. Watch namesakes with different xenotypes. Confirm ordinary assignments and saved settings stay intact. Existing offline checks do not operate these controls.
- [ ] **[P3 action lookup](docs/development/specification/implementation.md#从判定回查当前动作).** In the native view, find an older instance by name or full ID beyond the first 100 results. Switch from an event to a later state. Compare recorded and current sources, inherited defaults, snapshots and player overrides. Check race audio with distinct child tuning, including age or mood set by attribute and by `response` on different layers. Check pending publication, long IDs, return position, filters and unchanged selections.
- [ ] **Optional sidebar.** If resuming adapter delivery, validate the layout with the corresponding SDK, then check switching, recovery, drafts and the development features in that build. These checks apply only to the optional package.

### After 0.8

- [ ] Revisit [deferred playback and authoring proposals](docs/openspec/changes/us08-embedded-framework/p0.md#暂不开放) only for concrete player needs. No replacement fallback pack or missing-pack policy has been selected.

- [ ] **[P2 proposals](docs/openspec/changes/us08-embedded-framework/architecture-review.md#p2-增量开放).** Revisit provider-defined roles, separate sound and tuning references across actions and shorthand for observed actions using the [identity cases](docs/openspec/changes/us08-embedded-framework/authoring-review.md#角色和实例). Start from the [existing independent voice and tuning choices](docs/voice-packs-zh.md#用甲的录音和乙的调音) and the built-in `Sleep` action. Keep the simple XML entry points.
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
