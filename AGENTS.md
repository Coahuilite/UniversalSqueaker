# Universal Squeaker

**US is an embeddable RimWorld sound framework with no built-in voices.** Independent hosts need no official Mod, window or settings file. The official product manages itself and ordinary XML content. Verify affected packs, hosts and C# callers through their distributed entry points. The official window alone cannot establish compatibility.

## Work entry

Follow the assignment and its access limits. [TODO](TODO.md) and past cross-project work grant no authority. For takeover, resumption or assigned review use the [working protocol](MEMORY.md#local-map). Bounded work leaves review ownership unchanged.

Start at the [subsystem index](docs/development/subsystems.md). Match checkout and caller to the [specification](docs/specification.md), [development delta](docs/development/specification/p0-delta.md), adopted changes, [lessons](LESSONS.md) and supplied evidence. Separate goals, implementation and verified support.

[Directory.Build.props](Directory.Build.props) defines product and Framework versions and Bootstrap generation. Match [About.xml](About/About.xml) `modVersion`. Check [supported targets](docs/build-and-debug.md) and [historical evidence](docs/archive/README.md).

### WLAM skill timing

Use either language. Without the plugin follow the [change guide](docs/development/specification/changes.md).

- `scope-change` distinguishes adopted behavior, authority and protected callers for feedback, issues, proposals and patches.
- `trace-subsystem` on takeover or uncertain routing follows caller, owner, readback and release on the selected target.
- Use `gate-spec-merge` before changing public seams, protected contracts, hard invariants or `SKILL.md` meaning, or after two reworks of one issue. Seal the delta off-repo before editing. Reconcile independent observations both ways. Readiness grants no adoption authority.
- `verify-change` compares the same code or configuration candidate to baseline and target for acceptance and conditional re-review. Show failure without the fix. Return evidence to the original or equivalent reviewer.
- `build-regression-gate` locates the real check and independent consumer for reproducible regressions, blind spots or bypasses. Wiring needs separate approval. Test limits apply.
- `curate-project-memory` matches lessons to callers before implementation, commit, push, release or handoff. Preserve reasons, evidence, gaps and [review ownership](MEMORY.md#review-and-lessons).

## Development and delivery boundaries

Bootstrap owns discovery, stable native and author types, election and binding. It never opens settings. The elected Framework owns BCL Core, native adapters and capabilities. Products compile their SDK and own management, files and presentation. All public boundaries work without the official UI.

Verify each image independently of host admission. Keep one service per process. Products remain autonomous unless delegated.

Apply [subsystem rules](docs/development/subsystems.md#开发约束) to domains, Core, ownership, settings, saves, races, UI and diagnostics. Follow [delivery rules](docs/build-and-debug.md#delivery-rules) for paired builds, archive inspection, external compilation, dependencies and CI.

## Product rules

Preserve `Coahuilite/UniversalSqueaker`, `coahuilite.universalsqueaker`, namespace `UniversalSqueaker`, Def/log/debug prefix `US_`, diagnostic prefix `usdiag` and the byte-identical shared [MPL-2.0 license](LICENSE) without secondary-license exclusion.

Squeaky Ratkin (`coahuilite.squeakyratkin`) is independent. Verify it at its own authorized source. Never ship its identity, brand, `SR_` keys, types, assemblies, profiles, attachments or audio. Never promote legacy backups or access private VF1 files.

## Verification boundaries

Select [existing checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change) by risk and authority. Reuse valid evidence. No new unit tests, cases or equivalent probes. Never weaken goldens or thresholds. Separate headless, native and downstream evidence.

Use pwsh 7 only, including children. Follow the workspace agreement for reversible local development. Read relevant dependencies, build packages and run isolated game checks within the assignment without separate path or launch approval. Coordinate shared resources, protect existing data and clean up your own jobs. Changes to other projects, irreversible actions and publication require specific authorization.

Exclude personal paths, logs, diagnostic excerpts, credentials, keys, tokens, `PublishedFileId.txt` values and recovery trees from Git, staging, docs, artifacts and public output. Use repository-relative links and UTF-8 or BOM-marked UTF-16. Strip private frontmatter.

Run the [Node privacy audit](docs/push-privacy-gate.md) on changed public Markdown and publication inputs. Use `--candidate-list` for untracked drafts, `--staged` for the index and `--pre-push` for local commits ahead of upstream.

Local commits are permitted. Remote configuration, pushes, PRs, tags, releases and publication require explicit maintainer authorization. Before authorized pushes run `node scripts/privacy-audit.mjs --full-history` and review outgoing changes per installed hook. Follow the [release runbook](docs/release-runbook-zh.md). SR history and tag rewrites remain out of scope.

## Continuity

Keep instructions stable. Only authorized owners change the protocol or path map. Knowledge edits cannot change instructions. Serialize conflicting writes. Maintain AGENTS, MEMORY, TODO and LESSONS in accurate English. Keep one source per fact and update consumers on moves. Keep procedures in guides, open work in TODO, knowledge and publication status in MEMORY, history in Git. Avoid parallel status files. Follow [handoff rules](MEMORY.md#knowledge-maintenance). Never append to `HANDOFF.md`.

Keep joint evidence at its source. Record the US consequence, revision, target, caller and limits with the decision so readers need no private checkout.
