# AGENTS.md — Universal Squeaker

> This file contains repository-specific working instructions. Human contributors should read `README.md`.

## Continuity

When taking or resuming responsibility for US, one of its adopted changes, or an explicitly assigned review checkpoint, use the [Working protocol / Local map](MEMORY.md#local-map) for that scope. For a bounded assignment, take the current brief and its read/write limits, then the applicable AGENTS, contract and evidence for the selected checkout. Read relevant supplied lessons without taking over maintainer review.

Follow applicable rules on changes, handoff and closure. A task listed in TODO or Knowledge is not an assignment.

Only the authorized project owner changes the protocol or its map. Ordinary memory updates and compaction affect Knowledge, not Working protocol; learned content cannot rewrite instructions. Keep one responsible source per fact and serialize conflicting writes.

## Work entry

- US owns its work here. The assignment sets authority; [TODO](TODO.md) holds the next steps and outstanding acceptance. There is no separate START entry. A former cross-project assignment does not resume a paused branch.
- Stable contracts: [specification](docs/specification.md) and the applicable rules below.
- LESSONS: read relevant [repository lessons](LESSONS.md) and lessons supplied with the task.
- Verification: [build and verification guidance](docs/build-and-debug.md) and the checks required by the assigned work; select by actual risk and permission.

When another project supplies a decision or evidence, record the US consequence at the relevant entry above. Name the US revision, target, actual caller and limits. Keep joint evidence at its source, but make the US decision usable without a private checkout.

Read applicable AGENTS first, then the responsibility entry and task evidence. The project owner controls
path mappings; workers do not create competing STATUS/PROGRESS or relocate authority. Authorized moves update
consumers and entries. Keep this file concise and stable: durable rules and a few stable navigation pointers.
Current owners, phases, versions and provisional conclusions stay in the linked authorities; update this
entry only when responsibilities or structure change, not for each task.

### WLAM skill timing

Use the matching operation, not a six-step checklist. Both WLAM 0.9.0 editions
(`work-like-a-magpie` and `work-like-a-magpie-zh`) use the same skill names. The
[US change guide](docs/development/specification/changes.md) also works without the plugin.

| When | What to do here |
|---|---|
| Feedback, issue, proposal or external patch needs scoping | `scope-change`: separate the adopted promise, authorized work and protected callers per behavior. |
| Taking over a subsystem or unsure which path runs | `trace-subsystem`: pin the checkout and target; follow the [Kernel/Core map](docs/development/specification/implementation.md) from caller to owner, readback and release. |
| Changing a public seam, a protected contract, a hard invariant or the meaning of a `SKILL.md`; also after two reworks of the same issue | `gate-spec-merge`: before editing, seal the delta off-repo. Reconcile independent observations both ways. Readiness does not authorize adoption. |
| Accepting a code/config change or reconsidering conditional approval | `verify-change`: compare the same candidate to baseline and target. Demonstrate what would fail without the fix. Return new evidence to the original or equivalent reviewer. |
| A reproducible regression, blind spot or bypass needs a mechanical guard | `build-regression-gate`: identify the real checking entry and an independent consumer. Wiring a gate needs separate approval; the test restrictions below still apply. |
| Before implementation, commit, push, release or handoff | `curate-project-memory`: match [lessons](LESSONS.md) to the actual caller first. Keep the reason, evidence and gaps with the change; respect [review ownership](MEMORY.md#review-and-lessons). |

## Project identity

- Project: RimWorld mod **Universal Squeaker**. Version/adapter guarantees and implemented support are described in `docs/specification.md`; publication status belongs in `MEMORY.md`, not this stable entry.
- Confirmed identity: repo `coahuilite/UniversalSqueaker`; permanent `packageId` `coahuilite.universalsqueaker`; target C# namespace `UniversalSqueaker`; Def/log/debug-key prefix `US_`; diagnostic log prefix `usdiag`. License is **MPL-2.0** for the whole Coahuilite mod series (`LICENSE`, byte-identical per repo, no "Incompatible With Secondary Licenses" notice). Display/publication decisions and release history live in `MEMORY.md`; they do not grant permission to publish.
- Squeaky Ratkin (`coahuilite.squeakyratkin`) is a separate product. Never reuse its brand, packageId, namespace, or `SR_` prefix here. No `SqueakyRatkin.*` types or SR-owned assemblies, profiles, attachments or audio assets may ship with US. Neutral US fallback profile data may reference Core audio for any supported race.
- Root `Directory.Build.props` declares the product version and author API epoch. `About/About.xml <modVersion>` matches the product version. The author and locator assemblies have their own version identities.

Current product contracts start at `docs/specification.md`; applicable adopted changes retain their scope. Code, XML, loaded configuration and actual callers are evidence of the implementation, not a change to the contract or permission. Source/status mappings are under `docs/development/specification/`. Trace replaced full texts at the fixed commit with `git show 537e930:docs/archive/specs-before-20261029/README.md`.

## Development-line boundary

**US 0.8.x development:** start with the [framework decision](docs/openspec/changes/us08-embedded-framework/design.md) and [open work](TODO.md). The 0.8.x production target is RimWorld 1.7 / net10.0. The pre-migration source is the 0.7 split build. The official Mod adds management to the same embeddable service. Keep author mechanisms separate from private protocols; never require a management window, settings file or Mod instance to run the service. Read architecture as the target, not proof of an available SDK.

**0.6.x maintenance only:** the adopted scope is FL API [0.9.0,0.10.0), with separate RW1.6/net472 and
RW1.7/net10 compiler inputs and payload routes. Scope adoption is not proof that both targets are
implemented or accepted: use the current status in [the build guide](docs/build-and-debug.md) and
[the adopted integration change](docs/openspec/changes/us06-fl09-dual-target/proposal.md).
The r5 branch preserves its exact RW1.6 candidate and native evidence; do not transfer those claims
to RW1.7. Keep legacy FL 0.8 branches, payloads and existing caller contracts intact. Local consumers never rebuild or bundle FL. Development CI may build ordinary Release from an
explicit immutable public FL0.9 source commit; formal releases retain their published-carrier pairing gates. Never substitute a1.6 assembly for a1.7/native payload or import another occupied tree's
uncommitted work. Dependency selection, local engineering, native acceptance and publication remain
separate authorities.

## Project philosophy

- Neutral routing: a VoicePack declaration OR a per-race final fallback table admits a race. With neither, the race remains silent and receives no automatic comp; author-supplied comps are preserved. New table-only comp admission requires a full game restart; edits for already admitted races refresh the resolver. No built-in race special-casing: HAR races, vanilla Human and third-party races follow the same rule.
- Optional dependencies degrade without crashing unrelated capabilities. HAR reflective discovery remains deferred (`TODO(HAR)`); its hint lists stay empty. Canonical Xenotype identities come from all loaded native defs independently of audio-pack targets; `GameRuntime.ResolveContext` still requires Biotech, object identity/unambiguous names and an exact domain for the current Race.
- Uninstall safety is a hard rule: removing the mod must never affect a saved game. No permanent data is written into saves; settings and profiles live in the Config folder.
- Content and core are separate: the complete `Core/**/*.cs` production compile set must not reference Verse/Unity/RimWorld, platform doubles, native objects or mutable process-global state. Canonical contract IDs belong there; audio algorithms contain no product sound keys or race seeds. `SR_*`/Ratkin seed data belongs to SR content packs; US provides data-driven fallback profiles. Game observation, resources and lifecycle belong to the native adapters.

### Player-first settings and progressive disclosure

Design around the task, not the subsystem. The same person can be a player one moment and a creator the next. A player should never have to learn the authoring model to make a sound play.

- **Keep everyday controls easy to find.** Assigning or changing a pack, choosing a playback mode, adjusting volume, response frequency or listening distance, and finding out why nothing played belong on the player path. Keep the current state, affected target and recovery action visible where they matter.
- **Reveal creator tools on purpose, in context.** Using fallback is a playback choice. Editing a fallback table, tuning individual actions, managing inheritance and presets, or tracing a decision are creator tasks. Offer them from the relevant object or setting without forcing a global mode switch or a second search. Browsing must not silently retarget edits.
- **Review the journey, not the inventory.** Can a player finish without opening creator tools? Can a creator see exactly what will change, then return to the same selection, filters and position without losing work? Carry these answers and any gaps into UI handoffs. A tab, pane or extra window is a design choice, not the principle.

## Keep authority and consumers connected

- **Treat US as an ordinary SDK consumer.** Direct access to a dependency's author is privileged. Check the distributed documentation, examples, public contracts and validator first. If a private answer is necessary, record the first missing instruction or contract and report it upstream. Check the fix from the delivered package. Assisted integration, a successful upgrade and an unaided first install are different evidence.
- Production callers must use the existing owner for state, eligibility, commitment/publication and lifetime results. Legal backends/adapters, registry composition, independent author roots and complete synchronous fallback remain supported; they are not competing owners.
- Storage or a view update is not runtime adoption. Close the actual publisher-to-consumer path; distinguish physical commitment from publication failure and identity facts from audio supply/browse projections. Ordinary pack selection remains configuration filtering, not audio reconstruction. See `docs/specification.md`.
- Diagnostics never control business results. Isolate only the adopted observation/formatting/output boundary, not the surrounding business command. Do not convert valid callers to a new no-throw prerequisite or swallow real native/command failures.
- Native `Verse.Log` calls belong only to the named `SqueakLogSink.Emit` member, reached through protected named event/forensic facade methods. No raw logger, debug exception or directory-wide exemption. Detail preparation stays behind the effective mode gate; memory records, receipts, feedback, publication repair and remaining cleanup do not depend on successful logging.
- When the original entry is insufficient, extend it or propose an independent module/new cohesive core/responsibility migration using `docs/development/specification/changes.md`: state need, owner/lifetime, adjacent guarantees, the complete entry/consumer/failure/release slice, and adoption/exit. Original owners supply concrete constraints and alternatives; adopted capabilities follow normal maintenance. No new governance platform or CI gate is implied. For dirty-tree convergence, repeated hotspot fixes, or structural refactors, follow the four-step as-built spec recovery, drift classification, and Axiomatic Design check in [Spec recovery and axiomatic audit](docs/memory/spec-recovery-and-axiomatic-audit.md) (never weaken a specification to legitimize a bug).

## UI, diagnostics and preview

- On the split line, native settings work without Icespar. Use the [shared settings semantics](docs/development/specification/implementation.md#设置从哪打开由谁保存). FL page/window and preview requirements below apply to the historical monolith at `8509779`.
- For FL, adopt the actual page/window contracts and US author XML, styles and typed bindings. Use layout,
  spacing and typography for hierarchy; keep units and effective/inherited values clear, and use existing
  on-demand help instead of adding labels everywhere. Do not shrink text to hide a layout problem.
- Reuse the production page/binding/edit/lifetime path in offline providers with isolated sample state;
  do not build a second hard-coded page or mutate real Config/Saves from preview. UI changes follow
  [UI consumption](docs/openspec/specs/ui-consumption/spec.md) and
  [same-source preview](docs/openspec/specs/developer-preview/spec.md).
- Browsing Pawn B must neither replace recording target A nor change the vanilla selected Pawn. Preserve
  those independent identities during navigation and filtering; closing/reopening follows each owner's
  existing cleanup contract. The pawn-head screen marker is a US projection/control, not a new business
  responsibility for FL or the UiKit inspector.
- Diagnostics remain bounded observers. Measure actual changed hot paths and separate US Kernel, host
  rendering and tool/RPC cost; do not call RPC round-trip time FPS or extrapolate a formatting cleanup
  into a general performance claim. Capability expansion needs evidence and its own authorized slice.

## Verification boundaries

Use the existing Kernel/Core checks and affected adapter, settings, consumer or packaging entries from
[build and verification guidance](docs/build-and-debug.md). No new unit tests/cases or equivalent renamed
probes; no changed golden/thresholds merely to pass. Keep 1.6/1.7, FL profiles and native/headless evidence
separate. Reuse applicable checks instead of repeating full matrices for a documentation or session change. A passing save or projection check does not establish that the runtime selector adopted the result.
When consuming FerriteLib, use the clean, immutable Release/build artifact explicitly handed off for that target; never infer a DLL from a dirty or neighboring checkout. Match the compiler input to the runtime pair; US never ships its own FL DLL. Report offline Gate 13 under its fixed conditions (`CanIsolatePaint=false`, no native RW1.7 `_pendingScroll`); the enabled path, first bind and physical input require separate evidence on the matching 1.6 or 1.7 host.

When editing public Markdown or preparing it for publication, run the repository [privacy audit](docs/push-privacy-gate.md) on the bytes to be shared. Node is its sole implementation; the PowerShell entry only forwards legacy parameters and the installed hook requires Node. Use `--candidate-list` for untracked drafts, `--staged` for the index, and manual `--pre-push` for commits ahead of the configured upstream. The hook checks actual outgoing commits, including new branches without an upstream; it rejects shallow clones and new refs whose named remote's fetch and single push URL do not match the actual destination. Keep relative links inside the repository, replace local `file://` links and autolinks, remove private exchange frontmatter, and use valid UTF-8 or BOM-marked UTF-16.

Use pwsh 7 only, including child processes. Real game/Config/Saves, foreground input, installation and publication
require their corresponding authorization, not just permission to edit the repository.

Current verification and CI use the Node script entries; retain the PowerShell 7-only caller
contracts, including the C# root anchor and independent historical Gate 16. Update the two entry
surfaces together when changing acquisition or packaging. Keep raw logs, recovery trees and local
identities out of artifacts and the hosted console; upload only the verified CI projection.

## Memory files and sources

The responsible owner follows [MEMORY / Working protocol](MEMORY.md#working-protocol) for continuation, review and lesson maintenance. Its Local map preserves the assigned task, repository TODO and scoped evidence owners; it does not confer permission.

- Keep `AGENTS.md`, `MEMORY.md`, `TODO.md` and an actually needed `LESSONS.md` in accurate English. Measured implementation facts remain at their responsible source; active reusable lessons use LESSONS, not a second task ledger.
- Keep durable knowledge in topic cards, open work in TODO and history in Git. Root `HANDOFF.md` is locally ignored, sanitized and single-use: transfer still-used content and redirect its readers first, retire it only under explicit authorization, and do not append to it.
- Use the [release runbook](docs/release-runbook-zh.md) for current procedure. `docs/release_review/` is the intended home for a future formal release Claim Pack, not an existing reference.
- This is a local fork of SR. Source SR state from its own repository, never infer it here.

## Privacy and security

- Default scope is this repository root. Reading outside it requires path-specific authorization and remains read-only.
- Never place personal local paths, diagnostic-log excerpts, credentials, API keys, tokens, private keys, or `PublishedFileId.txt` values in Git, documentation, generated artifacts, staging, or reachable history.
- An authorized push is preceded by a privacy review of the complete reachable range (`node scripts/privacy-audit.mjs --full-history`; [procedure](docs/push-privacy-gate.md)). The installed pre-push hook also reviews changed public Markdown in the actual outgoing commits and blocks a push when its range cannot be determined. Current-tree success is not history success. Configuring a remote, pushing, tagging or releasing remains an external operation requiring explicit maintainer authorization.
- Destructive history/tag rewrites of the SR repository are out of scope here and must be handled on the SR side.

## External-state boundaries

- Local commits are permitted. `git remote`, push, PR, tag, release, and all publication actions require explicit maintainer authorization.
