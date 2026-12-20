# MEMORY

## Working protocol

### Local map

The maintainer or change owner follows the map for the US scope they own. For a bounded assignment use the authorized brief, repository instructions, relevant contract and existing checks; return evidence to the assigning owner. Only the owner of a review keeps its checkpoint, time and Seen for that scope. One person may hold both roles.

Select by authority, effective version and scope first, then by topic. An applicable adopted contract governs the promised behavior even if implementation differs. A draft, example, archive, comment or name may locate a decision or suggest a check; it does not establish a current guarantee, observed behavior or permission on its own. Follow historical material when the task actually concerns its version or rationale.

| Entry | Scoped authority and owner |
| --- | --- |
| Task state | Use the current authorized assignment for the goal, scope and acceptance route; on a team assignment follow its effective task / WO. The responsible owner retains broader coordination. Standalone work does not need a private team record. [TODO](TODO.md) owns only this repository's open needs and retained acceptance. Existing scoped change records keep their evidence; implementation maps are facts, not authorization. No local START or STATE is adopted. US B / FL0.8, c3-dev and inherited r6 records retain their original evidence and acceptance scope; they do not select this checkout's inputs. |
| Standards and verification | [AGENTS](AGENTS.md), [specification](docs/specification.md) and [build and verification guidance](docs/build-and-debug.md), maintained by their authorized repository owners. Select checks by the actual task and permissions; existing no-new-unit-test/case/probe, runtime and external-state restrictions remain. No automatic build or full-suite gate is added. |
| Lesson promotion | [LESSONS](LESSONS.md) holds paired-carrier and package lessons and their current review checkpoint. Measured evidence remains in its scoped records; earlier reviews are at `git show 537e930:TODO.md`. Put actionable rules at the applicable AGENTS, specification or existing procedure. Merge equivalent rules at their existing destination. |
| Review timezone | Asia/Hong_Kong (local adoption: 2026-11-08). Historical Seen dates retain their original meaning. |

### Resume, update and close

Recover the authorized goal, boundaries and original acceptance, then the artifact, evidence, unmet conditions, dependencies, owner and next permitted action. Separate facts from hypotheses and plans. Keep ordering detail where safety, permission or coordination depends on it. Before a consequential retry, resolve uncertainty against the actual work: an active label does not prove a process is running, and a worker's report does not mean the result was accepted. Leave deferred work deferred. A blocker names the affected operation, its resolver and the condition for resuming; continue independent authorized work. The host or goal runner supplies activation, not polling unchanged state.

Update the responsible record when something material changes. Send a correction directly to whoever must act on it; change a live assignment through its existing owner and control. If the correction is already binding, fix the affected work now. For a repeatable rule, use the narrowest entry that can reach its next user. Repetition alone changes neither authority nor scope.

Before handoff, fill only gaps that would prevent safe continuation. At closeout, compare the result with the original contract. For a claim that changes acceptance, permission, release or the next action, ask: if it were false, would the available evidence look different? Use the relevant code, caller, artifact or permitted observation; if they cannot distinguish the two outcomes, narrow the claim and leave the unverified condition with an owner. Distinguish static, build, runtime, not run and unobservable; delivery is not acceptance or release. Reuse evidence while its inputs and conditions hold. Close satisfied scope without hiding open acceptance or breaking project routing. Retire completed activity only under retention permissions after the needed result and evidence are reachable; no session diary is required.

### Knowledge maintenance

Keep a thin Knowledge index and put durable, reusable facts in undated topic cards. Give every card an owner, applicability, authoritative sources and review triggers. TODO holds open work; LESSONS holds active lessons and the review checkpoint; living specifications and evidence retain their authority. Use fixed Git revisions for retired text rather than creating another archive. Root `HANDOFF.md` is locally ignored and single-use: sanitize it, carry forward still-used content and redirect actual readers before authorized retirement, and never append to it.

Keep task state, defects and untested hypotheses with the work, and contracts or procedures at their owning entry. Admit a fact to Knowledge only if losing it would change a future decision or cause costly rediscovery and no better source covers it. Keep the conclusion, scope, exceptions and evidence needed to use it. Merge affected entries rather than appending a session log. Reassess on relevant version, implementation or decision changes or on counterevidence; age alone does not invalidate knowledge.

Compact affected material on update; review the rest at phase close or when duplication, staleness or reading cost warrants it. A size budget calls for review, not truncation. Preserve necessary identifiers, values, units, version limits, decisions and exceptions, evidence limits and recovery; route outstanding acceptance to task state. Consult original evidence when unclear. When a specification or procedure takes over, establish that source and repair direct references before removing the sole useful account. Retain history for concrete evidence, recovery or accountability, not as an overflow archive or compaction diary.

