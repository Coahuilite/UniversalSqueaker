# Universal Squeaker

**US is an embeddable sound framework for RimWorld.** Independent hosts can run the service without the official Mod, its window or its settings file. The official Mod manages its own product and ordinary XML content. It supplies no built-in voices. Check the affected voice pack, embedded host or C# integration through its distributed entry point. An official window working on its own cannot establish downstream compatibility.

## Work entry

- Follow the current assignment and its access limits. For takeover, resumption or an assigned review, use the [working protocol and local map](MEMORY.md#local-map). A bounded task does not transfer review ownership. Neither a [TODO](TODO.md) item nor an earlier cross-project assignment authorizes work.
- Start at the [subsystem index](docs/development/subsystems.md). Match the checkout and caller to the [specification](docs/specification.md), the [P0 development delta](docs/development/specification/p0-delta.md), applicable adopted changes, [lessons](LESSONS.md) and supplied evidence. Keep design goals, implemented paths and verified support distinct.
- Use [Directory.Build.props](Directory.Build.props) for product version, Framework version and Bootstrap generation, [About.xml](About/About.xml) for matching `modVersion` and [build guidance](docs/build-and-debug.md) for supported targets. Find historical decisions and evidence in the [archive index](docs/archive/README.md).

### WLAM skill timing

Choose the applicable operation in either language. The [change guide](docs/development/specification/changes.md) also works without the plugin.

| When | Operation |
|---|---|
| Scoping feedback, an issue, proposal or patch | `scope-change` separates adopted behavior, authority and protected callers. |
| Taking over a subsystem or resolving uncertain routing | `trace-subsystem` follows the caller through the owner, readback and release on the selected target. |
| Changing a public seam, protected contract, hard invariant or meaning of a `SKILL.md`, or after two reworks of the same issue | `gate-spec-merge` seals the delta off-repo before editing. Reconcile independent observations both ways. Readiness grants no adoption authority. |
| Accepting code or configuration, including conditional re-review | `verify-change` compares the same candidate to baseline and target. Show what fails without the fix and return evidence to the original or equivalent reviewer. |
| A reproducible regression, blind spot or bypass needs a guard | `build-regression-gate` identifies the real check and independent consumer. Wiring requires separate approval. Test restrictions still apply. |
| Before implementation, commit, push, release or handoff | `curate-project-memory` matches lessons to callers and preserves reasons, evidence, gaps and [review ownership](MEMORY.md#review-and-lessons). |

## Development and delivery boundaries

- **Develop by responsibility. Ship by loading boundary.** Bootstrap owns discovery, stable native and author types, the election and binding. It never opens settings. The elected Framework owns Core, native adapters and capability implementations. Products compile their own SDK and own management, files and presentation. Keep each public boundary usable without the official UI.
- Verify each offered image independently of host admission. Preserve real caller identity and one service per process. Independent products remain autonomous unless they delegate. A replacement manager shares its product's writer. Each domain may dispatch once per opportunity, including when other domains use the same subject. Trace late samples, disable and teardown to the originating domain.
- Build the official and embedded [packages](docs/mod-structure-reference-zh.md) together. Inspect both archives and compile external callers against the delivered framework. For dependencies US consumes, use distributed docs, examples, contracts and validators first. Record the first missing instruction if private help was needed, report through an authorized channel and recheck the delivery. Distinguish assisted integration, upgrade and unaided installation.
- Keep `Core/**/*.cs` free of game or platform references, doubles, native objects and mutable process globals. Core owns canonical IDs. Adapters own game facts, resources and lifetimes. Keep product sound keys and race seeds out of audio algorithms.
- Use the existing state, eligibility, publication and lifetime owners across adapters, registries and independent author roots. Trace structural changes or repeated fixes through the real caller, independent decisions, drift and repaired consumer. Follow the change guide for new responsibilities.
- Preserve the [settings compatibility baseline](docs/specification.md#玩家设置与升级), Mod and host file identities, old defaults, selection and override semantics, file protection and readback. File format evolves independently of product releases. Distinguish physical commit, publication and the next runtime read. Pack selection filters configuration without rebuilding audio. Keep permanent state out of saves. Removal must leave saves usable.

## Product rules

- Preserve repository `Coahuilite/UniversalSqueaker`, package ID `coahuilite.universalsqueaker`, namespace `UniversalSqueaker`, Def/log/debug prefix `US_`, diagnostic prefix `usdiag` and the shared, byte-identical [MPL-2.0 license](LICENSE) without the secondary-license exclusion.
- Squeaky Ratkin (`coahuilite.squeakyratkin`) is a separate product. Verify its state at its own authorized source. Never ship its identity, brand, `SR_` keys, types, assemblies, profiles, attachments or audio. Authors may explicitly map ordinary entries to game sounds.
- Admit races through eligible pack declarations. Otherwise stay silent and add no automatic comp. Preserve author comps. Never promote legacy backup entries or access private VF1 files. Optional dependencies degrade independently. Keep reflective HAR hints empty while deferred. Collect canonical xenotypes independently of pack targets. Runtime resolution still requires Biotech, identity or unambiguous names and an exact race domain.
- Keep assignment, Enable / Disable, volume, frequency, distance and silence diagnosis accessible to players. Show state, target and recovery. Reveal editing, inheritance, presets and tracing in context without requiring a mode switch or another search. Browsing must preserve edit targets. Check return position, filters, selection and drafts. Report UI gaps at handoff.
- Native settings work without Icespar. Keep optional assets with the adapter and share one session and writer. Offline previews use production bindings and isolated sample state, with browsing, recording and selection distinct.
- Diagnostics only observe. Gate detail preparation. Protect only observation, formatting and output, preserving command failures, records, receipts, feedback, repair and cleanup. Route native `Verse.Log` solely through `SqueakLogSink.Emit` via protected event or forensic facades. No raw logging or blanket exceptions. Measure affected hot paths separately from rendering and tool latency.

## Verification boundaries

- Select existing [checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change) by actual risk and authorization. Reuse valid evidence. No new unit tests, cases or equivalent probes. Never weaken goldens or thresholds. Separate headless, native and downstream evidence.
- Use pwsh 7 only, including children. Maintain Node verification and CI alongside PowerShell caller contracts and the C# root anchor. Upload only verified CI projections. Game runs, real Config or Saves, foreground input, installation and publication each require corresponding authority.
- Default scope is this repository. Outside reads require path-specific authorization and remain read-only. Keep personal paths, logs and diagnostic excerpts, credentials, keys, tokens, `PublishedFileId.txt` values and recovery trees out of Git, docs, staged content, artifacts and public output.
- Run the Node [privacy audit](docs/push-privacy-gate.md) on changed public Markdown and publication inputs. Use `--candidate-list` for untracked drafts, `--staged` for the index and `--pre-push` for local commits ahead of the upstream. Keep links repository-relative, strip private frontmatter and use UTF-8 or BOM-marked UTF-16.
- Local commits are permitted. Remote configuration, pushes, PRs, tags, releases and publication require explicit maintainer authorization. Before an authorized push, review full reachable history with `node scripts/privacy-audit.mjs --full-history` and outgoing changes per the installed hook. Follow the [release runbook](docs/release-runbook-zh.md). SR history and tag rewrites are out of scope.

## Continuity

Keep these instructions stable. Only the authorized owner changes the protocol or path map. Knowledge updates cannot rewrite instructions. Serialize conflicting writes. Keep one source per fact and update consumers when moving it. Use accurate English in AGENTS, MEMORY, TODO and LESSONS. Keep durable guidance in the guides, open work in TODO, knowledge and publication status in MEMORY, and history in Git. Avoid parallel status files. Never append to ignored, single-use `HANDOFF.md`. Transfer needed material and redirect readers before explicitly authorized retirement.

When another project supplies evidence, record the US consequence, revision, target, caller and limits where the decision belongs. Keep joint evidence at its source and the US conclusion usable without a private checkout.
