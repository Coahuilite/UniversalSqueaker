# Spec recovery and axiomatic audit

- **Owner:** Universal Squeaker specification and UI-consumption maintainers.
- **Applicability:** `0.6.x` dirty-tree convergence, cross-target (`1.6/net472` and `1.7/net10.0`) contract reconciliation, repeated fixes on the same UI/runtime hotspot, and prepublication breaking redesigns.
- **Authoritative sources:** [AGENTS](../../AGENTS.md), [specification](../specification.md), [UI consumption](../openspec/specs/ui-consumption/spec.md), [diagnostics](../openspec/specs/diagnostics/spec.md), [same-source preview](../openspec/specs/developer-preview/spec.md), and [specification changes](../development/specification/changes.md).
- **Review triggers:** A third local patch attempt on the same promised behavior, a compile-time or runtime contract mismatch with the external UI framework dependency, an unspec'd UI/diagnostic policy change, or a post-refactor reconciliation.

## Four-step spec-recovery and drift-audit loop

1. **Recover as-built behavior from fixed implementation.** Starting from an exact commit, patch set, or complete dirty tree, trace actual production entries, preview entries, binding/choice providers, target `#if` gates (`US_RW17`, `US_FULL_PREVIEW`), diagnostic policies, and failure paths with exact `file:line` citations. Separate factual code recovery from proposed refactors to avoid confirmation bias.
2. **Classify every implementation-versus-spec difference into one of four categories:**
   - **Equivalent implementation:** Observable behavior, triggers, persistence/publication boundaries, and failure semantics match current specs; leave specs unchanged.
   - **Beneficial consumer-observable drift:** Verified improvement that preserves existing ownership and contracts (for example refined layout breakpoints or scoped preview opt-in gates); record via a formal specification update.
   - **Unintended drift or defect:** Contradicts an adopted `SHALL`/`MUST` requirement, breaks compile-time carrier/CI input closure, relies on undocumented reflection probing into external internals, or leaves stale entry names/branch headers in current specs; **fix the code, input pin, or stale spec defect directly—never legitimize a behavioral bug by weakening a spec**.
   - **Spec bottleneck (pending ruling):** Code obeys an adopted requirement that forces unnecessary per-pass recomputation or tight coupling; escalate for an explicit maintainer ruling and formal OpenSpec change before altering behavior.
3. **Apply Axiomatic Design coupling and complexity checks before structural rework.** Trigger on the third local repair for the same fault or whenever local caching approaches architectural limits:
   - Keep stakeholder needs (`CA`), solution-neutral requirements (`FR`), design parameters (`DP`), and target/build/runtime variables (`PV`) separate.
   - **Independence Axiom (Axiom 1):** Check whether UI projections, choice supplies, live editors, diagnostics, and dual-target builds form a coupling cycle. Separate compile-time contract dependencies, optional capability checks, and consumer-owned state; resolve foundational contract boundaries before stacking window-local caches.
   - **Information Axiom (Axiom 2):** Among decoupled options, pick the design with lower state complexity and higher predictability.
   - **Time-dependent complexity:** Bound per-window dictionaries, cache resets, and monotonic revision clocks explicitly instead of relying on unbounded growth or hash-based revision proxies.
4. **Record the approved change before refactoring, then re-verify.** Even for a maintainer-authorized prepublication redesign, record the intended change to the affected clauses before altering promised behavior. Prefer explicit typed contracts and dependency inversion over reflection discovery, verify both `1.6/net472` and `1.7/net10.0` targets against explicitly identified compiled framework carriers, and repeat Steps 1–2 afterward to check for unintended drift.

## Before merging an approved delta into the authoritative specification

The four-way audit above explains how the implementation compares with the current promise. It does not authorize a new promise. For an approved specification delta, use `gate-spec-merge`: freeze the approved intent before implementation and have an independent reviewer observe the candidate against the baseline without seeing the delta. Before merging, compare both directions: which approved changes are missing, and which observed changes were never approved? Hold the merge until both differences are resolved. For an ordinary defect, restore the promised behavior; do not rewrite the baseline to match the bug.