### Review and lessons

The designated review owner recovers interrupted or uncovered work at scope start/resume, including earlier workdays. Before substantive delivery, handoff or waiting, inspect uncovered changes (including uncommitted work), artifacts, corrections, rework and existing verification. Use the next natural checkpoint across midnight. No new work means no new review or marker rewrite. A bounded assignee returns findings; it does not advance someone else's checkpoint.

Keep one owner and one reviewed-through checkpoint per scope in LESSONS if present, otherwise in existing task state. Transfer it with a pointer if LESSONS is created. Start at the authorized baseline; record actual covered work/evidence, reviewed_at and any gap, not just a date or commit. Coverage is neither acceptance nor repair. No file is needed solely for a marker without a continuation need.

The review owner reads an actual clock at scope start/resume and review. At completion record reviewed_at in ISO 8601 with UTC offset in the agreed Review timezone. Count the completion's local date, even across midnight; never backdate a delayed review. Record timezone changes without reinterpreting old dates. If time or timezone is unknown, keep the findings and defer date-based counting.

Keep a lesson when a real error, correction, rework or missed check yields a reusable action: record why, evidence and scope. Apply it within authority now; an accepted requirement never waits for Seen. Merge equivalents. Seen counts distinct completed-review dates with fresh supporting evidence, once per date; duplicate reports, rereads and elapsed days do not count. On the third such date, put a valid actionable rule at the mapped work or review entry with its trigger, action and necessary evidence. If already there, check whether its intended reader reaches and understands it. Correct or retire invalid rules; if promotion lacks authority or a destination, retain an owned pending action. Keep only useful pointers and needed evidence in LESSONS. A later violation does not reset Seen or justify a duplicate. No automatic testing permission, new gate or mandatory lesson follows; lack of recurrence alone does not retire a rule. Observe retention permissions.

## Knowledge

- [0.8 release scope](docs/openspec/changes/us08-embedded-framework/authoring-review.md#首发边界) and [P0–P3 priorities](docs/openspec/changes/us08-embedded-framework/architecture-review.md). The [P0 decisions](docs/openspec/changes/us08-embedded-framework/p0.md) distinguish the A4 baseline from the later decisions on [D6 fallback](docs/openspec/changes/us08-embedded-framework/p0.md#回退与动作竞争) and [D7 same-build coexistence](docs/openspec/changes/us08-embedded-framework/p0.md#交付边界). The [D6 offline comparison](docs/development/specification/kernel-evolution.md#d6-离线对照与交付) identifies the winning action and tier on both revisions. [A4 client observations](docs/development/specification/kernel-evolution.md#p0-实机对照) cover Worker takeover, host isolation, saved choices and session cleanup within the recorded limits. [Harmony 3 playback and mining](docs/development/specification/kernel-evolution.md#首发有声实机对照) cover the candidate on 1.7.5028. The [native-only P1 candidate](docs/development/specification/kernel-evolution.md#首发原版窗口) is built separately from the [development features](TODO.md#development-beyond-the-frozen-release) and the optional sidebar. [Open work](TODO.md#08x-embedded-framework) precedes release.
- [US 0.8.x architecture: one embeddable service, optional management](docs/openspec/changes/us08-embedded-framework/design.md) · [Decisions and recovery](docs/openspec/changes/us08-embedded-framework/decisions.md) · [Current implementation](docs/development/specification/implementation.md) · [Acceptance gaps](TODO.md#08x-embedded-framework). US 0.8.x is not the legacy FL 0.8 dependency line.
- [Native package and host build](docs/build-and-debug.md) · [Historical carrier and dual-target builds](docs/memory/carrier-and-dual-target.md)
- [Kernel and audio invariants](docs/memory/kernel-and-audio-invariants.md)
- [Player-first settings and progressive disclosure](AGENTS.md#player-first-settings-and-progressive-disclosure) · [Settings entry points and ownership](docs/development/specification/implementation.md#设置从哪打开由谁保存)
- [UI and diagnostics rules for the 0.6.x FL interface](docs/memory/ui-and-diagnostics-rules.md)
- [Evidence and environment](docs/memory/evidence-and-environment.md)
- [Spec recovery and axiomatic audit](docs/memory/spec-recovery-and-axiomatic-audit.md)

Historical wording: `git show 537e930:MEMORY.md`, `git show 537e930:OBLIVIONIS.md` and `git show 537e930:docs/archive/README.md` (use the original path for individual records).

### Evidence lessons (measured cases, not standing acceptance gates)

See [Evidence and environment](docs/memory/evidence-and-environment.md).
