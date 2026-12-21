# TODO

## 0.8.x embedded framework

**Publication on hold.** RimWorld 1.7 / net10.0. [Frozen scope](docs/openspec/changes/us08-embedded-framework/design.md#首发边界) · [Decisions](docs/openspec/changes/us08-embedded-framework/p0.md) · [Implementation](docs/development/specification/implementation.md) · [Current evidence](docs/development/specification/kernel-evolution.md#08x-开发候选).

This branch stages the native P1 delivery from the work through `ec6c711`. Keep P2 and P3 on the development line. The [versioned development pair](docs/development/specification/kernel-evolution.md#版本目录和设置基线) at `c338b96` includes P2 and P3. The [native P1 runs](docs/development/specification/kernel-evolution.md#原版窗口实机对照) at `8dee350` predate the new layout. Neither is the final release candidate. Preserve valid results and batch only unresolved, material questions using the [client plan](docs/openspec/changes/us08-embedded-framework/p0.md#快测计划).

### Release target and stopping point

Finish engineering stages 2–5 and close out the native P1 candidate. These stages track work, separately from the P0/P1 acceptance priorities and the development features called P2/P3. Flag any request that would cross this boundary to the maintainer before acting on it. End this cycle after closeout. Publishing, pushing, tagging and adopting a different contract require specific authorization.

- [x] **1. Runtime cost.** [Measured on 7db95bc](docs/development/specification/kernel-evolution.md#64-人聚落的状态重试与分配). Keep decisions, timing, audio ownership and public behavior intact.
- [x] **2. Sustainer lifetime.** Retire inactive owned slots for Pawns, Things and WorldObjects. Release references without a second native end. Preserve ordinary OneShot isolation, sustained fallback priority, source checks, late-sample handling and diagnostic meaning.
- [x] **3. Verification tools.** Share settings migration and reset builds, consolidate Core inputs for Kernel and OneShot, and audit the legacy UI fixtures against current consumers. Separate offline-only code where possible. Retain command entry points, isolated runs, numbered results, frozen data and the independent external author check.
- [x] **4. Authoring to Kernel.** Remove declaration reconstruction and positional condition-tree dependencies. Review shared compilation, retain assembly and BCL boundaries, public signatures, detached inputs and callback behavior.
- [x] **5. Settings and identity.** Remove unused proof/cache paths, reduce repeated serialization and keep legacy identity encoding isolated. Preserve writer authority, content checks, rollback, journal ownership, v1 readback and publication repair.
- [ ] **Closeout.** Reconcile the P0, P1 and release items below against one clean delivery pair. Record actual observations, gaps and the release decision. Keep the release on hold wherever evidence or authority is missing.

### P0 before publication

- [ ] **Delivery and ownership.** Produce a clean native P1 pair with the new layout. Check four official DLLs, three embedded DLLs, identical shared files, distinct manifests and the official requirement. Build the example callers against that framework. Use one build throughout.
- [ ] **Discovery and takeover.** Check the Worker alone, both load orders, an official manager using only the host’s kernel, and removal. Confirm one service, no duplicate dispatch and the correct settings owner. Separate failure of an offer from refusal of a caller. Multiple distinct hosts and an in-game C# declaration remain unverified.
- [ ] **[Settings v1](docs/specification.md#玩家设置与升级).** On a fresh start, assign a pack, change a nondefault preference and reopen after a cold restart in the same folder. Check official and private host files separately. Preserve an explicit empty selection, a missing pack and unrelated overrides. The pre-v1 refusal is documented. The subsequent fresh start has no client result yet.
- [ ] **Save failures.** Use a real caller or an existing failure record for revocation between queue and replacement, a busy Scribe frame and a failure to publish after commit. File contention, retry and normal cold readback have earlier evidence. Repair without rewriting has evidence from doubles.
- [x] **[D6 moving worker](docs/development/specification/kernel-evolution.md#首发有声实机对照).** At tick 307 the same mining Ratkin dispatched Work once from the assigned pack in Fallback. Vanilla and Remix each dispatched Move once from the official table. Disabled produced no US dispatch during the walk.
- [ ] **Other [D6 guarantees](docs/openspec/changes/us08-embedded-framework/p0.md#回退与动作竞争).** Reconcile exact-target pack backups, continued authorization of the original source and operation without official content against their own evidence. The mining comparison covers none of these.
- [ ] **Lifetime.** Check [cancelled departures and late callbacks](docs/development/specification/open-issues.md#退回主菜单时结束本局) with an affected caller. Preserve earlier menu, held item, view, WorldObject, reused ID and sustained playback results. Keep the Core-only return error separate.
- [ ] **Performance claims.** The [64-colonist comparison](docs/development/specification/kernel-evolution.md#64-人聚落的状态重试与分配) measures allocations and game CPU. Isolate `ChooseAction` cost for pack misses, final tables and overlapping actions before attributing a speedup to the selector. Process timings do not establish Kernel or long-session behavior.

### P1 existing player and author paths

Ship the [native window](docs/development/specification/implementation.md#设置从哪打开由谁保存). The earlier runs covered both host orders, assignment, inheritance, the two history views, restart and Worker dispatch. Full VF1 editing, preset import and fine-grained numeric editing remain outside native delivery.

- [x] **Ratkin playback.** On `8dee350`, with both installed packs unassigned, Select used the official guinea pig sound. With a recorded XML pack assigned, the same pawn used that pack before and after a cold restart. Disabled left the game click. The [run without an installed voice pack](docs/development/specification/kernel-evolution.md#官方默认与玩家选择) used `18aa5ed`.

- [ ] **Open, assign and return.** Check an empty list with fallback only and an editable packless race. After removing the last missing xenotype pack, clear existing tuning on the original child while race audio remains available. Retain search, filters and position through this path. Keep unrelated definitions read-only.
- [ ] **Tune and save.** Read an existing volume below 0.1% and above zero without rounding or rewriting it. Check the effect of Talking and Easter egg switches on eligible sounds. Restore one muted fallback. Verify the target, cancellation and confirmation of a source change with pending edits. Check snapshot replacement and clearing, retained packs and overrides, retry and restart readback. Distinguish publication repair from the independent VF1 receipt.
- [ ] **Explain silence.** The [Worker](docs/examples/EmbeddedHost.cs) notification on a normal drop-pod arrival has dispatch evidence only. When that path needs a client, match the actual sound to the recorded action, domain, entry and field sources. Check the host's save failure, pending write and publication indicators when the corresponding conditions occur. Keep [offline placeholders](docs/voice-packs-zh.md) separate from playable packs.
- [ ] **Presentation and cost.** Check other window sizes, Chinese layout, long identifiers, physical input and gameplay timings. Reserve unassisted discovery, comfort, voice suitability and repetition fatigue for a person.

### Release acceptance

- [ ] **Independent acceptance.** Reconcile the remaining observations at the precise candidate before adopting or publishing. The sample host is US-owned. Another product’s integration remains outside this repository.
- [ ] **Delivery.** Keep the [reviewed ZIP pair](docs/release-runbook-zh.md#首发候选交付核对) together. Review the recorded raw ZIP scan finding, confirm the public source and license location, choose the distribution channel and obtain explicit authorization. Recheck the final outgoing history and actual downloads at their respective steps.

### Recorded options outside this cycle

These are retained directions, with no implementation or release obligation this cycle.

- **Performance follow-up.** Revisit Work lookup by JobDef, ingestion lookup by actual recipient, compact fact storage, temporary DecisionInput collections and sound candidates grouped by domain/action/age only where a representative workload justifies the change. Preserve callback, draw and evaluation order. Profile large packs, work, combat, unrelated native audio and long-session memory/GC before broad speed claims. Reassess deeper audio hooks with evidence for late samples, fade-out, ownership and pool reuse. Keep the 10× and 100× ideas as hypotheses.
- **Hosting.** Preserve the election mechanism and the same-build launch boundary. Revisit mixed-version admission and identity checks when multiple versions exist. Prefer the highest compatible version covering the most eligible clients.
- **Creator tools.** Defer the full VF1 editor, preset import and fine-grained numeric editing. Reassess editor scope alongside VF1 retirement.

### Development beyond the frozen release

Use the versioned development pair for these features. Keep optional Icespar assets with their adapter and out of native acceptance.

- [ ] **[P2 session voices](docs/development/specification/implementation.md#本局角色配音).** Check the actual choice, receipt and sustained source after a rename, a personal override, inheritance, explicit exclusion, a mode switch, slot reuse and reload. Watch namesakes with different xenotypes. Confirm ordinary assignments and saved settings stay intact. Existing offline checks do not operate these controls.
- [ ] **[P3 action lookup](docs/development/specification/implementation.md#从判定回查当前动作).** In the native view, find an older instance by name or full ID beyond the first 100 results. Switch from an event to a later state. Compare recorded and current sources, inherited defaults, snapshots and player overrides. Check race audio with distinct child tuning, including age or mood set by attribute and by `response` on different layers. Check pending publication, long IDs, return position, filters and unchanged selections.
- [ ] **Optional sidebar.** If resuming adapter delivery, validate the layout with the corresponding SDK, then check switching, recovery, drafts and the development features in that build. These checks apply only to the optional package.

### After 0.8

- [ ] **VF1 retirement.** Decide the replacement, treatment of existing player tables, muted entries and migration or removal policy before changing any reader, writer or fallback behavior.
- [ ] **Compatibility for breaking changes.** Plan a separate compatibility module when a concrete breaking change identifies affected callers, input formats, migration and retirement conditions. Preserve existing bridges and the v1 baseline this cycle.

- [ ] Revisit [deferred proposals](docs/openspec/changes/us08-embedded-framework/p0.md#暂不开放) only for a concrete use. Start with [separate sound and tuning choices](docs/voice-packs-zh.md#用甲的录音和乙的调音) and the built-in `Sleep` action. Keep simple XML entry points.
- [ ] Preserve explicit zero, false, clear and inherit through journal replay if field-level editing is added. Existing writes replace entire rows.
- [ ] Keep input simplification and high-level non-Pawn `Respond` and `Review` coverage open. Preserve explicit overrides and callback snapshots.

## Retained 0.7 acceptance

The unresolved settings, input, audio, lifetime, admission and diagnostic checks remain at `git show 5377bc7:TODO.md` under the 0.7 and open acceptance sections. All three independent review attempts were spent. Reopening that review requires separate authorization. No 0.8 result closes those checks. Earlier monolith and release evidence stays at `8509779:TODO.md`.
