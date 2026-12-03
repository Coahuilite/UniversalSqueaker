# Evidence and environment

- **Owner:** US verification maintainer; the native owner records actual game acceptance.
- **Applicability:** US `0.6.x` evidence and interpretation of retained earlier results. Use the original game build, carrier, target and scope when citing an older result.
- **Authoritative sources:** [Build matrix and known limitations](../build-and-debug.md), [evidence layers and per-package records](../development/specification/evidence.md), [current implementation gaps](../development/specification/open-issues.md), [push privacy gate](../push-privacy-gate.md), [lessons and current review](../../LESSONS.md).
- **Review triggers:** A new native or hosted result, different game/FL inputs, a missed failure due to a double or fixture change, or a change to privacy exceptions or publication scope.

## Use evidence at the layer it actually reaches

| Evidence | What it can establish |
| --- | --- |
| Full production Core on fixed headless inputs | Core dependency direction, decisions, effective configuration and receipts. |
| Production source plus platform/Harmony doubles | The selected managed caller, publication/adoption and failure paths against those doubles. |
| Actual DLL with Host, preview, stub fonts and input | Shared widget/binding behavior, geometry and event assertions under the supplied Host and doubles. |
| Compiler receipt and inspected stage | The actual target-matched carrier and routed package bytes. Local evidence does not establish the hosted RW1.6 run. |
| Matching native game and runtime pair | Actual loading, patch binding, Scribe, font and IME, physical input, playback and specified native behavior, limited to what was observed. |

Keep RW1.6/net472 and RW1.7/net10 references, compile/stage, runtime and acceptance distinct. Historical 1.6 results and old net472 compatibility evidence do not qualify the native 1.7 route. A platform-double timing, RPC round-trip or a single Repaint sample cannot stand for native FPS, pointer routing or lifecycle. Prior project or package-level acceptance is not fifteen itemized observations.

- Scribe doubles reach only the modes and operations they emulate. Check the real read/default/presence, post-load fixup and commit/adoption paths before treating a stub round-trip or atomic-file test as native Scribe or real Config evidence. For example, the default `core` swatch is omitted where appropriate and normalized after load; an empty/missing field is not proof that the native load path ran.
- Wrap-aware text stubs, fixed DPI and synthetic small screens do not establish native font metrics or supported presentation at that screen size. Keep [ruler and popup rules](ui-and-diagnostics-rules.md) with the check that uses them. Keep the retained failing PackCards Host fixture visible separately from the passing slices.
- For authorized publication, the [push gate](../push-privacy-gate.md) uses the full-history audit across the complete reachable range and the hook additionally reviews changed public Markdown in each actual outgoing commit. The **55** independently reviewed historical exceptions are exact, case-sensitive **blob + Git path + `personal-path` pattern** tuples. Same filename, changed blob, different case/path or changed pattern does not qualify. They never waive current-tree text, credentials, identities, messages or metadata checks. A staged Markdown review cannot establish full-history privacy.

- Hosted verification uploads only its schema-checked two-file JSON projection, including an available failure receipt. Raw per-gate logs and recovery trees stay on the runner. The absence of an uploaded receipt is not a pass.
